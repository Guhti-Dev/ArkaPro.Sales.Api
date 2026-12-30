using System.Net;
using System.Net.Http.Json;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Exceptions;
using ArkaPro.Sales.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Infrastructure.Clients;

/// <summary>
/// Rotas internas do ArkaPro.Business.Api (chave Sales:InboundApiKey de lá):
/// internal/financial/businesses/{b}/units, internal/units/{u}/user-ids e internal/businesses/{b}/card.
/// </summary>
public sealed class AppDirectory : IAppDirectory
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly ILogger<AppDirectory> _logger;

    public AppDirectory(HttpClient http, IOptions<AppSettings> settings, ILogger<AppDirectory> logger)
    {
        _http     = http;
        _settings = settings.Value;
        _logger   = logger;
    }

    public async Task<IReadOnlyList<Guid>> GetOperationalUnitsAsync(Guid businessId, CancellationToken cancellationToken = default) =>
        (await SendAsync<UnitsResponse>($"internal/financial/businesses/{businessId}/units", cancellationToken))?.Units ?? [];

    public async Task<IReadOnlyList<Guid>> GetStaffUserIdsAsync(Guid operationalUnitId, CancellationToken cancellationToken = default) =>
        await SendAsync<List<Guid>>($"internal/units/{operationalUnitId}/user-ids", cancellationToken) ?? [];

    public async Task<BusinessCard?> GetCardAsync(Guid businessId, CancellationToken cancellationToken = default)
    {
        var card = await SendAsync<CardResponse>($"internal/businesses/{businessId}/card", cancellationToken);
        return card is null ? null : new BusinessCard(card.BusinessId, card.Name, card.Email, card.Phone);
    }

    private async Task<T?> SendAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        if (string.IsNullOrWhiteSpace(_settings.BaseUrl))
            throw new ServiceUnavailableException("Vendas sem App__BaseUrl: não dá para conferir a empresa.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_settings.BaseUrl.TrimEnd('/') + "/"), path));
            request.Headers.Add("X-Api-Key", _settings.ApiKey);
            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not ServiceUnavailableException)
        {
            _logger.LogWarning(ex, "ArkaPro.Business.Api indisponível em {Path}.", path);
            throw new ServiceUnavailableException("Não foi possível falar com o app agora. Tente de novo em instantes.");
        }
    }

    private sealed record UnitsResponse(Guid BusinessId, List<Guid> Units);
    private sealed record CardResponse(Guid BusinessId, string Name, string? Email, string? Phone);
}
