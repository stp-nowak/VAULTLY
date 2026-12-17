using System.Globalization;
using System.Text;

namespace Vaultly.Transactions.Domain.Categories;

/// <summary>A text of a transaction in lower case, without accents and punctuation, so it can be searched for phrases.</summary>
public readonly record struct SimplifiedText
{
    private SimplifiedText(string value) => Value = value;

    public string Value { get; }

    public static SimplifiedText Of(string text)
    {
        var simplified = new StringBuilder(text.Length);
        foreach (var character in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            // Unlike the other Polish letters, ł has no decomposed form.
            simplified.Append(character == 'ł' ? 'l' : char.IsLetterOrDigit(character) ? character : ' ');
        }

        return new SimplifiedText(string.Join(' ', simplified.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    /// <summary>Whether <paramref name="phrase"/>, itself a simplified text, occurs as whole words.</summary>
    public bool Mentions(string phrase) => $" {Value} ".Contains($" {phrase} ", StringComparison.Ordinal);
}
