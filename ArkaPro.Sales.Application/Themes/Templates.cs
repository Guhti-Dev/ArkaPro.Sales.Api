using System.Text.Json.Nodes;

namespace ArkaPro.Sales.Application.Themes;

/// <summary>
/// Modelo de visual: ponto de partida que o vendedor escolhe no editor. É só uma predefinição do
/// mesmo esquema: cores e fontes (aparência) e o estilo de cada tipo de seção. Aplicar um modelo
/// não mexe em textos, fotos, menu nem páginas. O modelo escolhido fica na configuração ("template").
/// </summary>
public sealed record TemplateDefinition(string Key, string Name, string Description, JsonObject Appearance, JsonObject Styles);

public static class Templates
{
    public const string Default = "classic";

    private static JsonObject Json(string json) => JsonNode.Parse(json)!.AsObject();

    public static readonly IReadOnlyList<TemplateDefinition> All =
    [
        new("classic", "Clássico", "Visual limpo de grande varejo: cantos suaves, fontes modernas e vitrine em grade.",
            Json("""
            {"primaryColor":"#111111","accentColor":"#e4572e","backgroundColor":"#ffffff","surfaceColor":"#f5f5f4","textColor":"#1c1917",
             "headingFont":"Poppins","bodyFont":"Inter","radius":"soft","buttonStyle":"solid","headingCase":"normal","productCard":"minimal"}
            """),
            new JsonObject()),

        new("modern", "Moderno", "Muito espaço em branco, títulos grandes, cartões com sombra e cantos bem arredondados.",
            Json("""
            {"primaryColor":"#0f172a","accentColor":"#6366f1","backgroundColor":"#ffffff","surfaceColor":"#f1f5f9","textColor":"#0f172a",
             "headingFont":"DM Sans","bodyFont":"Inter","radius":"round","buttonStyle":"solid","headingCase":"normal","productCard":"shadow"}
            """),
            Json("""
            {"hero":{"desktop":{"height":640,"titleSize":"xl"}},
             "categories":{"desktop":{"spaceTop":4,"titleSize":"l","align":"center"}},
             "products":{"desktop":{"spaceTop":4,"titleSize":"l","columns":4}},
             "textImage":{"desktop":{"spaceTop":5,"spaceBottom":3,"titleSize":"l","textSize":"l"}},
             "banner":{"desktop":{"spaceTop":4,"height":420}},
             "testimonials":{"desktop":{"align":"center","titleSize":"l"}},
             "faq":{"desktop":{"width":"narrow","align":"center","spaceTop":4,"spaceBottom":4}},
             "richText":{"desktop":{"width":"narrow","spaceTop":4}}}
            """)),

        new("boutique", "Boutique", "Elegante: fonte serifada, títulos em maiúsculas, banners altos e cantos retos.",
            Json("""
            {"primaryColor":"#3b2f2f","accentColor":"#b08968","backgroundColor":"#fbf8f3","surfaceColor":"#f1ebe2","textColor":"#2b2422",
             "headingFont":"Cormorant Garamond","bodyFont":"Lato","radius":"square","buttonStyle":"outline","headingCase":"upper","productCard":"minimal"}
            """),
            Json("""
            {"hero":{"desktop":{"height":760,"titleSize":"l"}},
             "benefits":{"desktop":{"textSize":"s"}},
             "categories":{"desktop":{"align":"center","spaceTop":4,"titleSize":"m"}},
             "products":{"desktop":{"align":"center","spaceTop":4,"columns":3,"titleSize":"m"}},
             "textImage":{"desktop":{"spaceTop":5,"spaceBottom":3,"height":620,"textSize":"l","align":"center"}},
             "banner":{"desktop":{"width":"full","spaceTop":5,"height":520}},
             "testimonials":{"desktop":{"align":"center","columns":3}},
             "faq":{"desktop":{"width":"narrow","align":"center","textSize":"l","spaceTop":4,"spaceBottom":4}},
             "richText":{"desktop":{"width":"narrow","spaceTop":4}}}
            """)),
    ];

    public static bool Exists(string? key) => All.Any(t => t.Key == key);
}
