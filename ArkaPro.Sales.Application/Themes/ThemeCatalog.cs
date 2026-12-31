using System.Text.Json.Nodes;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Exceptions;
using F = ArkaPro.Sales.Application.Themes.FieldDefinition;
using O = ArkaPro.Sales.Application.Themes.FieldOption;

namespace ArkaPro.Sales.Application.Themes;

/// <summary>
/// Um tema: o visual completo da loja. Declara os blocos que aceita; o painel desenha os
/// formulários a partir daqui. <see cref="ExclusiveTo"/> = tema feito para uma empresa só.
/// </summary>
public sealed record ThemeDefinition(
    string Key, string Name, string Description, IReadOnlyList<BlockDefinition> Blocks,
    IReadOnlyCollection<Guid>? ExclusiveTo = null)
{
    public bool AvailableFor(Guid businessId) => ExclusiveTo is null || ExclusiveTo.Contains(businessId);
}

/// <summary>
/// Configuração da loja (JSON): appearance (nível 1: logo, cores, fontes, faixa de aviso),
/// menu, footer, seo, home (nível 2: blocos da página inicial) e pages (páginas extras com blocos).
/// </summary>
public static class ThemeCatalog
{
    public const string DefaultTheme = "classic";
    public const int MaxPages = 10;

    public static readonly IReadOnlyList<O> Fonts =
    [
        new("Inter", "Inter"), new("Poppins", "Poppins"), new("Montserrat", "Montserrat"), new("DM Sans", "DM Sans"),
        new("Work Sans", "Work Sans"), new("Lato", "Lato"), new("Roboto", "Roboto"), new("Open Sans", "Open Sans"),
        new("Nunito", "Nunito"), new("Raleway", "Raleway"), new("Quicksand", "Quicksand"), new("Josefin Sans", "Josefin Sans"),
        new("Oswald", "Oswald"), new("Bebas Neue", "Bebas Neue"), new("Playfair Display", "Playfair Display"),
        new("Merriweather", "Merriweather"), new("Cormorant Garamond", "Cormorant Garamond"), new("Fraunces", "Fraunces"),
    ];

    private static readonly IReadOnlyList<O> Icons =
    [
        new("truck", "Entrega"), new("card", "Cartão"), new("pix", "Pix"), new("shield", "Segurança"), new("gift", "Presente"),
        new("chat", "Atendimento"), new("return", "Troca"), new("star", "Destaque"), new("leaf", "Sustentável"), new("store", "Loja"),
    ];

    // ── Nível 1: aparência, menu, rodapé, SEO ────────────────────────────────

    public static readonly IReadOnlyList<F> AppearanceFields =
    [
        new("logo", "Logo", FieldKind.Image, "PNG com fundo transparente fica melhor. Altura máxima no topo: 48 px."),
        new("favicon", "Ícone da aba (favicon)", FieldKind.Image, "Quadrado, de preferência 64×64."),
        new("primaryColor", "Cor principal", FieldKind.Color, "Botões, links e destaques.", Default: "#111111"),
        new("accentColor", "Cor de destaque", FieldKind.Color, "Etiquetas de promoção e detalhes.", Default: "#e4572e"),
        new("backgroundColor", "Fundo", FieldKind.Color, Default: "#ffffff"),
        new("surfaceColor", "Fundo das seções", FieldKind.Color, "Faixas alternadas e cartões.", Default: "#f5f5f4"),
        new("textColor", "Texto", FieldKind.Color, Default: "#1c1917"),
        new("headingFont", "Fonte dos títulos", FieldKind.Font, Default: "Poppins"),
        new("bodyFont", "Fonte do texto", FieldKind.Font, Default: "Inter"),
        new("radius", "Cantos", FieldKind.Select, Options: [new("square", "Retos"), new("soft", "Levemente arredondados"), new("round", "Bem arredondados")], Default: "soft"),
        new("buttonStyle", "Botões", FieldKind.Select, Options: [new("solid", "Preenchidos"), new("outline", "Contorno")], Default: "solid"),
        new("headingCase", "Títulos", FieldKind.Select, Options: [new("normal", "Normal"), new("upper", "MAIÚSCULAS")], Default: "normal"),
        new("productCard", "Cartão de produto", FieldKind.Select, Options: [new("minimal", "Minimalista"), new("bordered", "Com borda"), new("shadow", "Com sombra")], Default: "minimal"),
        new("announcement", "Faixa de aviso no topo", FieldKind.Text, "Ex.: Frete grátis acima de R$ 199. Vazio = sem faixa.", Max: 140),
        new("announcementLink", "Link da faixa", FieldKind.Link),
    ];

    public static readonly IReadOnlyList<O> MenuTypes =
    [
        new("home", "Início"), new("all", "Todos os produtos"), new("category", "Categoria"), new("page", "Página da loja"),
        new("sale", "Promoções"), new("link", "Endereço"),
    ];

    public static readonly IReadOnlyList<F> MenuItemFields =
    [
        new("label", "Nome no menu", FieldKind.Text, Max: 40),
        new("type", "Abre", FieldKind.Select, Options: MenuTypes),
        new("target", "Destino", FieldKind.Text, "Categoria, página (endereço) ou link, conforme o tipo.", Max: 300),
    ];

    public static readonly IReadOnlyList<F> FooterFields =
    [
        new("about", "Sobre a loja", FieldKind.RichText, Max: 1200),
        new("instagram", "Instagram", FieldKind.Link), new("facebook", "Facebook", FieldKind.Link),
        new("tiktok", "TikTok", FieldKind.Link), new("youtube", "YouTube", FieldKind.Link),
        new("showWhatsApp", "Mostrar botão do WhatsApp", FieldKind.Bool, Default: true),
        new("showPayments", "Mostrar formas de pagamento", FieldKind.Bool, Default: true),
    ];

    public static readonly IReadOnlyList<F> SeoFields =
    [
        new("title", "Título no Google", FieldKind.Text, Max: 70),
        new("description", "Descrição no Google", FieldKind.Textarea, Max: 160),
        new("image", "Imagem ao compartilhar", FieldKind.Image, "1200×630 de preferência."),
    ];

    // ── Nível 2: blocos ──────────────────────────────────────────────────────

    private static readonly F ButtonText = new("buttonText", "Texto do botão", FieldKind.Text, Max: 30);
    private static readonly F ButtonLink = new("buttonLink", "Link do botão", FieldKind.Link);

    private static readonly IReadOnlyList<BlockDefinition> RawBlocks =
    [
        new("hero", "Banner principal", "Imagens grandes no topo, com título e botão (passam sozinhas).",
        [
            new("slides", "Imagens", FieldKind.List, Max: 5, ItemLabel: "Imagem", ItemFields:
            [
                new("image", "Imagem (computador)", FieldKind.Image, "1920×800 de preferência."),
                new("mobileImage", "Imagem (celular)", FieldKind.Image, "800×1000. Vazio = usa a do computador."),
                new("title", "Título", FieldKind.Text, Max: 80), new("subtitle", "Subtítulo", FieldKind.Text, Max: 160),
                ButtonText, ButtonLink,
                new("align", "Texto", FieldKind.Select, Options: [new("left", "À esquerda"), new("center", "No centro")], Default: "left"),
                new("theme", "Cor do texto", FieldKind.Select, Options: [new("light", "Claro"), new("dark", "Escuro")], Default: "light"),
            ]),
            new("height", "Altura", FieldKind.Select, Options: [new("small", "Baixa"), new("medium", "Média"), new("large", "Alta")], Default: "large"),
            new("autoplay", "Passar sozinho", FieldKind.Bool, Default: true),
        ], MaxPerPage: 1),
        new("benefits", "Vantagens", "Ícones com frete, pagamento, troca… (faixa logo abaixo do banner).",
        [
            new("items", "Vantagens", FieldKind.List, Max: 4, ItemLabel: "Vantagem", ItemFields:
            [
                new("icon", "Ícone", FieldKind.Select, Options: Icons), new("title", "Título", FieldKind.Text, Max: 40),
                new("text", "Texto", FieldKind.Text, Max: 80),
            ]),
        ]),
        new("categories", "Categorias em destaque", "Atalhos com foto para as categorias.",
        [
            new("title", "Título", FieldKind.Text, Max: 60),
            new("style", "Formato", FieldKind.Select, Options: [new("circle", "Círculos"), new("card", "Cartões")], Default: "card"),
            new("items", "Categorias", FieldKind.List, Max: 8, ItemLabel: "Categoria", ItemFields:
            [
                new("category", "Categoria", FieldKind.Category), new("image", "Imagem", FieldKind.Image),
                new("label", "Nome (vazio = o da categoria)", FieldKind.Text, Max: 40),
            ]),
        ]),
        new("products", "Vitrine de produtos", "Grade ou carrossel de produtos.",
        [
            new("title", "Título", FieldKind.Text, Max: 60),
            new("source", "Quais produtos", FieldKind.Select, Options:
                [new("featured", "Destaques"), new("newest", "Novidades"), new("sale", "Em promoção"), new("category", "De uma categoria")], Default: "featured"),
            new("category", "Categoria", FieldKind.Category, "Só quando \"De uma categoria\"."),
            new("limit", "Quantidade", FieldKind.Number, Min: 2, Max: 24, Default: 8),
            new("layout", "Formato", FieldKind.Select, Options: [new("grid", "Grade"), new("carousel", "Carrossel")], Default: "grid"),
            ButtonText, ButtonLink,
        ]),
        new("textImage", "Texto com imagem", "Conte a história da loja ou destaque uma coleção.",
        [
            new("title", "Título", FieldKind.Text, Max: 80), new("text", "Texto", FieldKind.RichText, Max: 5000),
            new("image", "Imagem", FieldKind.Image),
            new("imageSide", "Imagem", FieldKind.Select, Options: [new("left", "À esquerda"), new("right", "À direita")], Default: "right"),
            ButtonText, ButtonLink,
        ]),
        new("banner", "Banner de campanha", "Faixa larga com imagem de fundo e chamada.",
        [
            new("image", "Imagem", FieldKind.Image), new("title", "Título", FieldKind.Text, Max: 80),
            new("text", "Texto", FieldKind.Text, Max: 160), ButtonText, ButtonLink,
            new("theme", "Cor do texto", FieldKind.Select, Options: [new("light", "Claro"), new("dark", "Escuro")], Default: "light"),
        ]),
        new("testimonials", "Depoimentos", "O que os clientes dizem.",
        [
            new("title", "Título", FieldKind.Text, Max: 60),
            new("items", "Depoimentos", FieldKind.List, Max: 8, ItemLabel: "Depoimento", ItemFields:
            [
                new("name", "Nome", FieldKind.Text, Max: 60), new("text", "Depoimento", FieldKind.Textarea, Max: 400),
                new("rating", "Estrelas", FieldKind.Number, Min: 1, Max: 5, Default: 5),
            ]),
        ]),
        new("faq", "Perguntas frequentes", "Dúvidas comuns sobre entrega, troca, pagamento.",
        [
            new("title", "Título", FieldKind.Text, Max: 60),
            new("items", "Perguntas", FieldKind.List, Max: 15, ItemLabel: "Pergunta", ItemFields:
            [
                new("question", "Pergunta", FieldKind.Text, Max: 160), new("answer", "Resposta", FieldKind.RichText, Max: 3000),
            ]),
        ]),
        new("video", "Vídeo", "Vídeo do YouTube ou Vimeo.",
        [
            new("title", "Título", FieldKind.Text, Max: 80), new("url", "Endereço do vídeo", FieldKind.Link),
        ]),
        new("richText", "Texto", "Bloco de texto livre (políticas, sobre nós…).",
        [
            new("title", "Título", FieldKind.Text, Max: 80), new("text", "Texto", FieldKind.RichText, Max: 20000),
            new("align", "Alinhamento", FieldKind.Select, Options: [new("left", "À esquerda"), new("center", "No centro")], Default: "left"),
        ]),
    ];

    /// <summary>Blocos com a lista de estilos que cada um aceita no editor visual.</summary>
    public static readonly IReadOnlyList<BlockDefinition> CommonBlocks =
        RawBlocks.Select(b => b with { Styles = BlockStyles.For(b.Type) }).ToList();

    public static readonly ThemeDefinition Classic = new(
        "classic", "Clássico",
        "Visual limpo de grande varejo: banner largo, vitrine em grade, cabeçalho fixo com busca e menu.",
        CommonBlocks);

    private static IReadOnlyList<ThemeDefinition> _themes = [Classic];

    public static IReadOnlyList<ThemeDefinition> All => _themes;

    /// <summary>Temas exclusivos vêm da configuração (Themes:Exclusive:{tema}=empresa1,empresa2).</summary>
    public static void Configure(IReadOnlyList<ThemeDefinition> themes) => _themes = themes;

    public static IReadOnlyList<ThemeDefinition> For(Guid businessId) => All.Where(t => t.AvailableFor(businessId)).ToList();

    public static ThemeDefinition Get(string key, Guid businessId) =>
        All.FirstOrDefault(t => t.Key == key && t.AvailableFor(businessId)) ?? throw new DomainException("Tema não disponível para a sua loja.");

    // ── Validação da configuração inteira ────────────────────────────────────

    public static JsonObject Normalize(ThemeDefinition theme, JsonNode? input)
    {
        var src = input as JsonObject ?? new JsonObject();
        var result = new JsonObject
        {
            ["appearance"] = SchemaValidator.Clean(src["appearance"], AppearanceFields, "appearance"),
            ["footer"]     = SchemaValidator.Clean(src["footer"], FooterFields, "footer"),
            ["seo"]        = SchemaValidator.Clean(src["seo"], SeoFields, "seo"),
            ["menu"]       = CleanMenu(src["menu"]),
            ["home"]       = CleanBlocks(theme, src["home"], "home"),
            // Modelo de onde o visual partiu (o editor mostra "Personalizado (baseado em …)")
            ["template"]   = Templates.Exists(src["template"].AsText()) ? src["template"].AsText() : Templates.Default,
        };

        var pages = new JsonArray();
        var slugs = new HashSet<string>();
        if (src["pages"] is JsonArray inputPages)
        {
            if (inputPages.Count > MaxPages) throw new FieldValidationException("pages", $"No máximo {MaxPages} páginas.");
            for (var i = 0; i < inputPages.Count; i++)
            {
                var p = inputPages[i] as JsonObject;
                var title = Text.Clip(p?["title"].AsText(), 80) ?? throw new FieldValidationException($"pages[{i}].title", "Dê um título à página.");
                var slug = Text.Slug(p?["slug"].AsText() is { Length: > 0 } s ? s : title, 60);
                if (slug.Length == 0 || !slugs.Add(slug)) throw new FieldValidationException($"pages[{i}].slug", "Endereço de página vazio ou repetido.");
                pages.Add(new JsonObject { ["slug"] = slug, ["title"] = title, ["blocks"] = CleanBlocks(theme, p?["blocks"], $"pages[{i}].blocks") });
            }
        }
        result["pages"] = pages;
        return result;
    }

    private static JsonArray CleanMenu(JsonNode? node)
    {
        var menu = new JsonArray();
        if (node is not JsonArray items) return menu;
        if (items.Count > 10) throw new FieldValidationException("menu", "No máximo 10 itens no menu.");
        for (var i = 0; i < items.Count; i++)
        {
            var item = SchemaValidator.Clean(items[i], MenuItemFields, $"menu[{i}]");
            if (item["label"] is null) continue;
            item["type"] ??= "link";
            menu.Add(item);
        }
        return menu;
    }

    private static JsonArray CleanBlocks(ThemeDefinition theme, JsonNode? node, string path)
    {
        var blocks = new JsonArray();
        if (node is not JsonArray items) return blocks;
        if (items.Count > 25) throw new FieldValidationException(path, "No máximo 25 blocos por página.");
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < items.Count; i++)
        {
            var b = items[i] as JsonObject;
            var type = b?["type"].AsText();
            var def = theme.Blocks.FirstOrDefault(d => d.Type == type)
                      ?? throw new FieldValidationException($"{path}[{i}]", $"Bloco \"{type}\" não existe no tema {theme.Name}.");
            counts[def.Type] = counts.GetValueOrDefault(def.Type) + 1;
            if (counts[def.Type] > def.MaxPerPage) throw new FieldValidationException($"{path}[{i}]", $"\"{def.Label}\" pode aparecer no máximo {def.MaxPerPage} vez(es) por página.");
            // O id vira seletor no CSS da loja: só letras, números, - e _
            var id = b?["id"].AsText() is { Length: > 0 and <= 40 } bid && bid.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? bid : Guid.NewGuid().ToString("N")[..12];
            var hidden = b?["hidden"] is JsonValue hv && hv.TryGetValue<bool>(out var h) && h;
            var block = new JsonObject
            {
                ["id"] = id, ["type"] = def.Type, ["hidden"] = hidden,
                ["settings"] = SchemaValidator.Clean(b?["settings"], def.Fields, $"{path}[{i}].settings"),
            };
            if (BlockStyles.Clean(def.Type, b?["style"], $"{path}[{i}].style") is { } style) block["style"] = style;
            blocks.Add(block);
        }
        return blocks;
    }

    /// <summary>Visual inicial de uma loja nova: já sai bonita, o vendedor só troca as fotos e os textos.</summary>
    public static JsonObject DefaultConfig(string storeName) => new()
    {
        ["template"] = Templates.Default,
        ["appearance"] = new JsonObject
        {
            ["primaryColor"] = "#111111", ["accentColor"] = "#e4572e", ["backgroundColor"] = "#ffffff", ["surfaceColor"] = "#f5f5f4",
            ["textColor"] = "#1c1917", ["headingFont"] = "Poppins", ["bodyFont"] = "Inter", ["radius"] = "soft",
            ["buttonStyle"] = "solid", ["headingCase"] = "normal", ["productCard"] = "minimal",
            ["announcement"] = "Frete grátis para a sua região acima de R$ 199",
        },
        ["menu"] = new JsonArray
        {
            new JsonObject { ["label"] = "Início", ["type"] = "home" },
            new JsonObject { ["label"] = "Produtos", ["type"] = "all" },
            new JsonObject { ["label"] = "Promoções", ["type"] = "sale" },
        },
        ["footer"] = new JsonObject { ["about"] = $"{storeName}: produtos selecionados com carinho para você.", ["showWhatsApp"] = true, ["showPayments"] = true },
        ["seo"] = new JsonObject { ["title"] = storeName },
        ["home"] = new JsonArray
        {
            Block("hero", new JsonObject
            {
                ["slides"] = new JsonArray { new JsonObject { ["title"] = $"Bem-vindo à {storeName}", ["subtitle"] = "Conheça as novidades da semana.", ["buttonText"] = "Ver produtos", ["buttonLink"] = "/produtos", ["align"] = "left", ["theme"] = "light" } },
                ["height"] = "large", ["autoplay"] = true,
            }),
            Block("benefits", new JsonObject
            {
                ["items"] = new JsonArray
                {
                    new JsonObject { ["icon"] = "truck", ["title"] = "Entrega rápida", ["text"] = "Receba em casa ou retire na loja" },
                    new JsonObject { ["icon"] = "pix", ["title"] = "Pix e cartão", ["text"] = "Pagamento 100% seguro" },
                    new JsonObject { ["icon"] = "return", ["title"] = "Troca fácil", ["text"] = "Até 7 dias após o recebimento" },
                    new JsonObject { ["icon"] = "chat", ["title"] = "Atendimento", ["text"] = "Fale com a gente pelo WhatsApp" },
                },
            }),
            Block("products", new JsonObject { ["title"] = "Destaques", ["source"] = "featured", ["limit"] = 8, ["layout"] = "grid", ["buttonText"] = "Ver todos", ["buttonLink"] = "/produtos" }),
            Block("products", new JsonObject { ["title"] = "Novidades", ["source"] = "newest", ["limit"] = 8, ["layout"] = "carousel" }),
            Block("textImage", new JsonObject { ["title"] = "Nossa história", ["text"] = "Conte aqui quem é a sua loja, o que você vende e por que os clientes vão adorar.", ["imageSide"] = "right" }),
        },
        ["pages"] = new JsonArray
        {
            new JsonObject
            {
                ["slug"] = "trocas-e-devolucoes", ["title"] = "Trocas e devoluções",
                ["blocks"] = new JsonArray { Block("richText", new JsonObject { ["title"] = "Trocas e devoluções", ["text"] = DefaultReturnPolicy, ["align"] = "left" }) },
            },
        },
    };

    private static string? AsText(this JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static JsonObject Block(string type, JsonObject settings) =>
        new() { ["id"] = Guid.NewGuid().ToString("N")[..12], ["type"] = type, ["hidden"] = false, ["settings"] = settings };

    public const string DefaultReturnPolicy =
        "Você pode desistir da compra em até 7 dias corridos após o recebimento (Código de Defesa do Consumidor, art. 49). " +
        "Para trocar ou devolver, fale com a gente pelos contatos da loja informando o número do pedido. O produto deve voltar " +
        "sem sinais de uso, na embalagem original. Depois de recebermos e conferirmos, devolvemos o valor pela mesma forma de pagamento " +
        "ou enviamos o novo produto. Produtos com defeito podem ser trocados em até 90 dias.";
}
