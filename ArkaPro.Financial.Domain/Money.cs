namespace ArkaPro.Financial.Domain;

/// <summary>Valores em reais com 2 casas; divisão em partes que somam exatamente o total.</summary>
public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Divide <paramref name="total"/> em <paramref name="parts"/> partes iguais; os centavos que sobram vão para a última.</summary>
    public static IReadOnlyList<decimal> Split(decimal total, int parts)
    {
        if (parts < 1) parts = 1;
        var each = Math.Floor(total * 100 / parts) / 100;
        var list = Enumerable.Repeat(each, parts).ToList();
        list[^1] = Round(total - each * (parts - 1));
        return list;
    }
}

/// <summary>Datas de calendário (dia no Brasil, guardado como meia-noite UTC), como no arkapro-api.</summary>
public static class CalendarDate
{
    private static readonly TimeZoneInfo Brazil = FindBrazil();

    public static DateTime TodayInBrazil() => DayInBrazil(DateTime.UtcNow);

    public static DateTime DayInBrazil(DateTime utcInstant)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcInstant, DateTimeKind.Utc), Brazil);
        return DateTime.SpecifyKind(local.Date, DateTimeKind.Utc);
    }

    /// <summary>Normaliza uma data vinda do app (só o dia importa).</summary>
    public static DateTime Normalize(DateTime date) => DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);

    private static TimeZoneInfo FindBrazil()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT"); }
    }
}

public static class Text
{
    /// <summary>Remove espaços nas pontas e corta no tamanho máximo; vazio vira null.</summary>
    public static string? Clip(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        return v.Length > maxLength ? v[..maxLength] : v;
    }
}
