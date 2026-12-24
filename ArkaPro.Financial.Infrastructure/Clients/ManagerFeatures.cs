using System.Net.Http.Json;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Financial.Infrastructure.Clients;

/// <summary>Recursos ligados para a empresa no painel (GET internal/businesses/{id}/features).</summary>
public sealed class ManagerFeatures : IManagerFeatures
{
    private readonly HttpClient _http;
    private readonly ManagerSettings _settings;
    private readonly ILogger<ManagerFeatures> _logger;

    public ManagerFeatures(HttpClient http, IOptions<ManagerSettings> settings, ILogger<ManagerFeatures> logger)
    {
        _http     = http;
        _settings = settings.Value;
        _logger   = logger;
    }

    public bool Configured => !string.IsNullOrWhiteSpace(_settings.BaseUrl);

    public async Task<IReadOnlyList<string>?> GetEnabledAsync(Guid businessId, CancellationToken cancellationToken = default)
    {
        if (!Configured) return null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/businesses/{businessId}/features");
            request.Headers.Add("X-Api-Key", _settings.ApiKey);
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<FeaturesResponse>(cancellationToken);
            return body?.Features ?? [];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Painel de gerenciamento indisponível ao consultar os recursos da empresa {BusinessId}.", businessId);
            return null;
        }
    }

    private sealed record FeaturesResponse(Guid BusinessId, List<string> Features);
}
