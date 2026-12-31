using System.Text.Json.Nodes;
using O = ArkaPro.Sales.Application.Themes.FieldOption;
using F = ArkaPro.Sales.Application.Themes.FieldDefinition;

namespace ArkaPro.Sales.Application.Themes;

/// <summary>
/// Estilo de cada seção (bloco), editado no editor visual. Fica no bloco como
/// <c>style: { desktop: {...}, mobile: {...} }</c>. Os valores são em degraus (nada de pixel livre),
/// para a seção nunca quebrar no celular. O que o celular não define repete o do computador,
/// com limites próprios (a loja aplica os limites ao gerar o CSS).
/// </summary>
public static class BlockStyles
{
    private static readonly IReadOnlyList<O> Sizes = [new("s", "P"), new("m", "M"), new("l", "G"), new("xl", "GG")];

    public static readonly IReadOnlyList<F> Desktop =
    [
        new("width", "Largura do conteúdo", FieldKind.Select, Options: [new("narrow", "Estreita"), new("normal", "Normal"), new("wide", "Larga"), new("full", "Tela cheia")]),
        new("spaceTop", "Espaço acima", FieldKind.Number, "De 0 (colado) a 5 (bem afastado).", Min: 0, Max: 5),
        new("spaceBottom", "Espaço abaixo", FieldKind.Number, Min: 0, Max: 5),
        new("height", "Altura (px)", FieldKind.Number, Min: 200, Max: 800),
        new("titleSize", "Tamanho do título", FieldKind.Select, Options: Sizes),
        new("textSize", "Tamanho do texto", FieldKind.Select, Options: Sizes),
        new("align", "Alinhamento", FieldKind.Select, Options: [new("left", "À esquerda"), new("center", "No centro")]),
        new("columns", "Colunas", FieldKind.Number, Min: 2, Max: 6),
        new("background", "Cor de fundo", FieldKind.Color),
        new("textColor", "Cor do texto", FieldKind.Color),
        new("headingFont", "Fonte do título", FieldKind.Font),
        new("bodyFont", "Fonte do texto", FieldKind.Font),
    ];

    /// <summary>No celular: só tamanhos, espaços e colunas (cores e fontes são as mesmas).</summary>
    public static readonly IReadOnlyList<F> Mobile =
    [
        new("spaceTop", "Espaço acima", FieldKind.Number, Min: 0, Max: 5),
        new("spaceBottom", "Espaço abaixo", FieldKind.Number, Min: 0, Max: 5),
        new("height", "Altura (px)", FieldKind.Number, Min: 160, Max: 640),
        new("titleSize", "Tamanho do título", FieldKind.Select, Options: Sizes),
        new("textSize", "Tamanho do texto", FieldKind.Select, Options: Sizes),
        new("align", "Alinhamento", FieldKind.Select, Options: [new("left", "À esquerda"), new("center", "No centro")]),
        new("columns", "Colunas", FieldKind.Number, Min: 1, Max: 3),
    ];

    private static readonly string[] Common = ["width", "spaceTop", "spaceBottom", "titleSize", "background", "textColor", "headingFont", "bodyFont"];

    /// <summary>Quais estilos cada tipo de bloco aceita.</summary>
    public static IReadOnlyList<string> For(string blockType) => blockType switch
    {
        "hero"         => ["height", "titleSize", "textSize", "headingFont", "bodyFont"],
        "benefits"     => ["width", "spaceTop", "spaceBottom", "textSize", "background", "textColor", "headingFont", "bodyFont"],
        "categories"   => [.. Common, "align", "columns"],
        "products"     => [.. Common, "align", "columns"],
        "textImage"    => [.. Common, "textSize", "height", "align"],
        "banner"       => [.. Common, "textSize", "height"],
        "testimonials" => [.. Common, "textSize", "align", "columns"],
        "faq"          => [.. Common, "textSize", "align"],
        "video"        => [.. Common, "align"],
        "richText"     => [.. Common, "textSize"],
        _              => Common,
    };

    /// <summary>Limpa o estilo de um bloco (só os campos que o tipo aceita). Vazio = null.</summary>
    public static JsonObject? Clean(string blockType, JsonNode? input, string path)
    {
        if (input is not JsonObject src) return null;
        var allowed = For(blockType);
        var desktop = SchemaValidator.Clean(src["desktop"], Desktop.Where(f => allowed.Contains(f.Key)).ToList(), $"{path}.desktop");
        var mobile = SchemaValidator.Clean(src["mobile"], Mobile.Where(f => allowed.Contains(f.Key)).ToList(), $"{path}.mobile");
        if (desktop.Count == 0 && mobile.Count == 0) return null;
        var result = new JsonObject();
        if (desktop.Count > 0) result["desktop"] = desktop;
        if (mobile.Count > 0) result["mobile"] = mobile;
        return result;
    }
}
