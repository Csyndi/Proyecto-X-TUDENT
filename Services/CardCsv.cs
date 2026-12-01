using System.Text;
using Microsoft.VisualBasic.FileIO;
using XTudent.Models;

namespace XTudent.Services;

public static class CardCsv
{
    public const int MaxFileBytes = 512 * 1024;
    private const int MaxRows = 500;

    public static (IReadOnlyList<Card> Cards, string? Error) Read(Stream stream)
    {
        using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(",");

        try
        {
            var header = parser.ReadFields();
            if (header is null || !header.SequenceEqual(new[] { "pregunta", "respuesta" }, StringComparer.OrdinalIgnoreCase))
                return ([], "El CSV debe empezar con las columnas pregunta,respuesta.");

            var cards = new List<Card>();
            while (!parser.EndOfData)
            {
                var line = parser.LineNumber;
                var row = parser.ReadFields();
                if (row is null)
                    break;
                if (row.Length != 2)
                    return ([], $"Revisa la línea {line}: hacen falta exactamente dos columnas.");
                var question = UnescapeCell(row[0]);
                var answer = UnescapeCell(row[1]);
                if (Invalid(question) || Invalid(answer))
                    return ([], $"Revisa la línea {line}: cada flashcard necesita una pregunta y una respuesta de hasta 4000 caracteres.");
                if (cards.Count == MaxRows)
                    return ([], "Puedes importar hasta 500 flashcards por archivo.");

                cards.Add(new Card { Question = question, Answer = answer });
            }
            return cards.Count == 0 ? ([], "El CSV no tiene flashcards.") : (cards, null);
        }
        catch (MalformedLineException)
        {
            return ([], $"El formato del CSV no es válido cerca de la línea {parser.ErrorLineNumber}.");
        }
        catch (DecoderFallbackException)
        {
            return ([], "Guarda el archivo como CSV con codificación UTF-8 y vuelve a intentar.");
        }
    }

    public static byte[] Write(IEnumerable<Card> cards)
    {
        var csv = new StringBuilder("pregunta,respuesta\r\n");
        foreach (var card in cards)
            csv.Append(Cell(card.Question)).Append(',').Append(Cell(card.Answer)).Append("\r\n");

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static bool Invalid(string value) => string.IsNullOrWhiteSpace(value) || value.Length > 4000;

    private static string Cell(string value)
    {
        if (NeedsEscape(value))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string UnescapeCell(string value) =>
        value.Length > 1 && value[0] == '\'' && NeedsEscape(value[1..]) ? value[1..] : value;

    private static bool NeedsEscape(string value)
    {
        if (value.Length == 0)
            return false;
        if (value[0] is '\'' or '\t' or '\r' or '\n')
            return true;
        var trimmed = value.TrimStart();
        return trimmed.Length > 0 && "=+-@＝＋－＠".Contains(trimmed[0]);
    }
}
