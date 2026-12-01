using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using XTudent.Data;
using XTudent.Models;
using XTudent.Services;

namespace XTudent.Controllers;

[Authorize, Route("mazos/{id:int}/estudiar")]
public sealed class StudyController(StudyDb db, UserManager<IdentityUser> users,
    StudyPlanner planner, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int id, int indice = 0, string? modo = null)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        var today = planner.Today(clock);
        var pending = StudyPlanner.PendingToday(deck, today).ToArray();
        if (pending.Length > 0 && !string.Equals(modo, "libre", StringComparison.OrdinalIgnoreCase))
            return View(new ReviewPage(deck, today, pending[0], pending.Length, StudyCards: pending));

        var cards = deck.Cards.OrderBy(card => card.Id).ToArray();
        if (cards.Length == 0)
            return View(new ReviewPage(deck, today, null, 0));

        var index = Math.Clamp(indice, 0, cards.Length - 1);
        return View(new ReviewPage(deck, today, cards[index], 0, FreePractice: true,
            CardIndex: index, StudyCards: cards));
    }

    [HttpPost]
    public async Task<IActionResult> Rate(int id, int cardId, ReviewRating? rating, Guid revision)
    {
        if (!ModelState.IsValid || !rating.HasValue || !Enum.IsDefined(typeof(ReviewRating), rating.Value))
            return BadRequest();

        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        var today = planner.Today(clock);
        var card = StudyPlanner.PendingToday(deck, today).FirstOrDefault(candidate => candidate.Id == cardId);
        var isAsync = string.Equals(Request.Headers["X-Requested-With"].ToString(), "XMLHttpRequest", StringComparison.Ordinal);
        if (card is null || deck.Revision != revision)
        {
            if (isAsync)
                return Conflict(new { message = "El mazo cambió. Actualiza la página para continuar." });
            return RedirectToAction(nameof(Index), new { id });
        }

        var isRetryAttempt = card.RetryPending && card.LastReviewedOn == today;
        if (card.LastReviewedOn != today)
            card.RetryPending = false;

        planner.Rate(deck, card, today, rating.Value);
        var retryQueued = rating.Value == ReviewRating.Again && !isRetryAttempt;
        card.RetryPending = retryQueued;

        deck.Revision = Guid.NewGuid();
        await db.SaveChangesAsync();
        if (isAsync)
            return Json(new
            {
                revision = deck.Revision,
                remaining = StudyPlanner.PendingToday(deck, today).Count(),
                retryQueued
            });
        return RedirectToAction(nameof(Index), new { id });
    }

    private Task<Deck?> FindDeck(int id)
    {
        var ownerId = users.GetUserId(User);
        return db.Decks.Include(deck => deck.Cards).SingleOrDefaultAsync(deck => deck.Id == id && deck.OwnerId == ownerId);
    }
}
