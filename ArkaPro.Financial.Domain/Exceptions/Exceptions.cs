namespace ArkaPro.Financial.Domain.Exceptions;

/// <summary>Regra de negócio violada (vira 422, como no arkapro-api). A mensagem vai para o usuário.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

/// <summary>Sem token válido (vira 401).</summary>
public class UnauthorizedException : Exception
{
    public UnauthorizedException(string message) : base(message) { }
}

/// <summary>Registro não encontrado ou de outra empresa (vira 404).</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

/// <summary>Sem permissão para a ação (vira 403).</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}

/// <summary>Módulo Financeiro desligado para a empresa (vira 403 module_disabled; o app mostra a tela de bloqueio).</summary>
public class ModuleDisabledException : Exception
{
    public ModuleDisabledException(string message) : base(message) { }
}

/// <summary>Dependência fora (painel, arkapro-api) — vira 503, "tente de novo".</summary>
public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Erros de validação por campo (vira 400 validation_error), no mesmo formato do arkapro-api.</summary>
public class FieldValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public FieldValidationException(IReadOnlyDictionary<string, string[]> errors, string? title = null)
        : base(title ?? errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Dados inválidos.")
        => Errors = errors;

    public FieldValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] }) { }
}

/// <summary>Alguém mudou o mesmo título ao mesmo tempo (vira 409; o app recarrega e tenta de novo).</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}
