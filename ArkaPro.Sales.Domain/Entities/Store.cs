using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Domain.Entities;

/// <summary>
/// A loja da empresa (uma por empresa). O visual fica em duas configurações JSON:
/// <see cref="DraftConfig"/> (o que o vendedor está editando, vista na pré-visualização) e
/// <see cref="PublishedConfig"/> (o que os compradores veem). Publicar copia o rascunho e guarda
/// a versão em <see cref="StoreConfigVersion"/>, para poder voltar.
/// </summary>
public class Store
{
    public const int NameMaxLength = 120;
    public const int SlugMinLength = 3;
    public const int SlugMaxLength = 40;

    /// <summary>Subdomínios que não podem virar loja (são do sistema).</summary>
    public static readonly HashSet<string> ReservedSlugs = new(StringComparer.OrdinalIgnoreCase)
    {
        "www", "app", "api", "admin", "lojas", "loja", "pagamentos", "painel", "manager", "mail", "email", "smtp", "ftp",
        "cdn", "img", "static", "assets", "media", "suporte", "ajuda", "blog", "status", "dev", "teste", "test", "staging",
        "arka", "arkapro", "login", "conta", "minhaconta", "checkout", "auth", "ns1", "ns2",
    };

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    /// <summary>Unidade que recebe os avisos de venda (a equipe dela vê o sino).</summary>
    public Guid OperationalUnitId { get; private set; }
    public string Slug { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public StoreStatus Status { get; private set; }
    public string? ContactEmail { get; private set; }
    public string? ContactPhone { get; private set; }
    public string? WhatsApp { get; private set; }
    /// <summary>CEP de origem (retirada e, depois, cotação com transportadoras).</summary>
    public string? OriginZip { get; private set; }
    public string? Address { get; private set; }
    public string ThemeKey { get; private set; } = "classic";
    public string DraftConfig { get; private set; } = "{}";
    public string PublishedConfig { get; private set; } = "{}";
    public int ConfigVersion { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    /// <summary>Último número de pedido (o próximo é +1). Concorrência pelo xmin.</summary>
    public int LastOrderNumber { get; private set; }
    public uint Version { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private Store() { }

    public static Store Create(Guid businessId, Guid operationalUnitId, string slug, string name, string themeKey, string initialConfig) => new()
    {
        Id                = Guid.NewGuid(),
        BusinessId        = businessId,
        OperationalUnitId = operationalUnitId,
        Slug              = NormalizeSlug(slug),
        Name              = Text.Clip(name, NameMaxLength) ?? throw new DomainException("Informe o nome da loja."),
        Status            = StoreStatus.Draft,
        ThemeKey          = themeKey,
        DraftConfig       = initialConfig,
        PublishedConfig   = initialConfig,
        CreatedAt         = DateTime.UtcNow,
    };

    /// <summary>Valida e normaliza o endereço grátis (nomedaloja.arkapro.com.br).</summary>
    public static string NormalizeSlug(string? slug)
    {
        var s = Text.Slug(slug, SlugMaxLength);
        if (s.Length < SlugMinLength) throw new DomainException($"O endereço da loja precisa de pelo menos {SlugMinLength} letras ou números.");
        if (ReservedSlugs.Contains(s)) throw new DomainException("Este endereço é reservado. Escolha outro.");
        return s;
    }

    public void UpdateInfo(string name, string slug, string? contactEmail, string? contactPhone, string? whatsApp, string? originZip, string? address, Guid operationalUnitId)
    {
        Name              = Text.Clip(name, NameMaxLength) ?? throw new DomainException("Informe o nome da loja.");
        Slug              = NormalizeSlug(slug);
        ContactEmail      = Text.Clip(contactEmail, 200);
        ContactPhone      = Text.Clip(contactPhone, 30);
        WhatsApp          = Text.Clip(Text.Digits(whatsApp), 20);
        var zip = Text.Digits(originZip);
        OriginZip         = zip.Length == 0 ? null : zip.Length == 8 ? zip : throw new DomainException("CEP de origem inválido (8 dígitos).");
        Address           = Text.Clip(address, 300);
        OperationalUnitId = operationalUnitId;
        Touch();
    }

    public void SetStatus(StoreStatus status)
    {
        if (status == StoreStatus.Active && PublishedAt is null)
            throw new DomainException("Publique o visual da loja pelo menos uma vez antes de abrir para os compradores.");
        Status = status;
        Touch();
    }

    public void SaveDraft(string themeKey, string config)
    {
        ThemeKey    = themeKey;
        DraftConfig = config;
        Touch();
    }

    /// <summary>Publica o rascunho. Devolve o número da nova versão.</summary>
    public int Publish()
    {
        PublishedConfig = DraftConfig;
        ConfigVersion  += 1;
        PublishedAt     = DateTime.UtcNow;
        Touch();
        return ConfigVersion;
    }

    /// <summary>Volta para uma versão publicada antes (vira o rascunho e a publicada).</summary>
    public int Restore(string themeKey, string config)
    {
        ThemeKey    = themeKey;
        DraftConfig = config;
        return Publish();
    }

    public int NextOrderNumber() => ++LastOrderNumber;

    private void Touch() => UpdatedAt = DateTime.UtcNow;
}

/// <summary>Histórico do visual publicado ("voltar à versão anterior").</summary>
public class StoreConfigVersion
{
    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public int Number { get; private set; }
    public string ThemeKey { get; private set; } = string.Empty;
    public string Config { get; private set; } = "{}";
    public Guid? CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private StoreConfigVersion() { }

    public static StoreConfigVersion Create(Guid storeId, int number, string themeKey, string config, Guid? userId) => new()
    {
        Id = Guid.NewGuid(), StoreId = storeId, Number = number, ThemeKey = themeKey, Config = config,
        CreatedByUserId = userId, CreatedAt = DateTime.UtcNow,
    };
}

/// <summary>Último estado conhecido do módulo de vendas da empresa (painel fora do ar = vale este).</summary>
public class ModuleState
{
    public Guid BusinessId { get; private set; }
    public bool Enabled { get; private set; }
    public DateTime CheckedAt { get; private set; }

    private ModuleState() { }

    public static ModuleState Create(Guid businessId, bool enabled) => new() { BusinessId = businessId, Enabled = enabled, CheckedAt = DateTime.UtcNow };

    public void Set(bool enabled)
    {
        Enabled   = enabled;
        CheckedAt = DateTime.UtcNow;
    }
}
