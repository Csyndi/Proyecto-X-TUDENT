using System.ComponentModel.DataAnnotations;

namespace XTudent.Models;

public sealed class Deck
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(80)] public string Subject { get; set; } = "";
    public DateOnly Deadline { get; set; }
    [ConcurrencyCheck] public Guid Revision { get; set; } = Guid.NewGuid();
    public List<Card> Cards { get; set; } = [];
}

public sealed class Card
{
    public int Id { get; set; }
    public int DeckId { get; set; }
    [MaxLength(4000)] public string Question { get; set; } = "";
    [MaxLength(4000)] public string Answer { get; set; } = "";
    public int ReviewCount { get; set; }
    public int Streak { get; set; }
    public int IntervalDays { get; set; }
    public double EaseFactor { get; set; } = 2.5;
    public DateOnly? LastReviewedOn { get; set; }
    public DateOnly? DueOn { get; set; }
    public bool RetryPending { get; set; }
}

public sealed class DeckInput
{
    [Display(Name = "Nombre del mazo")]
    [Required(ErrorMessage = "Escribe un nombre para el mazo.")]
    [StringLength(120, ErrorMessage = "El nombre debe tener hasta 120 caracteres.")]
    public string Name { get; set; } = "";

    [Display(Name = "Materia")]
    [StringLength(80, ErrorMessage = "La materia debe tener hasta 80 caracteres.")]
    public string? Subject { get; set; }

    [Display(Name = "Fecha límite"), DataType(DataType.Date)]
    [Required(ErrorMessage = "Selecciona una fecha límite.")]
    public DateOnly? Deadline { get; set; }
}

public sealed class CardInput
{
    [Display(Name = "Pregunta")]
    [Required(ErrorMessage = "Escribe la pregunta.")]
    [StringLength(4000, ErrorMessage = "La pregunta debe tener hasta 4000 caracteres.")]
    public string Question { get; set; } = "";

    [Display(Name = "Respuesta")]
    [Required(ErrorMessage = "Escribe la respuesta.")]
    [StringLength(4000, ErrorMessage = "La respuesta debe tener hasta 4000 caracteres.")]
    public string Answer { get; set; } = "";

}

public enum ReviewRating
{
    Again,
    Hard,
    Good,
    Easy
}

public sealed record DeckEditor(int? Id, DeckInput Input, DateOnly Today);
public sealed record CardEditor(Deck Deck, int? CardId, CardInput Input);
public sealed record DeckList(IReadOnlyList<Deck> Decks, DateOnly Today, bool Dashboard);
public sealed record DeckDetail(Deck Deck, DateOnly Today, IReadOnlyList<PlanDay> Plan);
public sealed record ReviewPage(Deck Deck, DateOnly Today, Card? Card, int Pending, bool FreePractice = false, int CardIndex = 0, IReadOnlyList<Card>? StudyCards = null);
public sealed record PlanDay(DateOnly Date, int NewCards, int Reviews, bool IsToday = false)
{
    public int Total => NewCards + Reviews;
}
