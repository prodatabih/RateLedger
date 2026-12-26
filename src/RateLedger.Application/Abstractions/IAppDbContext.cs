using Microsoft.EntityFrameworkCore;
using RateLedger.Domain.Entities;

namespace RateLedger.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<AppRole> Roles { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserPermissionOverride> UserPermissionOverrides { get; }

    DbSet<Tenant> Tenants { get; }
    DbSet<UserTenantAccess> UserTenantAccesses { get; }

    DbSet<InterestRateEntry> InterestRateEntries { get; }
    DbSet<InterestCase> InterestCases { get; }
    DbSet<InterestInvoice> InterestInvoices { get; }
    DbSet<InterestPayment> InterestPayments { get; }
    DbSet<InterestExpense> InterestExpenses { get; }

    DbSet<LoanPlan> LoanPlans { get; }
    DbSet<LoanExtraPayment> LoanExtraPayments { get; }
    DbSet<LoanRatePhase> LoanRatePhases { get; }

    DbSet<McpToken> McpTokens { get; }
    DbSet<McpCallLog> McpCallLogs { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
