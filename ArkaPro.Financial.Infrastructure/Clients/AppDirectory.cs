using System.Net;
using System.Net.Http.Json;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain.Exceptions;
using ArkaPro.Financial.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Financial.Infrastructure.Clients;

/// <summary>
/// Rotas internas do arkapro-api para o Financeiro:
/// GET internal/financial/businesses/{b}/units e GET internal/financial/businesses/{b}/clients/{c}.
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

    public async Task<IReadOnlyList<Guid>> GetOperationalUnitsAsync(Guid businessId, CancellationToken cancellationToken = default)
    {
        var body = await SendAsync<UnitsResponse>($"internal/financial/businesses/{businessId}/units", cancellationToken);
        return body?.Units ?? [];
    }

    public async Task<AppClient?> GetClientAsync(Guid businessId, Guid clientId, CancellationToken cancellationToken = default)
    {
        var body = await SendAsync<ClientResponse>($"internal/financial/businesses/{businessId}/clients/{clientId}", cancellationToken);
        return body is null ? null : new AppClient(body.Id, body.Name, body.Document, body.Email, body.Phone);
    }

    private async Task<T?> SendAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        if (string.IsNullOrWhiteSpace(_settings.BaseUrl))
            throw new ServiceUnavailableException("Financeiro sem App__BaseUrl: não dá para conferir a empresa.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Api-Key", _settings.ApiKey);
            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not ServiceUnavailableException)
        {
            _logger.LogWarning(ex, "arkapro-api indisponível em {Path}.", path);
            throw new ServiceUnavailableException("Não foi possível falar com o app agora. Tente de novo em instantes.");
        }
    }

    private sealed record UnitsResponse(Guid BusinessId, List<Guid> Units);
    private sealed record ClientResponse(Guid Id, string Name, string? Document, string? Email, string? Phone);
}
