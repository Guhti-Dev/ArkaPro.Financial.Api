using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace ArkaPro.Financial.Infrastructure.Security;

/// <summary>Serviço autorizado a chamar as rotas internas.</summary>
public sealed record Caller(string Name);

public sealed class ClientDefinition
{
    public string Name { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// Serviços que chamam as rotas internas do Financeiro (seção Clients): hoje só o arkapro-api
/// (orçamentos aprovados e exclusão da empresa). Clients__0__Name=arkapro-api, Clients__0__ApiKey=...
/// </summary>
public sealed class ClientRegistry
{
    private readonly IReadOnlyList<ClientDefinition> _clients;

    public ClientRegistry(IConfiguration configuration)
    {
        _clients = (configuration.GetSection("Clients").Get<List<ClientDefinition>>() ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.ApiKey))
            .ToList();
        var duplicated = _clients.GroupBy(c => c.ApiKey).FirstOrDefault(g => g.Count() > 1);
        if (duplicated is not null) throw new InvalidOperationException("Dois serviços em Clients com a mesma ApiKey: cada um precisa da sua.");
        if (_clients.Any(c => c.ApiKey.Length < 32)) throw new InvalidOperationException("ApiKey de Clients curta demais (mínimo 32 caracteres; gere com: openssl rand -hex 32).");
    }

    public int Count => _clients.Count;

    /// <summary>Dono da chave (comparação em tempo constante com todas).</summary>
    public Caller? Authenticate(string? apiKey)
    {
        if (string.IsNullOrEmpty(apiKey)) return null;
        var provided = Encoding.UTF8.GetBytes(apiKey);
        ClientDefinition? match = null;
        foreach (var client in _clients)
            if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(client.ApiKey), provided)) match = client;
        return match is null ? null : new Caller(match.Name);
    }
}
