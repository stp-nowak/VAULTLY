using System.Globalization;
using System.Text;

using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Categories;

/// <summary>
/// Who a transaction was with, as a key that stays the same between visits: the description in lower case without
/// accents, punctuation and words with digits (shop and terminal numbers), e.g. <c>ŻABKA Z1234</c> → <c>zabka</c>.
/// </summary>
public sealed record Counterparty
{
    public const int MaxLength = TransactionDescription.MaxLength;

    private Counterparty(string value) => Value = value;

    public string Value { get; }

    public static Counterparty Of(TransactionDescription description)
    {
        var words = Simplify(description.Value).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = words.Where(word => !word.Any(char.IsDigit)).ToArray();
        var key = string.Join(' ', named.Length > 0 ? named : words);
        return new Counterparty(key.Length > 0 ? key : description.Value);
    }

    public static Counterparty FromKey(string key) => new(key);

    /// <summary>Whether <paramref name="phrase"/>, itself a simplified text, occurs as whole words.</summary>
    public bool Mentions(string phrase) => $" {Value} ".Contains($" {phrase} ", StringComparison.Ordinal);

    public override string ToString() => Value;

    private static string Simplify(string text)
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

        return simplified.ToString();
    }
}
