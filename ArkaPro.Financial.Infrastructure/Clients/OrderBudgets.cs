using System.Net.Http.Json;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain.Exceptions;
using ArkaPro.Financial.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Financial.Infrastructure.Clients;

/// <summary>
/// Rotas internas do ArkaPro.Order.Api para o Financeiro: GET internal/financial/businesses/{b}/closed-budgets
/// e POST internal/financial/businesses/{b}/resync.
/// </summary>
public sealed class OrderBudgets : IOrderBudgets
{
    private readonly HttpClient _http;
    private readonly OrderSettings _settings;
    private readonly ILogger<OrderBudgets> _logger;

    public OrderBudgets(HttpClient http, IOptions<OrderSettings> settings, ILogger<OrderBudgets> logger)
    {
        _http     = http;
        _settings = settings.Value;
        _logger   = logger;
    }

    public async Task<IReadOnlyList<Guid>> GetClosedAsync(Guid businessId, CancellationToken cancellationToken = default) =>
        await SendAsync<List<Guid>>(HttpMethod.Get, $"internal/financial/businesses/{businessId}/closed-budgets", null, cancellationToken) ?? [];

    public async Task<int> ResyncAsync(Guid businessId, IReadOnlyCollection<Guid> publicIds, CancellationToken cancellationToken = default)
    {
        if (publicIds.Count == 0) return 0;
        var body = await SendAsync<ResyncResponse>(HttpMethod.Post, $"internal/financial/businesses/{businessId}/resync",
            new { publicIds }, cancellationToken);
        return body?.Queued ?? 0;
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? payload, CancellationToken cancellationToken) where T : class
    {
        if (string.IsNullOrWhiteSpace(_settings.BaseUrl))
            throw new ServiceUnavailableException("Financeiro sem Order__BaseUrl: não dá para buscar os orçamentos.");
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(new Uri(_settings.BaseUrl.TrimEnd('/') + "/"), path));
            request.Headers.Add("X-Api-Key", _settings.ApiKey);
            if (payload is not null) request.Content = JsonContent.Create(payload);
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not ServiceUnavailableException)
        {
            _logger.LogWarning(ex, "ArkaPro.Order.Api indisponível em {Path}.", path);
            throw new ServiceUnavailableException("Não foi possível buscar os orçamentos agora. Tente de novo em instantes.");
        }
    }

    private sealed record ResyncResponse(int Queued);
}
