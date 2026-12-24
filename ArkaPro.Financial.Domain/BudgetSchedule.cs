using ArkaPro.Financial.Domain.Entities;

namespace ArkaPro.Financial.Domain;

/// <summary>
/// Parcelas do título a partir da forma de pagamento do orçamento (decisão do produto):
/// <list type="bullet">
/// <item>% de entrada: entrada na aprovação + restante em 30 dias (100% ou vazio = à vista);</item>
/// <item>N parcelas: iguais, a 1ª na aprovação e as outras a cada 30 dias;</item>
/// <item>Sinal em R$: sinal na aprovação + restante em 30 dias.</item>
/// </list>
/// O prestador ajusta as datas depois, na tela do título.
/// </summary>
public static class BudgetSchedule
{
    public const int DaysBetween = 30;

    public static IReadOnlyList<PlannedInstallment> Build(decimal total, decimal? payment, BudgetPaymentType? type, DateTime approvedOn)
    {
        total = Money.Round(total);
        var first = CalendarDate.Normalize(approvedOn);
        var later = first.AddDays(DaysBetween);

        if (total <= 0) return [];
        switch (type)
        {
            case BudgetPaymentType.Percentage when payment is > 0 and < 100:
            {
                var entry = Money.Round(total * payment.Value / 100);
                return entry <= 0 || entry >= total
                    ? Single(total, first)
                    : [new(first, entry, $"Entrada ({payment.Value:0.##}%)"), new(later, Money.Round(total - entry), "Restante")];
            }
            case BudgetPaymentType.Installments when payment is >= 2:
            {
                var count = (int)Math.Min(Math.Floor(payment.Value), Title.MaxInstallments);
                var parts = Money.Split(total, count);
                return parts.Select((amount, i) => new PlannedInstallment(first.AddDays(DaysBetween * i), amount, $"Parcela {i + 1}/{count}")).ToList();
            }
            case BudgetPaymentType.DownPayment when payment is > 0:
            {
                var entry = Money.Round(payment.Value);
                return entry >= total
                    ? Single(total, first)
                    : [new(first, entry, "Sinal"), new(later, Money.Round(total - entry), "Restante")];
            }
            default:
                return Single(total, first);
        }
    }

    private static IReadOnlyList<PlannedInstallment> Single(decimal total, DateTime date) => [new(date, total, "À vista")];
}
