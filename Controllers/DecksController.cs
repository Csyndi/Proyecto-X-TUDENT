using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using XTudent.Data;
using XTudent.Models;
using XTudent.Services;

namespace XTudent.Controllers;

[Authorize]
public sealed class DecksController(StudyDb db, UserManager<IdentityUser> users,
    StudyPlanner planner, TimeProvider clock) : Controller
{
    private DateOnly Today => planner.Today(clock);
    private IQueryable<Deck> OwnedDecks => db.Decks.Where(deck => deck.OwnerId == users.GetUserId(User));
    private Task<Deck?> FindDeck(int id) =>
        OwnedDecks.Include(deck => deck.Cards.OrderBy(card => card.Id)).SingleOrDefaultAsync(deck => deck.Id == id);

    [HttpGet("/panel")]
    public async Task<IActionResult> Dashboard() => View("List", new DeckList(await ListDecks(), Today, true));

    [HttpGet("/mazos")]
    public async Task<IActionResult> List() => View(new DeckList(await ListDecks(), Today, false));

    private Task<List<Deck>> ListDecks() =>
        OwnedDecks.AsNoTracking().Include(deck => deck.Cards).OrderBy(deck => deck.Deadline).ThenBy(deck => deck.Id).ToListAsync();

    [HttpGet("/progreso")]
    public async Task<IActionResult> Progress() => View(new DeckList(await ListDecks(), Today, false));

    [HttpGet("/mazos/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var deck = await FindDeck(id);
        var today = Today;
        return deck is null ? NotFound() : View(new DeckDetail(deck, today, StudyPlanner.Upcoming(deck, today)));
    }

    [HttpGet("/mazos/nuevo")]
    public IActionResult Create() => View("Edit", new DeckEditor(null, new DeckInput(), Today));

    [HttpPost("/mazos/nuevo")]
    public async Task<IActionResult> Create(DeckInput input)
    {
        var today = Today;
        ValidateDeadline(input, today);
        if (!ModelState.IsValid)
            return View("Edit", new DeckEditor(null, input, today));

        var deck = new Deck { OwnerId = users.GetUserId(User)!, Deadline = input.Deadline!.Value };
        ApplyDetails(input, deck);
        db.Decks.Add(deck);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = deck.Id });
    }

    [HttpGet("/mazos/{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var deck = await FindDeck(id);
        return deck is null ? NotFound() : View(new DeckEditor(id, new DeckInput
        {
            Name = deck.Name, Subject = deck.Subject, Deadline = deck.Deadline
        }, Today));
    }

    [HttpPost("/mazos/{id:int}/editar")]
    public async Task<IActionResult> Edit(int id, DeckInput input)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        var today = Today;
        if (input.Deadline != deck.Deadline)
            ValidateDeadline(input, today);
        if (!ModelState.IsValid)
            return View(new DeckEditor(id, input, today));

        if (input.Deadline!.Value != deck.Deadline)
            planner.ChangeDeadline(deck, input.Deadline.Value, today);
        ApplyDetails(input, deck);
        await SaveDeck(deck);
        TempData["Notice"] = "Guardamos los cambios del mazo.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/mazos/{id:int}/eliminar")]
    public async Task<IActionResult> Delete(int id)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        db.Decks.Remove(deck);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Eliminaste el mazo y sus flashcards.";
        return RedirectToAction(nameof(List));
    }

    [HttpGet("/mazos/{id:int}/flashcards/nueva")]
    [HttpGet("/mazos/{id:int}/flashcards/{cardId:int}/editar")]
    public async Task<IActionResult> CardEditor(int id, int? cardId)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        var card = deck.Cards.Find(item => item.Id == cardId);
        if (cardId.HasValue && card is null)
            return NotFound();

        var input = card is null ? new CardInput() : new CardInput
        {
            Question = card.Question, Answer = card.Answer
        };
        return View("CardEditor", new CardEditor(deck, cardId, input));
    }

    [HttpPost("/mazos/{id:int}/flashcards/nueva")]
    [HttpPost("/mazos/{id:int}/flashcards/{cardId:int}/editar")]
    public async Task<IActionResult> SaveCard(int id, int? cardId, CardInput input)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();
        var card = deck.Cards.Find(item => item.Id == cardId);
        if (cardId.HasValue && card is null)
            return NotFound();

        if (!ModelState.IsValid)
            return View("CardEditor", new CardEditor(deck, cardId, input));

        var today = Today;
        if (card is null)
        {
            card = new Card();
            deck.Cards.Add(card);
            planner.ArrangeNewCards(deck, today);
        }
        card.Question = input.Question;
        card.Answer = input.Answer;

        await SaveDeck(deck);
        TempData["Notice"] = "La flashcard quedó guardada.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/mazos/{id:int}/flashcards/{cardId:int}/eliminar")]
    public async Task<IActionResult> DeleteCard(int id, int cardId)
    {
        var deck = await FindDeck(id);
        var card = deck?.Cards.Find(item => item.Id == cardId);
        if (deck is null || card is null)
            return NotFound();

        deck.Cards.Remove(card);
        db.Cards.Remove(card);
        planner.ArrangeNewCards(deck, Today);
        await SaveDeck(deck);
        TempData["Notice"] = "Eliminaste la flashcard.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/mazos/{id:int}/importar")]
    [RequestSizeLimit(600 * 1024)]
    public async Task<IActionResult> Import(int id, IFormFile? csv)
    {
        var deck = await FindDeck(id);
        if (deck is null)
            return NotFound();

        if (csv is null || csv.Length == 0 || csv.Length > CardCsv.MaxFileBytes)
        {
            TempData["ImportError"] = "Elige un archivo CSV de hasta 512 KB.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var stream = csv.OpenReadStream();
        var (cards, error) = CardCsv.Read(stream);
        if (error is not null)
        {
            TempData["ImportError"] = error;
            return RedirectToAction(nameof(Details), new { id });
        }

        deck.Cards.AddRange(cards);
        planner.ArrangeNewCards(deck, Today);
        await SaveDeck(deck);
        TempData["Notice"] = $"Flashcards importadas: {cards.Count}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("/mazos/{id:int}/exportar")]
    public async Task<IActionResult> Export(int id)
    {
        var deck = await FindDeck(id);
        return deck is null ? NotFound() : File(CardCsv.Write(deck.Cards), "text/csv; charset=utf-8", $"x-tudent-mazo-{id}.csv");
    }

    private async Task SaveDeck(Deck deck)
    {
        deck.Revision = Guid.NewGuid();
        await db.SaveChangesAsync();
    }

    private void ValidateDeadline(DeckInput input, DateOnly today)
    {
        if (input.Deadline < today)
            ModelState.AddModelError(nameof(input.Deadline), "La fecha límite debe ser hoy o después.");
    }

    private static void ApplyDetails(DeckInput input, Deck deck)
    {
        deck.Name = input.Name.Trim();
        deck.Subject = input.Subject?.Trim() ?? "";
    }
}
