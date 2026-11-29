using System.Text;
using System.Text.RegularExpressions;

namespace SOS.BLL.Services.Implementations;

internal static partial class CommentLocalFilter
{
    // A small, deterministic safety net while the moderation provider is unavailable.
    [GeneratedRegex(@"(?i)(?:https?://|www\.|(?<![\p{L}\p{N}])(?:[\p{L}\p{N}-]+\.)+[\p{L}]{2,}(?![\p{L}\p{N}]))", RegexOptions.CultureInvariant)]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"(?i)(?<![\p{L}\p{N}])(?:địt|đụ|đéo|đm|lồn|cặc|fuck)(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex ProfanityPattern();

    public static bool IsBlocked(string content)
    {
        var normalized = content.Normalize(NormalizationForm.FormKC);
        return LinkPattern().IsMatch(normalized) || ProfanityPattern().IsMatch(normalized);
    }
}
