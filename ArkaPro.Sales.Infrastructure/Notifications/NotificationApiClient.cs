using System.Net.Http.Json;
using System.Text.Json;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Infrastructure.Notifications;

/// <summary>
/// arkapro-notification-api (rede interna, X-Api-Key). Sem BaseUrl, só registra no log e segue
/// (bom para desenvolvimento). Falha de rede/servidor = exceção: a outbox tenta de novo.
/// </summary>
public sealed class NotificationApiClient : INotificationClient
{
    public const string Origin = "arkapro-sales";
    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    private readonly HttpClient _http;
    private readonly NotificationSettings _settings;
    private readonly ILogger<NotificationApiClient> _logger;

    public NotificationApiClient(HttpClient http, IOptions<NotificationSettings> settings, ILogger<NotificationApiClient> logger)
    {
        _http     = http;
        _settings = settings.Value;
        _logger   = logger;
    }

    private bool Configured => _http.BaseAddress is not null;

    public async Task SendEmailAsync(string template, string to, string? toName, object data, string? reference, string? idempotencyKey = null, CancellationToken ct = default)
    {
        if (!Configured)
        {
            _logger.LogWarning("Notification__BaseUrl vazio: e-mail '{Template}' para {To} não enviado. Dados: {Data}", template, to, JsonSerializer.Serialize(data, Json));
            return;
        }
        await PostAsync("api/notifications/email", new { template, to, toName, data, origin = Origin, reference, idempotencyKey, waitForDelivery = false }, $"e-mail '{template}'", ct);
    }

    public async Task SendInAppAsync(string template, IReadOnlyCollection<Guid> recipients, Guid businessId, object data, string reference, string idempotencyKey,
        CancellationToken ct = default)
    {
        if (!Configured)
        {
            _logger.LogWarning("Notification__BaseUrl vazio: aviso '{Template}' não criado.", template);
            return;
        }
        await PostAsync("api/notifications/in-app", new { template, recipients, businessId, data, origin = Origin, reference, idempotencyKey }, $"aviso '{template}'", ct);
    }

    private async Task PostAsync(string path, object body, string what, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Add("X-Api-Key", _settings.ApiKey);
        using var response = await _http.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return;
        var text = await response.Content.ReadAsStringAsync(ct);
        throw new InvalidOperationException($"Notification-api respondeu {(int)response.StatusCode} para {what}: {(text.Length > 300 ? text[..300] : text)}");
    }
}
