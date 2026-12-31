using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Exceptions;
using ArkaPro.Sales.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Infrastructure.Payments;

/// <summary>
/// Cliente do arkapro-payment-api. Cada empresa é um recebedor "biz-{id}" com as contas dela;
/// o dinheiro da venda vai direto para a conta do vendedor. As chaves nunca voltam por aqui.
/// </summary>
public sealed class PaymentApiClient : IPaymentApi
{
    private const string ApiKeyHeader = "X-Api-Key";
    private const string ActorHeader  = "X-Actor";
    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    private readonly HttpClient _http;
    private readonly PaymentSettings _settings;
    private readonly ILogger<PaymentApiClient> _logger;

    public PaymentApiClient(HttpClient http, IOptions<PaymentSettings> settings, ILogger<PaymentApiClient> logger)
    {
        _http     = http;
        _settings = settings.Value;
        _logger   = logger;
    }

    public bool Configured => _http.BaseAddress is not null && !string.IsNullOrWhiteSpace(_settings.ApiKey);

    private static string M(string merchant) => Uri.EscapeDataString(merchant);

    public async Task EnsureMerchantAsync(string merchant, string name, Guid businessId, CancellationToken ct = default) =>
        await SendAsync<JsonElement?>(HttpMethod.Put, $"internal/merchants/{M(merchant)}", new { name, type = "Business", externalId = businessId.ToString() }, null, ct);

    public async Task<IReadOnlyList<PaymentProviderDto>> ProvidersAsync(CancellationToken ct = default) =>
        await SendAsync<List<PaymentProviderDto>>(HttpMethod.Get, "internal/gateways/providers", null, null, ct) ?? [];

    public async Task<IReadOnlyList<PaymentGatewayDto>> GatewaysAsync(string merchant, CancellationToken ct = default) =>
        await SendAsync<List<PaymentGatewayDto>>(HttpMethod.Get, $"internal/merchants/{M(merchant)}/gateways", null, null, ct) ?? [];

    public async Task<PaymentGatewayDto> CreateGatewayAsync(string merchant, string actor, SavePaymentGatewayCommand command, CancellationToken ct = default) =>
        await SendAsync<PaymentGatewayDto>(HttpMethod.Post, $"internal/merchants/{M(merchant)}/gateways", command, actor, ct) ?? throw Empty();

    public async Task<PaymentGatewayDto> UpdateGatewayAsync(string merchant, string actor, Guid id, SavePaymentGatewayCommand command, CancellationToken ct = default) =>
        await SendAsync<PaymentGatewayDto>(HttpMethod.Put, $"internal/merchants/{M(merchant)}/gateways/{id}", command, actor, ct) ?? throw Empty();

    public async Task<IReadOnlyList<PaymentGatewayDto>> SetDefaultGatewayAsync(string merchant, string actor, Guid id, CancellationToken ct = default) =>
        await SendAsync<List<PaymentGatewayDto>>(HttpMethod.Post, $"internal/merchants/{M(merchant)}/gateways/{id}/default", null, actor, ct) ?? [];

    public async Task DeleteGatewayAsync(string merchant, string actor, Guid id, CancellationToken ct = default) =>
        await SendAsync<JsonElement?>(HttpMethod.Delete, $"internal/merchants/{M(merchant)}/gateways/{id}", null, actor, ct);

    public async Task<PaymentChargeDto> CreateChargeAsync(string merchant, CreatePaymentChargeRequest request, CancellationToken ct = default) =>
        await SendAsync<PaymentChargeDto>(HttpMethod.Post, $"internal/merchants/{M(merchant)}/charges", request, null, ct) ?? throw Empty();

    public async Task<PaymentChargeDto> GetChargeAsync(string merchant, Guid chargeId, CancellationToken ct = default) =>
        await SendAsync<PaymentChargeDto>(HttpMethod.Get, $"internal/merchants/{M(merchant)}/charges/{chargeId}", null, null, ct) ?? throw Empty();

    public async Task<PaymentChargeDto> ConfirmChargeAsync(string merchant, Guid chargeId, string? slug, string? transactionNsu, CancellationToken ct = default) =>
        await SendAsync<PaymentChargeDto>(HttpMethod.Post, $"internal/merchants/{M(merchant)}/charges/{chargeId}/confirm", new { slug, transactionNsu }, null, ct)
        ?? throw Empty();

    public async Task<PaymentMerchantPurge> DeleteMerchantAsync(string merchant, CancellationToken ct = default)
    {
        try
        {
            return await SendAsync<PaymentMerchantPurge>(HttpMethod.Delete, $"internal/merchants/{M(merchant)}", null, null, ct) ?? new PaymentMerchantPurge(0, 0, 0);
        }
        catch (NotFoundException) { return new PaymentMerchantPurge(0, 0, 0); }   // já não existia
    }

    public bool VerifySignature(string body, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey) || string.IsNullOrWhiteSpace(signatureHeader)) return false;
        const string prefix = "sha256=";
        var provided = signatureHeader.Trim();
        if (!provided.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_settings.ApiKey), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(provided[prefix.Length..].ToLowerInvariant()));
    }

    private static ServiceUnavailableException Empty() => new("Serviço de pagamentos respondeu vazio.");

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, string? actor, CancellationToken ct)
    {
        if (!Configured) throw new ServiceUnavailableException("Serviço de pagamentos não configurado (Payment__BaseUrl e Payment__ApiKey).");

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(ApiKeyHeader, _settings.ApiKey);
        if (!string.IsNullOrWhiteSpace(actor)) request.Headers.Add(ActorHeader, actor);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);

        HttpResponseMessage response;
        try { response = await _http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Serviço de pagamentos não respondeu ({Method} {Path}).", method, path);
            throw new ServiceUnavailableException("Serviço de pagamentos indisponível. Tente de novo em instantes.", ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NoContent) return default;
            var text = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
                return string.IsNullOrWhiteSpace(text) ? default : JsonSerializer.Deserialize<T>(text, Json);

            var title = ReadTitle(text);
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotFound:
                    throw new NotFoundException(title ?? "Não encontrado no serviço de pagamentos.");
                case HttpStatusCode.BadRequest:
                case HttpStatusCode.Conflict:
                case HttpStatusCode.BadGateway:   // o gateway recusou: a mensagem é para o usuário
                    throw new DomainException(title ?? "O serviço de pagamentos recusou o pedido.");
                case HttpStatusCode.Unauthorized:
                case HttpStatusCode.Forbidden:
                    _logger.LogError("Serviço de pagamentos recusou a chave das vendas ({Status}). Confira Payment__ApiKey e Clients lá.", (int)response.StatusCode);
                    throw new ServiceUnavailableException("As vendas não estão autorizadas no serviço de pagamentos (Payment__ApiKey).");
                default:
                    _logger.LogWarning("Serviço de pagamentos respondeu {Status} em {Method} {Path}: {Title}", (int)response.StatusCode, method, path, title);
                    throw new ServiceUnavailableException(title ?? "Serviço de pagamentos com erro. Tente de novo em instantes.");
            }
        }
    }

    private static string? ReadTitle(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        }
        catch (JsonException) { return null; }
    }
}
