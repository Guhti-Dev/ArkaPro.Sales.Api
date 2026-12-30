using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Application.Services;

public sealed class ModuleOptions
{
    /// <summary>Chave do módulo no painel (recurso do tipo Módulo).</summary>
    public string Key { get; set; } = "module.sales";

    /// <summary>Sem painel configurado: liga (só para rodar local; em produção fica false).</summary>
    public bool AllowWithoutManager { get; set; }
}

/// <summary>
/// Módulo Financeiro ligado para a empresa? Pergunta ao painel (15 s no Redis) e guarda a resposta
/// no banco. Painel fora: vale o último valor conhecido; sem nenhum, bloqueado (decisão do produto).
/// Desligado: bloqueia as telas do painel e a loja pública sai do ar.
/// </summary>
public sealed class ModuleGate
{
    // Curto: uma exceção do módulo no painel vale aqui em até 15 s (o painel tem cache próprio)
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(15);

    private readonly IManagerFeatures _manager;
    private readonly ICacheStore _cache;
    private readonly ISalesDbContext _db;
    private readonly ModuleOptions _options;
    private readonly ILogger<ModuleGate> _logger;

    public ModuleGate(IManagerFeatures manager, ICacheStore cache, ISalesDbContext db, IOptions<ModuleOptions> options, ILogger<ModuleGate> logger)
    {
        _manager = manager;
        _cache   = cache;
        _db      = db;
        _options = options.Value;
        _logger  = logger;
    }

    public async Task<bool> IsEnabledAsync(Guid businessId, CancellationToken ct = default)
    {
        if (!_manager.Configured) return _options.AllowWithoutManager;

        var key = $"v1:module:{businessId}";
        var cached = await _cache.GetAsync<CachedModule>(key, ct);
        if (cached is not null) return cached.Enabled;

        var features = await _manager.GetEnabledAsync(businessId, ct);
        var state = await _db.ModuleStates.FirstOrDefaultAsync(s => s.BusinessId == businessId, ct);
        if (features is null)
        {
            _logger.LogWarning("Painel não respondeu; módulo da empresa {BusinessId} pelo último valor conhecido ({Value}).", businessId, state?.Enabled.ToString() ?? "nenhum: bloqueado");
            return state?.Enabled ?? false;
        }

        var enabled = features.Contains(_options.Key, StringComparer.OrdinalIgnoreCase);
        if (state is null) _db.ModuleStates.Add(ModuleState.Create(businessId, enabled));
        else if (state.Enabled != enabled || state.CheckedAt < DateTime.UtcNow.AddHours(-1)) state.Set(enabled);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { /* outra requisição gravou ao mesmo tempo: o valor é o mesmo */ }
        await _cache.SetAsync(key, new CachedModule(enabled), Ttl, ct);
        return enabled;
    }

    public async Task EnsureEnabledAsync(Guid businessId, CancellationToken ct = default)
    {
        if (!await IsEnabledAsync(businessId, ct))
            throw new ModuleDisabledException("O módulo Financeiro não está liberado para a sua empresa.");
    }

    private sealed record CachedModule(bool Enabled);
}

/// <summary>A unidade do header pertence à empresa do token? (lista do app, 10 min no Redis)</summary>
public sealed class UnitGuard
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private readonly IAppDirectory _app;
    private readonly ICacheStore _cache;

    public UnitGuard(IAppDirectory app, ICacheStore cache)
    {
        _app   = app;
        _cache = cache;
    }

    public async Task EnsureAsync(Guid businessId, Guid operationalUnitId, CancellationToken ct = default)
    {
        if (operationalUnitId == Guid.Empty) throw new FieldValidationException("X-Operational-Unit-Id", "Informe a unidade operacional.");
        var key = $"v1:units:{businessId}";
        var units = await _cache.GetOrSetAsync(key, c => _app.GetOperationalUnitsAsync(businessId, c), Ttl, ct);
        if (units.Contains(operationalUnitId)) return;

        // Unidade criada há pouco: confere na origem antes de recusar
        units = await _app.GetOperationalUnitsAsync(businessId, ct);
        await _cache.SetAsync(key, units, Ttl, ct);
        if (!units.Contains(operationalUnitId)) throw new ForbiddenException("Unidade operacional não pertence à sua empresa.");
    }
}

/// <summary>Configuração da loja (seção Sales).</summary>
public sealed class SalesOptions
{
    /// <summary>Domínio das lojas grátis: {loja}.{BaseDomain}. Local: localhost:5300 (Chrome e Firefox resolvem *.localhost).</summary>
    public string BaseDomain { get; set; } = "arkapro.com.br";

    /// <summary>https em produção; http local.</summary>
    public string Scheme { get; set; } = "https";

    /// <summary>Endereço desta API na rede interna, para o hub de pagamentos avisar (…/internal/payments/callback).</summary>
    public string CallbackBaseUrl { get; set; } = "http://arkapro-sales-api:8080";

    /// <summary>Segredo que assina os links de pré-visualização e de "acompanhar pedido" (32+ caracteres).</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>Endereço público das imagens (domínio do R2). Vazio = servidas por esta API.</summary>
    public string MediaPublicBaseUrl { get; set; } = string.Empty;

    /// <summary>Tempo para pagar o pedido (o link do Stripe vale até 24 h).</summary>
    public int PaymentTtlHours { get; set; } = 24;

    public string StoreUrl(string slug) => $"{Scheme}://{slug}.{BaseDomain}";
}

/// <summary>
/// Endereços das imagens. Com MediaPublicBaseUrl (R2 público), direto de lá; senão, pela própria
/// API: o painel usa /api/sales/media/… (BFF) e a loja /media/… (servidor da loja).
/// </summary>
public sealed class MediaUrls
{
    private readonly SalesOptions _options;

    public MediaUrls(Microsoft.Extensions.Options.IOptions<SalesOptions> options) => _options = options.Value;

    public string? Panel(string? key) => key is null ? null : Base("/api/sales/media") + "/" + key;

    public string? Public(string? key) => key is null ? null : Base("/media") + "/" + key;

    /// <summary>Tamanho de uma foto de produto (thumb 400, medium 800, large 1600).</summary>
    public static string Size(string key, string size) =>
        key.EndsWith("-large.webp", StringComparison.Ordinal) ? key[..^"-large.webp".Length] + $"-{size}.webp" : key;

    private string Base(string fallback) =>
        string.IsNullOrWhiteSpace(_options.MediaPublicBaseUrl) ? fallback : _options.MediaPublicBaseUrl.TrimEnd('/');
}

/// <summary>
/// Versão do catálogo por empresa no Redis: qualquer mudança em produto, categoria ou loja troca a
/// versão e as listas da loja pública (em cache) deixam de valer na hora.
/// </summary>
public sealed class CatalogVersion
{
    private static readonly TimeSpan Ttl = TimeSpan.FromDays(30);
    private readonly ICacheStore _cache;

    public CatalogVersion(ICacheStore cache) => _cache = cache;

    public async Task<long> GetAsync(Guid businessId, CancellationToken ct) =>
        await _cache.GetAsync<long?>($"v1:catalogver:{businessId}", ct) ?? 0;

    public Task BumpAsync(Guid businessId, CancellationToken ct) =>
        _cache.SetAsync($"v1:catalogver:{businessId}", DateTime.UtcNow.Ticks, Ttl, ct);
}

/// <summary>
/// Links assinados: "acompanhar pedido" (o comprador convidado abre sem conta; o token é
/// recalculado quando preciso, por isso cabe no e-mail) e pré-visualização do rascunho.
/// </summary>
public sealed class SignedLinks
{
    private readonly SalesOptions _options;

    public SignedLinks(Microsoft.Extensions.Options.IOptions<SalesOptions> options) => _options = options.Value;

    public string OrderToken(Guid orderId) => Sign($"order:{orderId:N}")[..32];

    public bool OrderTokenValid(Guid orderId, string? token) =>
        !string.IsNullOrEmpty(token) && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.ASCII.GetBytes(OrderToken(orderId)), System.Text.Encoding.ASCII.GetBytes(token));

    public static string Hash(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    public string OrderUrl(string slug, Guid orderId) => $"{_options.StoreUrl(slug)}/pedido/{orderId}?t={OrderToken(orderId)}";

    public string PreviewToken(Guid storeId, DateTime expiresAt)
    {
        var exp = new DateTimeOffset(expiresAt).ToUnixTimeSeconds();
        return $"{exp}.{Sign($"preview:{storeId:N}.{exp}")[..32]}";
    }

    public bool PreviewValid(Guid storeId, string? token)
    {
        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(_options.Secret)) return false;
        var parts = token.Split('.', 2);
        if (parts.Length != 2 || !long.TryParse(parts[0], out var exp) || DateTimeOffset.FromUnixTimeSeconds(exp) < DateTimeOffset.UtcNow) return false;
        var expected = Sign($"preview:{storeId:N}.{exp}")[..32];
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.ASCII.GetBytes(expected), System.Text.Encoding.ASCII.GetBytes(parts[1]));
    }

    private string Sign(string value)
    {
        if (string.IsNullOrEmpty(_options.Secret) || _options.Secret.Length < 32)
            throw new ArkaPro.Sales.Domain.Exceptions.ServiceUnavailableException("Sales__Secret não configurado (32+ caracteres).");
        var mac = System.Security.Cryptography.HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes(_options.Secret), System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }
}
