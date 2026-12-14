using System.Globalization;
using System.Text;

namespace CatalogConsolidation.ImportService.Matching;

/// <summary>
/// Normalizes product names and brands for canonical duplicate matching.
/// </summary>
public sealed class ProductNameNormalizer
{
    /// <summary>
    /// Normalizes a product name or brand value.
    /// </summary>
    /// <param name="value">Value to normalize.</param>
    /// <returns>Normalized value, or an empty string for null or blank input.</returns>
    public string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string formD = value.Trim().Normalize(NormalizationForm.FormD);
        StringBuilder builder = new();
        bool pendingSeparator = false;

        foreach (char character in formD)
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark
                || category == UnicodeCategory.SpacingCombiningMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                if (pendingSeparator && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(char.ToLowerInvariant(character));
                pendingSeparator = false;
            }
            else if (char.IsWhiteSpace(character)
                     || char.IsPunctuation(character)
                     || char.IsSymbol(character))
            {
                pendingSeparator = true;
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
