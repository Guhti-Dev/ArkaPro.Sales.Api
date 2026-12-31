using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Application.Themes;

/// <summary>Tipos de campo que o painel sabe desenhar.</summary>
public static class FieldKind
{
    public const string Text = "text";
    public const string Textarea = "textarea";
    /// <summary>Texto formatado do editor do painel (HTML restrito; a loja limpa antes de mostrar).</summary>
    public const string RichText = "richtext";
    public const string Image = "image";
    public const string Link = "link";
    public const string Number = "number";
    public const string Bool = "bool";
    public const string Select = "select";
    public const string Color = "color";
    public const string Category = "category";
    public const string Font = "font";
    public const string List = "list";
}

public sealed record FieldOption(string Value, string Label);

/// <summary>
/// Um campo configurável (de bloco, de item de lista ou da aparência). O painel desenha o
/// formulário a partir disto; o mesmo esquema valida e limpa o que chega.
/// </summary>
public sealed record FieldDefinition(
    string Key, string Label, string Kind, string? Hint = null, int? Max = null, int? Min = null,
    IReadOnlyList<FieldOption>? Options = null, IReadOnlyList<FieldDefinition>? ItemFields = null, string? ItemLabel = null,
    object? Default = null);

/// <summary>Um tipo de bloco. <see cref="Styles"/> = chaves de <see cref="BlockStyles"/> que ele aceita no editor visual.</summary>
public sealed record BlockDefinition(string Type, string Label, string Description, IReadOnlyList<FieldDefinition> Fields, int MaxPerPage = 10,
    IReadOnlyList<string>? Styles = null);

/// <summary>Valida e normaliza valores conforme o esquema (só passa o que foi declarado).</summary>
public static partial class SchemaValidator
{
    public static JsonObject Clean(JsonNode? input, IReadOnlyList<FieldDefinition> fields, string path)
    {
        var source = input as JsonObject;
        var result = new JsonObject();
        foreach (var field in fields)
        {
            var value = CleanValue(source?[field.Key], field, $"{path}.{field.Key}");
            if (value is not null) result[field.Key] = value;
        }
        return result;
    }

    private static JsonNode? CleanValue(JsonNode? node, FieldDefinition f, string path)
    {
        switch (f.Kind)
        {
            case FieldKind.Text:
            case FieldKind.Textarea:
            case FieldKind.RichText:
            {
                var s = Str(node);
                if (s is null) return null;
                var max = f.Max ?? (f.Kind == FieldKind.Text ? 120 : 2000);
                if (s.Length > max) throw new FieldValidationException(path, $"{f.Label}: no máximo {max} caracteres.");
                return s;
            }
            case FieldKind.Image:
            {
                var s = Str(node);
                if (s is null) return null;
                if (!ImageKey().IsMatch(s)) throw new FieldValidationException(path, $"{f.Label}: imagem inválida.");
                return s;
            }
            case FieldKind.Link:
            {
                var s = Str(node);
                if (s is null) return null;
                if (s.Length > 500 || !(s.StartsWith('/') || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
                    throw new FieldValidationException(path, $"{f.Label}: use um endereço que comece com / (página da loja) ou https://.");
                return s;
            }
            case FieldKind.Number:
            {
                if (node is null) return null;
                decimal n;
                if (node is JsonValue v && (v.TryGetValue(out n) || (v.TryGetValue<string>(out var t) && decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out n)))) { }
                else return null;
                if (f.Min is int min && n < min) n = min;
                if (f.Max is int max2 && n > max2) n = max2;
                return Math.Round(n, 2);
            }
            case FieldKind.Bool:
                return node is JsonValue b && b.TryGetValue<bool>(out var flag) ? flag : null;
            case FieldKind.Select:
            case FieldKind.Font:
            {
                var s = Str(node);
                if (s is null) return null;
                var options = f.Kind == FieldKind.Font ? ThemeCatalog.Fonts : f.Options ?? [];
                return options.Any(o => o.Value == s) ? s : throw new FieldValidationException(path, $"{f.Label}: opção inválida.");
            }
            case FieldKind.Color:
            {
                var s = Str(node);
                if (s is null) return null;
                return HexColor().IsMatch(s) ? s.ToLowerInvariant() : throw new FieldValidationException(path, $"{f.Label}: cor inválida (use #rrggbb).");
            }
            case FieldKind.Category:
            {
                var s = Str(node);
                if (s is null) return null;
                return Guid.TryParse(s, out var id) ? id.ToString() : throw new FieldValidationException(path, $"{f.Label}: categoria inválida.");
            }
            case FieldKind.List:
            {
                if (node is not JsonArray array) return null;
                var max = f.Max ?? 12;
                if (array.Count > max) throw new FieldValidationException(path, $"{f.Label}: no máximo {max} itens.");
                var list = new JsonArray();
                for (var i = 0; i < array.Count; i++)
                    list.Add(Clean(array[i], f.ItemFields ?? [], $"{path}[{i}]"));
                return list;
            }
            default:
                return null;
        }
    }

    private static string? Str(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    /// <summary>Chave de imagem enviada pelo próprio painel (stores/…/….webp).</summary>
    [GeneratedRegex(@"^stores/[0-9a-f\-]{36}/[a-z0-9/\-]+\.(webp|png|ico)$")]
    private static partial Regex ImageKey();

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}
