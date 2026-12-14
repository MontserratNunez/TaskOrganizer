using System.Globalization;
using System.Text;

namespace TaskOrganizer.Application.History;

/// <summary>Convierte el texto del usuario en términos de búsqueda sin tildes ni mayúsculas.</summary>
public static class SearchTerms
{
    /// <summary>Términos normalizados (minúsculas, sin diacríticos); vacío si no hay nada que buscar.</summary>
    public static IReadOnlyList<string> Tokenize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var terms = new List<string>();
        var current = new StringBuilder();
        foreach (var ch in Fold(text))
        {
            if (char.IsLetterOrDigit(ch))
            {
                current.Append(ch);
            }
            else if (current.Length > 0)
            {
                terms.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            terms.Add(current.ToString());
        }

        return terms;
    }

    /// <summary>Expresión MATCH de FTS5: todos los términos, cada uno como prefijo. Null si no hay términos.</summary>
    public static string? ToFtsMatch(string? text)
    {
        var terms = Tokenize(text);
        return terms.Count == 0 ? null : string.Join(' ', terms.Select(t => $"\"{t}\"*"));
    }

    /// <summary>Minúsculas y sin diacríticos.</summary>
    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
