using System.Text.Json.Nodes;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Application.Services;
using ArkaPro.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Api.Demo;

/// <summary>
/// Loja fictícia "Ponto Papelaria" para testes: dotnet run -- seed-demo [empresa] [unidade].
/// Sem empresa, usa ids fixos de demonstração. Não roda se a empresa já tiver loja.
/// </summary>
public static class PapelariaSeed
{
    public static readonly Guid DemoBusinessId = Guid.Parse("0d5e0000-0000-4000-8000-00000000a001");
    public static readonly Guid DemoUnitId     = Guid.Parse("0d5e0000-0000-4000-8000-00000000a002");

    private sealed record P(string Name, string Category, decimal Price, decimal? CompareAt, string Art, string Color, bool Featured,
        string Description, int Grams, string? Option = null, (string Name, decimal? Price, string Color)[]? Variants = null);

    private static readonly (string Name, string Slug, string Description)[] Categories =
    [
        ("Cadernos", "cadernos", "Cadernos universitários, inteligentes e de desenho."),
        ("Escrita", "escrita", "Canetas, lápis, marca-textos e lapiseiras."),
        ("Organização", "organizacao", "Agendas, planners, blocos e post-its."),
        ("Arte e Pintura", "arte-e-pintura", "Aquarelas, lápis de cor e materiais de desenho."),
        ("Mochilas e Estojos", "mochilas-e-estojos", "Para levar tudo para a aula ou para o trabalho."),
    ];

    private static readonly P[] Products =
    [
        new("Caderno Universitário 10 Matérias", "cadernos", 34.90m, 42.90m, "notebook", "#2e86de", true,
            "Caderno espiral com 200 folhas pautadas, capa dura e divisórias coloridas. Papel 63 g/m² que não marca o verso.", 650,
            "Cor", [("Azul", null, "#2e86de"), ("Verde-água", null, "#1abc9c"), ("Rosa", null, "#e84393")]),
        new("Caderno Inteligente A5 Folhas Removíveis", "cadernos", 89.90m, null, "notebook", "#2d3436", true,
            "Discos que deixam tirar, trocar e reorganizar as folhas. 80 folhas pautadas de 90 g/m².", 420),
        new("Caderno de Desenho Croqui A4", "cadernos", 27.50m, null, "notebook", "#e17055", false,
            "50 folhas lisas de 150 g/m², ideais para lápis, nanquim e marcadores.", 380),
        new("Kit Canetas Gel 0.7 com 10 Cores", "escrita", 39.90m, 49.90m, "markers", "#6c5ce7", true,
            "Tinta gel de secagem rápida e escrita macia. Corpo transparente para ver quanta tinta falta.", 120),
        new("Caneta Esferográfica Premium Metal", "escrita", 59.90m, null, "pen", "#0f3057", false,
            "Corpo em metal escovado, carga azul substituível e clipe firme. Acompanha estojo.", 60,
            "Cor", [("Azul-marinho", null, "#0f3057"), ("Grafite", null, "#2d3436"), ("Vinho", 64.90m, "#8e2440")]),
        new("Marca-texto Tons Pastel com 6", "escrita", 29.90m, null, "markers", "#a29bfe", false,
            "Ponta chanfrada para traço fino ou grosso. Cores suaves que não borram a impressão.", 90),
        new("Lápis de Cor Aquarelável 24 Cores", "arte-e-pintura", 64.90m, 79.90m, "pencils", "#e74c3c", true,
            "Use seco ou com pincel molhado para efeito aquarela. Minas macias de 3,3 mm.", 300),
        new("Estojo de Aquarela 12 Pastilhas", "arte-e-pintura", 74.90m, null, "paints", "#2b2d31", false,
            "Pastilhas com pigmento concentrado e pincel com reservatório de água.", 280),
        new("Planner Semanal 2027", "organizacao", 69.90m, 84.90m, "planner", "#00b894", true,
            "Visão semanal e mensal, metas, controle de gastos e páginas de anotações. Capa dura com elástico.", 520,
            "Capa", [("Verde", null, "#00b894"), ("Lilás", null, "#a29bfe"), ("Terracota", null, "#e17055")]),
        new("Bloco Adesivo Colorido 400 Folhas", "organizacao", 19.90m, null, "sticky", "#fdcb6e", false,
            "Post-its em 4 cores, 76 × 76 mm, com cola que não deixa marca.", 200),
        new("Agenda Diária Executiva", "organizacao", 54.90m, null, "planner", "#2d3436", false,
            "Uma página por dia, fitilho marcador e calendário 2027-2028.", 610),
        new("Mochila Notebook Urbana 20L", "mochilas-e-estojos", 189.90m, 229.90m, "backpack", "#34495e", true,
            "Compartimento acolchoado para notebook até 15,6\", bolso antifurto e tecido repelente à água.", 900,
            "Cor", [("Grafite", null, "#34495e"), ("Azul-petróleo", null, "#0a7e8c")]),
        new("Estojo Box Triplo", "mochilas-e-estojos", 44.90m, null, "case", "#e84393", false,
            "Três divisórias com zíper, cabe mais de 100 canetas. Tecido lavável.", 180,
            "Cor", [("Rosa", null, "#e84393"), ("Preto", null, "#2d3436"), ("Azul", null, "#2e86de")]),
        new("Tesoura Escolar Ponta Redonda", "escrita", 12.90m, null, "scissors", "#0984e3", false,
            "Lâminas em aço inox e cabo emborrachado. Segura para crianças.", 40),
    ];

    public static async Task RunAsync(IServiceProvider services, string[] args, ILogger logger)
    {
        var businessId = args.Length > 1 && Guid.TryParse(args[1], out var b) ? b : DemoBusinessId;
        var unitId = args.Length > 2 && Guid.TryParse(args[2], out var u) ? u : DemoUnitId;
        var user = new UserContext(Guid.Empty, businessId, unitId);

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ISalesDbContext>();
        if (await db.Stores.AnyAsync(s => s.BusinessId == businessId))
        {
            logger.LogWarning("A empresa {BusinessId} já tem loja: nada feito.", businessId);
            return;
        }

        var stores = sp.GetRequiredService<StoreService>();
        var design = sp.GetRequiredService<DesignService>();
        var catalog = sp.GetRequiredService<CatalogService>();

        var slug = args.Length > 3 ? args[3] : "ponto-papelaria";
        var store = await stores.CreateAsync(user, new SaveStoreCommand("Ponto Papelaria", slug, "contato@pontopapelaria.com.br",
            "11 4002-8922", "11940028922", "01310100", "Av. Paulista, 1000 — Bela Vista, São Paulo/SP"), default);

        var categoryIds = new Dictionary<string, Guid>();
        var order = 0;
        foreach (var (name, catSlug, description) in Categories)
            categoryIds[catSlug] = (await catalog.SaveCategoryAsync(user, null, new SaveCategoryCommand(name, catSlug, description, order++, true), default)).Id;

        var seed = 0;
        foreach (var p in Products)
        {
            var variants = p.Variants?.Select(v => new SaveVariantCommand(null, v.Name, null, v.Price, null, true)).ToList();
            var dto = await catalog.SaveProductAsync(user, null, new SaveProductCommand(p.Name, null, p.Description, categoryIds[p.Category],
                ProductKind.Physical, ProductStatus.Active, p.Price, p.CompareAt, $"PP-{1000 + seed}", p.Grams, 5, 20, 28, false, p.Featured,
                p.Option, variants), default);
            var colors = p.Variants?.Select(v => v.Color).ToArray() ?? [p.Color, p.Color];
            foreach (var color in colors.Take(3))
            {
                var bytes = ProductArt.Product(p.Art, color, seed++);
                await catalog.AddImageAsync(user, dto.Id, new MemoryStream(bytes), bytes.Length, default);
            }
        }

        // Visual: banners, categorias com imagem, depoimentos e perguntas frequentes
        async Task<string> Upload(byte[] bytes) => (await design.UploadAsync(user, new MemoryStream(bytes), bytes.Length, "image", default)).Key;
        var banner1 = await Upload(ProductArt.Banner("#1f3a5f", ["#f4d03f", "#e17055", "#00b894", "#ffffff"], 1));
        var banner2 = await Upload(ProductArt.Banner("#f6e7d8", ["#e84393", "#6c5ce7", "#00b894", "#fdcb6e"], 2));
        var promo   = await Upload(ProductArt.Banner("#00b894", ["#ffffff", "#fdcb6e", "#2d3436"], 3));
        var story   = await Upload(ProductArt.Product("default", "#e17055", 1));
        var catImages = new Dictionary<string, string>
        {
            ["cadernos"] = await Upload(ProductArt.Product("notebook", "#2e86de", 0)),
            ["escrita"] = await Upload(ProductArt.Product("pen", "#0f3057", 1)),
            ["organizacao"] = await Upload(ProductArt.Product("planner", "#00b894", 0)),
            ["arte-e-pintura"] = await Upload(ProductArt.Product("paints", "#2b2d31", 1)),
            ["mochilas-e-estojos"] = await Upload(ProductArt.Product("backpack", "#34495e", 0)),
        };

        static JsonObject Block(string type, JsonObject settings) =>
            new() { ["id"] = Guid.NewGuid().ToString("N")[..12], ["type"] = type, ["hidden"] = false, ["settings"] = settings };

        var config = new JsonObject
        {
            ["appearance"] = new JsonObject
            {
                ["primaryColor"] = "#1f3a5f", ["accentColor"] = "#e17055", ["backgroundColor"] = "#ffffff", ["surfaceColor"] = "#f6f4f0",
                ["textColor"] = "#1c1917", ["headingFont"] = "DM Sans", ["bodyFont"] = "Inter", ["radius"] = "soft",
                ["buttonStyle"] = "solid", ["headingCase"] = "normal", ["productCard"] = "minimal",
                ["announcement"] = "Frete grátis acima de R$ 199 · Parcele em até 6x", ["announcementLink"] = "/produtos",
            },
            ["menu"] = new JsonArray
            {
                new JsonObject { ["label"] = "Novidades", ["type"] = "all" },
                new JsonObject { ["label"] = "Cadernos", ["type"] = "category", ["target"] = "cadernos" },
                new JsonObject { ["label"] = "Escrita", ["type"] = "category", ["target"] = "escrita" },
                new JsonObject { ["label"] = "Organização", ["type"] = "category", ["target"] = "organizacao" },
                new JsonObject { ["label"] = "Arte", ["type"] = "category", ["target"] = "arte-e-pintura" },
                new JsonObject { ["label"] = "Mochilas", ["type"] = "category", ["target"] = "mochilas-e-estojos" },
                new JsonObject { ["label"] = "Ofertas", ["type"] = "sale" },
            },
            ["footer"] = new JsonObject
            {
                ["about"] = "A Ponto Papelaria nasceu em 2012 em São Paulo para quem ama escrever, organizar e criar. Materiais selecionados, entrega para todo o Brasil.",
                ["instagram"] = "https://instagram.com/", ["showWhatsApp"] = true, ["showPayments"] = true,
            },
            ["seo"] = new JsonObject { ["title"] = "Ponto Papelaria — cadernos, canetas e organização", ["description"] = "Cadernos, canetas, planners, mochilas e materiais de arte com entrega para todo o Brasil." },
            ["home"] = new JsonArray
            {
                Block("hero", new JsonObject
                {
                    ["slides"] = new JsonArray
                    {
                        new JsonObject { ["image"] = banner1, ["title"] = "Volta às aulas 2027", ["subtitle"] = "Cadernos, estojos e mochilas com até 20% off.", ["buttonText"] = "Comprar agora", ["buttonLink"] = "/produtos?sale=1", ["align"] = "left", ["theme"] = "light" },
                        new JsonObject { ["image"] = banner2, ["title"] = "Planeje o seu ano", ["subtitle"] = "Planners e agendas 2027 acabaram de chegar.", ["buttonText"] = "Ver planners", ["buttonLink"] = "/categoria/organizacao", ["align"] = "left", ["theme"] = "dark" },
                    },
                    ["height"] = "large", ["autoplay"] = true,
                }),
                Block("benefits", new JsonObject
                {
                    ["items"] = new JsonArray
                    {
                        new JsonObject { ["icon"] = "truck", ["title"] = "Frete grátis", ["text"] = "Nas compras acima de R$ 199" },
                        new JsonObject { ["icon"] = "card", ["title"] = "Até 6x sem juros", ["text"] = "No cartão de crédito" },
                        new JsonObject { ["icon"] = "pix", ["title"] = "Pix na hora", ["text"] = "Aprovação imediata" },
                        new JsonObject { ["icon"] = "return", ["title"] = "Troca fácil", ["text"] = "Até 7 dias após receber" },
                    },
                }),
                Block("categories", new JsonObject
                {
                    ["title"] = "Compre por categoria", ["style"] = "circle",
                    ["items"] = new JsonArray(catImages.Select(kv => (JsonNode)new JsonObject { ["category"] = categoryIds[kv.Key].ToString(), ["image"] = kv.Value }).ToArray()),
                }),
                Block("products", new JsonObject { ["title"] = "Mais vendidos", ["source"] = "featured", ["limit"] = 8, ["layout"] = "grid", ["buttonText"] = "Ver tudo", ["buttonLink"] = "/produtos" }),
                Block("banner", new JsonObject { ["image"] = promo, ["title"] = "Semana da Organização", ["text"] = "Planners, agendas e post-its com preço especial.", ["buttonText"] = "Aproveitar", ["buttonLink"] = "/categoria/organizacao", ["theme"] = "light" }),
                Block("products", new JsonObject { ["title"] = "Ofertas da semana", ["source"] = "sale", ["limit"] = 8, ["layout"] = "carousel" }),
                Block("textImage", new JsonObject { ["image"] = story, ["title"] = "Feita por quem ama papel", ["text"] = "Somos uma papelaria de bairro que cresceu junto com os clientes. Cada item é testado pela nossa equipe antes de entrar na loja: se não escreve bem, não vende aqui.", ["imageSide"] = "right", ["buttonText"] = "Conheça a loja", ["buttonLink"] = "/pagina/sobre" }),
                Block("testimonials", new JsonObject
                {
                    ["title"] = "Quem comprou, recomenda",
                    ["items"] = new JsonArray
                    {
                        new JsonObject { ["name"] = "Mariana S.", ["text"] = "O planner é lindo e chegou em 2 dias. Embalagem caprichada!", ["rating"] = 5 },
                        new JsonObject { ["name"] = "Rafael T.", ["text"] = "Comprei a mochila para o notebook e superou o que eu esperava.", ["rating"] = 5 },
                        new JsonObject { ["name"] = "Juliana P.", ["text"] = "As canetas gel são ótimas, não falham nem borram.", ["rating"] = 4 },
                    },
                }),
                Block("faq", new JsonObject
                {
                    ["title"] = "Dúvidas frequentes",
                    ["items"] = new JsonArray
                    {
                        new JsonObject { ["question"] = "Qual o prazo de entrega?", ["answer"] = "De 3 a 7 dias úteis após a confirmação do pagamento. Você recebe o código de rastreio por e-mail." },
                        new JsonObject { ["question"] = "Posso retirar na loja?", ["answer"] = "Pode! Escolha \"Retirar na loja\" no checkout e venha buscar na Av. Paulista, 1000." },
                        new JsonObject { ["question"] = "Como faço uma troca?", ["answer"] = "Fale com a gente pelo WhatsApp em até 7 dias após receber, informando o número do pedido." },
                    },
                }),
            },
            ["pages"] = new JsonArray
            {
                new JsonObject
                {
                    ["slug"] = "sobre", ["title"] = "Sobre a Ponto",
                    ["blocks"] = new JsonArray { Block("textImage", new JsonObject { ["image"] = story, ["title"] = "Desde 2012 em São Paulo", ["text"] = "A Ponto Papelaria começou com uma vitrine pequena e muita curiosidade por papel bom. Hoje atendemos o Brasil inteiro, sem perder o cuidado de loja de bairro.", ["imageSide"] = "left" }) },
                },
                new JsonObject
                {
                    ["slug"] = "trocas-e-devolucoes", ["title"] = "Trocas e devoluções",
                    ["blocks"] = new JsonArray { Block("richText", new JsonObject { ["title"] = "Trocas e devoluções", ["text"] = Application.Themes.ThemeCatalog.DefaultReturnPolicy, ["align"] = "left" }) },
                },
            },
        };

        await design.SaveDraftAsync(user, new SaveDesignCommand("classic", config), default);
        await design.PublishAsync(user, default);
        await stores.SetStatusAsync(user, StoreStatus.Active, default);

        // Retirada ligada (a loja tem endereço)
        var shipping = sp.GetRequiredService<ShippingService>();
        foreach (var m in await shipping.ListAsync(user, default))
            if (m.Kind == ShippingKind.Pickup)
                await shipping.SaveAsync(user, m.Id, new SaveShippingMethodCommand(m.Kind, m.Name, "Pronto para retirar em até 2 horas úteis. Av. Paulista, 1000.", 0, null, null, 0, 0, 0, true), default);
        await shipping.SaveAsync(user, null, new SaveShippingMethodCommand(ShippingKind.LocalDelivery, "Motoboy (São Paulo capital)", "Entrega no mesmo dia para pedidos pagos até 14h.",
            14.90m, 149m, [new ZipRangeDto("01000000", "05999999", 14.90m), new ZipRangeDto("08000000", "08499999", 19.90m)], 0, 1, 2, true), default);

        logger.LogInformation("Loja de demonstração criada: {Url} (empresa {BusinessId}).", store.StoreUrl, businessId);
    }
}
