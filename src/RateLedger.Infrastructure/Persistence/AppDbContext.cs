using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Entities;

namespace RateLedger.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, AppRole, Guid>(options), IAppDbContext
{
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<UserTenantAccess> UserTenantAccesses => Set<UserTenantAccess>();

    public DbSet<InterestRateEntry> InterestRateEntries => Set<InterestRateEntry>();
    public DbSet<InterestCase> InterestCases => Set<InterestCase>();
    public DbSet<InterestInvoice> InterestInvoices => Set<InterestInvoice>();
    public DbSet<InterestPayment> InterestPayments => Set<InterestPayment>();
    public DbSet<InterestExpense> InterestExpenses => Set<InterestExpense>();

    public DbSet<LoanPlan> LoanPlans => Set<LoanPlan>();
    public DbSet<LoanExtraPayment> LoanExtraPayments => Set<LoanExtraPayment>();
    public DbSet<LoanRatePhase> LoanRatePhases => Set<LoanRatePhase>();

    public DbSet<McpToken> McpTokens => Set<McpToken>();
    public DbSet<McpCallLog> McpCallLogs => Set<McpCallLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<AppRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        builder.Entity<AppUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        });

        builder.Entity<AppRole>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(500);
        });

        builder.Entity<RolePermission>(e =>
        {
            e.ToTable("role_permissions");
            e.HasKey(x => new { x.RoleId, x.Permission });
            e.Property(x => x.Permission).HasMaxLength(120);
            e.HasOne(x => x.Role).WithMany(r => r.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserPermissionOverride>(e =>
        {
            e.ToTable("user_permission_overrides");
            e.HasKey(x => x.Id);
            e.Property(x => x.Permission).HasMaxLength(120).IsRequired();
            e.HasIndex(x => new { x.UserId, x.Permission }).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.PermissionOverrides).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Tenant>(e =>
        {
            e.ToTable("tenants");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(250).IsRequired();
            e.Property(x => x.TaxIdJib).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.City).HasMaxLength(120);
            e.Property(x => x.InternalNotes).HasMaxLength(2000);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.TaxIdJib).IsUnique();
        });

        builder.Entity<UserTenantAccess>(e =>
        {
            e.ToTable("user_tenant_accesses");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.TenantId }).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.TenantAccesses).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Tenant).WithMany(t => t.UserAccesses).HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        // Kamatne stope
        builder.Entity<InterestRateEntry>(e =>
        {
            e.ToTable("interest_rate_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.AnnualRatePct).HasPrecision(8, 4);
            e.Property(x => x.LegalBasis).HasMaxLength(300).IsRequired();
            e.HasIndex(x => new { x.Jurisdiction, x.EffectiveFrom });
        });

        // Kamatni list — predmeti
        builder.Entity<InterestCase>(e =>
        {
            e.ToTable("interest_cases");
            e.HasKey(x => x.Id);
            e.Property(x => x.CaseNumber).HasMaxLength(64).IsRequired();
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.PartnerName).HasMaxLength(250).IsRequired();
            e.Property(x => x.PartnerJib).HasMaxLength(32);
            e.Property(x => x.PartnerAddress).HasMaxLength(300);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.CustomAnnualRatePct).HasPrecision(8, 4);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.CaseNumber }).IsUnique();
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InterestInvoice>(e =>
        {
            e.ToTable("interest_invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNumber).HasMaxLength(80).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.InterestCaseId, x.DueDate });
            e.HasOne(x => x.InterestCase).WithMany(c => c.Invoices).HasForeignKey(x => x.InterestCaseId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InterestPayment>(e =>
        {
            e.ToTable("interest_payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReferenceNumber).HasMaxLength(80).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.InterestCaseId, x.PaymentDate });
            e.HasOne(x => x.InterestCase).WithMany(c => c.Payments).HasForeignKey(x => x.InterestCaseId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InterestExpense>(e =>
        {
            e.ToTable("interest_expenses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.InterestCaseId, x.ExpenseDate });
            e.HasOne(x => x.InterestCase).WithMany(c => c.Expenses).HasForeignKey(x => x.InterestCaseId).OnDelete(DeleteBehavior.Cascade);
        });

        // Planer kredita
        builder.Entity<LoanPlan>(e =>
        {
            e.ToTable("loan_plans");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.BankName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.PrincipalAmount).HasPrecision(18, 2);
            e.Property(x => x.NominalAnnualRatePct).HasPrecision(8, 4);
            e.Property(x => x.BankQuotedEksPct).HasPrecision(8, 4);
            e.Property(x => x.ProcessingFeePct).HasPrecision(8, 4);
            e.Property(x => x.ProcessingFeeFixed).HasPrecision(18, 2);
            e.Property(x => x.MonthlyAccountFee).HasPrecision(18, 2);
            e.Property(x => x.UpfrontOtherCosts).HasPrecision(18, 2);
            e.Property(x => x.InsuranceUpfront).HasPrecision(18, 2);
            e.Property(x => x.InsuranceMonthly).HasPrecision(18, 2);
            e.Property(x => x.InsuranceAnnual).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LoanExtraPayment>(e =>
        {
            e.ToTable("loan_extra_payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.FeePct).HasPrecision(8, 4);
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasIndex(x => new { x.TenantId, x.LoanPlanId, x.MonthNumber });
            e.HasOne(x => x.LoanPlan).WithMany(p => p.ExtraPayments).HasForeignKey(x => x.LoanPlanId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LoanRatePhase>(e =>
        {
            e.ToTable("loan_rate_phases");
            e.HasKey(x => x.Id);
            e.Property(x => x.AnnualRatePct).HasPrecision(8, 4);
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasIndex(x => new { x.TenantId, x.LoanPlanId, x.FromMonth });
            e.HasOne(x => x.LoanPlan).WithMany(p => p.RatePhases).HasForeignKey(x => x.LoanPlanId).OnDelete(DeleteBehavior.Cascade);
        });

        // MCP & Audit
        builder.Entity<McpToken>(e =>
        {
            e.ToTable("mcp_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.TokenPrefix).HasMaxLength(32).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.McpTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<McpCallLog>(e =>
        {
            e.ToTable("mcp_calls");
            e.HasKey(x => x.Id);
            e.Property(x => x.UserEmail).HasMaxLength(256).IsRequired();
            e.Property(x => x.TokenName).HasMaxLength(150);
            e.Property(x => x.ToolName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Outcome).HasMaxLength(64).IsRequired();
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => x.CalledAt);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.UserEmail).HasMaxLength(256);
            e.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => x.TenantId);
        });
    }
}
