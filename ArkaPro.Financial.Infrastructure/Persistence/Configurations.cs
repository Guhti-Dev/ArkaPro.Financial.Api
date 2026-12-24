using ArkaPro.Financial.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArkaPro.Financial.Infrastructure.Persistence;

internal static class MoneyColumns
{
    /// <summary>Valores em reais com 2 casas (até 9.999.999.999,99).</summary>
    public static PropertyBuilder<decimal> AsMoney(this PropertyBuilder<decimal> p) => p.HasPrecision(12, 2);
}

public class FinancialAccountConfiguration : IEntityTypeConfiguration<FinancialAccount>
{
    public void Configure(EntityTypeBuilder<FinancialAccount> b)
    {
        b.HasKey(a => a.Id);
        b.Property(a => a.Name).IsRequired().HasMaxLength(FinancialAccount.NameMaxLength);
        b.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.OpeningBalance).AsMoney();
        b.HasIndex(a => a.BusinessId);
        // Uma conta padrão por empresa
        b.HasIndex(a => new { a.BusinessId, a.IsDefault }).IsUnique().HasFilter("\"PADRAO\"");
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Name).IsRequired().HasMaxLength(Category.NameMaxLength);
        b.Property(c => c.Kind).HasConversion<string>().HasMaxLength(10);
        b.Property(c => c.SystemKey).HasMaxLength(30);
        b.HasIndex(c => new { c.BusinessId, c.Kind, c.Name });
        b.HasIndex(c => new { c.BusinessId, c.SystemKey }).IsUnique().HasFilter("\"CHAVE_SISTEMA\" IS NOT NULL");
    }
}

public class CounterpartyConfiguration : IEntityTypeConfiguration<Counterparty>
{
    public void Configure(EntityTypeBuilder<Counterparty> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.Name).IsRequired().HasMaxLength(Counterparty.NameMaxLength);
        b.Property(c => c.Document).HasMaxLength(Counterparty.DocumentMaxLength);
        b.Property(c => c.Email).HasMaxLength(Counterparty.EmailMaxLength);
        b.Property(c => c.Phone).HasMaxLength(Counterparty.PhoneMaxLength);
        b.Property(c => c.Notes).HasMaxLength(Counterparty.NotesMaxLength);
        b.HasIndex(c => new { c.BusinessId, c.Type });
        // Cliente do app aparece uma vez só por empresa
        b.HasIndex(c => new { c.BusinessId, c.ClientId }).IsUnique().HasFilter("\"CD_CLIENTE\" IS NOT NULL");
    }
}

public class TitleConfiguration : IEntityTypeConfiguration<Title>
{
    public void Configure(EntityTypeBuilder<Title> b)
    {
        b.HasKey(t => t.Id);
        b.Property(t => t.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Origin).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.OriginReference).HasMaxLength(Title.ReferenceMaxLength);
        b.Property(t => t.Description).IsRequired().HasMaxLength(Title.DescriptionMaxLength);
        b.Property(t => t.TotalAmount).AsMoney();
        b.Property(t => t.PaidAmount).AsMoney();
        b.Property(t => t.IssueDate).HasColumnType("date");
        b.Property(t => t.Version).IsRowVersion();   // xmin do Postgres
        b.HasOne(t => t.Counterparty).WithMany().HasForeignKey(t => t.CounterpartyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(t => t.Category).WithMany().HasForeignKey(t => t.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(t => t.Installments).WithOne().HasForeignKey(i => i.TitleId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(t => t.Items).WithOne().HasForeignKey(i => i.TitleId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(t => new { t.BusinessId, t.OperationalUnitId, t.Kind, t.Status });
        b.HasIndex(t => new { t.BusinessId, t.ClientId });
        // Um título por orçamento (ou venda/compra) de origem
        b.HasIndex(t => new { t.BusinessId, t.Origin, t.OriginId }).IsUnique().HasFilter("\"CD_ORIGEM\" IS NOT NULL");
    }
}

public class InstallmentConfiguration : IEntityTypeConfiguration<Installment>
{
    public void Configure(EntityTypeBuilder<Installment> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.Amount).AsMoney();
        b.Property(i => i.PaidAmount).AsMoney();
        b.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(i => i.Description).HasMaxLength(Installment.DescriptionMaxLength);
        b.Property(i => i.DueDate).HasColumnType("date");
        b.Property(i => i.PaidAt).HasColumnType("date");
        b.HasIndex(i => new { i.TitleId, i.Number }).IsUnique();
        b.HasIndex(i => new { i.Status, i.DueDate });
    }
}

public class TitleItemConfiguration : IEntityTypeConfiguration<TitleItem>
{
    public void Configure(EntityTypeBuilder<TitleItem> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.Description).IsRequired().HasMaxLength(TitleItem.DescriptionMaxLength);
        b.Property(i => i.Quantity).HasPrecision(12, 3);
        b.Property(i => i.UnitPrice).AsMoney();
        b.Property(i => i.Total).AsMoney();
        b.HasIndex(i => i.TitleId);
    }
}

public class MovementConfiguration : IEntityTypeConfiguration<Movement>
{
    public void Configure(EntityTypeBuilder<Movement> b)
    {
        b.HasKey(m => m.Id);
        b.Property(m => m.Direction).HasConversion<string>().HasMaxLength(10);
        b.Property(m => m.Origin).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.Amount).AsMoney();
        b.Property(m => m.Date).HasColumnType("date");
        b.Property(m => m.Description).IsRequired().HasMaxLength(Movement.DescriptionMaxLength);
        b.Property(m => m.ReversalReason).HasMaxLength(Movement.ReasonMaxLength);
        b.HasOne(m => m.Account).WithMany().HasForeignKey(m => m.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(m => m.Category).WithMany().HasForeignKey(m => m.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(m => m.Counterparty).WithMany().HasForeignKey(m => m.CounterpartyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Title>().WithMany().HasForeignKey(m => m.TitleId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(m => m.Allocations).WithOne().HasForeignKey(a => a.MovementId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(m => new { m.BusinessId, m.OperationalUnitId, m.Date });
        b.HasIndex(m => m.AccountId);
        b.HasIndex(m => m.TitleId);
        b.HasIndex(m => new { m.BusinessId, m.ClientId });
    }
}

public class MovementAllocationConfiguration : IEntityTypeConfiguration<MovementAllocation>
{
    public void Configure(EntityTypeBuilder<MovementAllocation> b)
    {
        b.HasKey(a => new { a.MovementId, a.InstallmentId });
        b.Property(a => a.Amount).AsMoney();
        b.HasOne<Installment>().WithMany().HasForeignKey(a => a.InstallmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => a.InstallmentId);
    }
}

public class ModuleStateConfiguration : IEntityTypeConfiguration<ModuleState>
{
    public void Configure(EntityTypeBuilder<ModuleState> b)
    {
        b.HasKey(s => s.BusinessId);
        b.Property(s => s.BusinessId).ValueGeneratedNever();
    }
}
