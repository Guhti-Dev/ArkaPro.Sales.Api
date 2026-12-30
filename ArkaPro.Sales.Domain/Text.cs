using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ArkaPro.Sales.Domain;

public static partial class Text
{
    /// <summary>Corta no tamanho máximo; vazio vira null.</summary>
    public static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var t = value.Trim();
        return t.Length <= max ? t : t[..max];
    }

    /// <summary>"Caderno Azul A5!" → "caderno-azul-a5". Sem acento, minúsculo, hífens.</summary>
    public static string Slug(string? value, int max = 80)
    {
        var normalized = (value ?? string.Empty).Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        var slug = NonSlug().Replace(sb.ToString().ToLowerInvariant(), "-").Trim('-');
        slug = Dashes().Replace(slug, "-");
        if (slug.Length > max) slug = slug[..max].Trim('-');
        return slug;
    }

    /// <summary>Só os dígitos (CEP, CPF, telefone).</summary>
    public static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsDigit).ToArray());

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlug();

    [GeneratedRegex("-{2,}")]
    private static partial Regex Dashes();
}
