using XTudent.Models;

namespace XTudent.Services;

public sealed class StudyPlanner(TimeZoneInfo timeZone)
{
    private const int MaximumIntervalDays = 3650;
    private const double MinimumEaseFactor = 1.3;
    private const double MaximumEaseFactor = 3.0;

    public DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), timeZone).DateTime);

    public void ArrangeNewCards(Deck deck, DateOnly today)
    {
        var remaining = deck.Cards.Where(card => card.ReviewCount == 0 && (card.DueOn is null || card.DueOn >= today)).ToArray();
        if (remaining.Length == 0) return;
        var availableDays = Math.Max(1, deck.Deadline.DayNumber - today.DayNumber);
        for (var i = 0; i < remaining.Length; i++)
            remaining[i].DueOn = today.AddDays((int)((long)i * availableDays / remaining.Length));
    }

    public void ChangeDeadline(Deck deck, DateOnly deadline, DateOnly today)
    {
        deck.Deadline = deadline;
        foreach (var card in deck.Cards.Where(card => card.LastReviewedOn.HasValue))
        {
            var interval = Math.Max(1, card.IntervalDays);
            var next = card.LastReviewedOn!.Value.AddDays(interval);
            card.DueOn = next <= deadline ? next : deadline;
            if (card.DueOn <= card.LastReviewedOn) card.DueOn = null;
        }
        ArrangeNewCards(deck, today);
    }

    public static IEnumerable<Card> PendingToday(Deck deck, DateOnly today) =>
        deck.Deadline < today ? [] : deck.Cards
            .Where(card =>
                (card.RetryPending && card.LastReviewedOn == today) ||
                (card.DueOn <= today && card.LastReviewedOn != today))
            .OrderBy(card => card.RetryPending && card.LastReviewedOn == today ? 1 : 0)
            .ThenBy(card => card.DueOn).ThenBy(card => card.Id);

    public static IReadOnlyList<PlanDay> Upcoming(Deck deck, DateOnly today)
    {
        if (deck.Deadline < today) return [];
        var days = new SortedDictionary<DateOnly, (int New, int Review)>();
        foreach (var card in deck.Cards.Where(card => card.DueOn.HasValue))
        {
            var date = card.DueOn!.Value < today ? today : card.DueOn.Value;
            var intervalDays = Math.Max(0, card.IntervalDays);
            var easeFactor = NormalizeEaseFactor(card.EaseFactor);
            var isNew = card.ReviewCount == 0;

            for (var n = 0; n < 2000 && date <= deck.Deadline; n++)
            {
                days.TryGetValue(date, out var counts);
                days[date] = isNew ? (counts.New + 1, counts.Review) : (counts.New, counts.Review + 1);
                isNew = false;
                intervalDays = NextIntervalDays(intervalDays, easeFactor, ReviewRating.Good);
                if (date.DayNumber + intervalDays >= deck.Deadline.DayNumber)
                {
                    if (date == deck.Deadline) break;
                    date = deck.Deadline;
                }
                else date = date.AddDays(intervalDays);
            }
        }
        return days.Select(pair => new PlanDay(pair.Key, pair.Value.New, pair.Value.Review, pair.Key == today)).ToArray();
    }

    public void Rate(Deck deck, Card card, DateOnly today, ReviewRating rating)
    {
        card.ReviewCount++;
        card.LastReviewedOn = today;

        var easeFactor = NormalizeEaseFactor(card.EaseFactor);
        card.IntervalDays = NextIntervalDays(card.IntervalDays, easeFactor, rating);

        switch (rating)
        {
            case ReviewRating.Again:
                card.Streak = 0;
                card.EaseFactor = Math.Max(MinimumEaseFactor, easeFactor - 0.20);
                break;
            case ReviewRating.Hard:
                card.Streak = Math.Min(card.Streak + 1, 100);
                card.EaseFactor = Math.Max(MinimumEaseFactor, easeFactor - 0.15);
                break;
            case ReviewRating.Good:
                card.Streak = Math.Min(card.Streak + 1, 100);
                card.EaseFactor = easeFactor;
                break;
            case ReviewRating.Easy:
                card.Streak = Math.Min(card.Streak + 1, 100);
                card.EaseFactor = Math.Min(MaximumEaseFactor, easeFactor + 0.15);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rating));
        }

        card.DueOn = today >= deck.Deadline ? null :
            today.AddDays(Math.Min(card.IntervalDays, deck.Deadline.DayNumber - today.DayNumber));
    }

    private static int NextIntervalDays(int currentInterval, double easeFactor, ReviewRating rating)
    {
        currentInterval = Math.Max(0, currentInterval);
        easeFactor = NormalizeEaseFactor(easeFactor);

        return rating switch
        {
            ReviewRating.Again => 1,
            ReviewRating.Hard => currentInterval == 0 ? 1 : ScaleInterval(currentInterval, 1.2),
            ReviewRating.Good => currentInterval == 0 ? 2 : ScaleInterval(currentInterval, easeFactor),
            ReviewRating.Easy => currentInterval == 0 ? 4 : Math.Max(4, ScaleInterval(currentInterval, easeFactor + 0.3)),
            _ => throw new ArgumentOutOfRangeException(nameof(rating))
        };
    }

    private static int ScaleInterval(int currentInterval, double multiplier)
    {
        var scaled = (int)Math.Round(currentInterval * multiplier, MidpointRounding.AwayFromZero);
        return Math.Clamp(Math.Max(currentInterval + 1, scaled), 1, MaximumIntervalDays);
    }

    private static double NormalizeEaseFactor(double easeFactor) =>
        double.IsFinite(easeFactor) ? Math.Clamp(easeFactor, MinimumEaseFactor, MaximumEaseFactor) : 2.5;
}
