namespace ArkaPro.Financial.Infrastructure.Settings;

/// <summary>Cache distribuído (o Redis da VPS, com prefixo próprio). Vazio = sem cache.</summary>
public class RedisSettings
{
    public string? ConnectionString { get; set; }
    public string KeyPrefix { get; set; } = "arka:financial";
}

/// <summary>
/// Painel de gerenciamento (módulo ligado por empresa). Na VPS: Manager__BaseUrl=http://arkapro-manager-api:8080
/// e Manager__ApiKey (= Internal__ApiKey do painel). Sem BaseUrl, vale Module__AllowWithoutManager.
/// </summary>
public class ManagerSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// arkapro-api (unidades e clientes da empresa). Na VPS: App__BaseUrl=http://arkapro-backend:8080
/// e App__ApiKey (= Financial__InboundApiKey de lá).
/// </summary>
public class AppSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Validação do token de acesso emitido pelo ArkaPro.Auth.Api (RS256, chaves no JWKS).</summary>
public class AuthSettings
{
    public string JwksUrl { get; set; } = string.Empty;
    public string Issuer { get; set; } = "arkapro-auth";
    public string Audience { get; set; } = "arkapro-app";
}
