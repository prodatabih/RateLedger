using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;

namespace RateLedger.Infrastructure.Persistence;

/// <summary>
/// Inicijalni seed rola, zakonskih kamatnih stopa BiH (FBiH/RS/BD), RLS politika na PostgreSQL-u i razvojnog naloga.
/// </summary>
public static class DbSeeder
{
    public const string AdminRoleName = "Administrator";
    public const string AccountantRoleName = "Finansijski operater";
    public const string ViewerRoleName = "Pregledač";
    public const string SelfServiceRoleName = "Samostalni korisnik";

    public static async Task SeedAsync(
        AppDbContext db,
        UserManager<AppUser> userManager,
        RoleManager<AppRole> roleManager,
        bool isDevelopment,
        IConfiguration? configuration = null,
        CancellationToken ct = default)
    {
        await MigrateDatabaseAsync(db, ct);
        await EnsurePostgresRlsPoliciesAsync(db, ct);
        await SeedStatutoryInterestRatesAsync(db, ct);

        await EnsureRoleAsync(db, roleManager, AdminRoleName,
            "Puni pristup svim firmama, kamatnim listovima, kreditnim planovima, stopama, ulogama i revizijskom logu.",
            Permissions.All, ct);

        await EnsureRoleAsync(db, roleManager, AccountantRoleName,
            "Operativni rad za dodijeljene firme (kamatni listovi, planer kredita, izvoz PDF/Excel).",
            [
                Permissions.TenantsAssignedRead,
                Permissions.RatesAllRead,
                Permissions.InterestAssignedRead,
                Permissions.InterestAssignedWrite,
                Permissions.InterestAssignedExport,
                Permissions.LoansAssignedRead,
                Permissions.LoansAssignedWrite,
                Permissions.LoansAssignedExport,
                Permissions.McpUse
            ], ct);

        await EnsureRoleAsync(db, roleManager, ViewerRoleName,
            "Read-only pristup dodijeljenoj firmi, kamatnim listovima i kreditnim planovima.",
            [
                Permissions.TenantsAssignedRead,
                Permissions.RatesAllRead,
                Permissions.InterestAssignedRead,
                Permissions.InterestAssignedExport,
                Permissions.LoansAssignedRead,
                Permissions.LoansAssignedExport
            ], ct);

        await EnsureRoleAsync(db, roleManager, SelfServiceRoleName,
            "Samostalni korisnik registrovan putem aplikacije: upravlja isključivo svojim firmama, kamatnim listovima i kreditnim planovima.",
            [
                Permissions.TenantsAssignedRead,
                Permissions.TenantsAssignedWrite,
                Permissions.RatesAllRead,
                Permissions.InterestAssignedRead,
                Permissions.InterestAssignedWrite,
                Permissions.InterestAssignedExport,
                Permissions.LoansAssignedRead,
                Permissions.LoansAssignedWrite,
                Permissions.LoansAssignedExport,
                Permissions.McpUse
            ], ct);

        if (isDevelopment)
        {
            await SeedDevelopmentDataAsync(db, userManager, ct);
        }

        await SeedConfiguredAdminAsync(userManager, configuration);
    }

    private static async Task SeedStatutoryInterestRatesAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.InterestRateEntries.AnyAsync(ct))
            return;

        db.InterestRateEntries.AddRange(
            // Federacija BiH — Zakon o visini stope zatezne kamate (Sl. novine FBiH 27/01, 51/01, 101/16, 18/20)
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.FBiH,
                EffectiveFrom = new DateOnly(2004, 6, 16),
                EffectiveTo = new DateOnly(2020, 2, 26),
                AnnualRatePct = 12.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate FBiH (Sl. novine FBiH 27/01, 51/01, 101/16)",
                IsSystem = true
            },
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.FBiH,
                EffectiveFrom = new DateOnly(2020, 2, 27),
                EffectiveTo = null,
                AnnualRatePct = 10.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate FBiH (Sl. novine FBiH 18/20)",
                IsSystem = true
            },
            // Republika Srpska — Zakon o visini stope zatezne kamate RS (uredljivo po polugodišnjim objavama)
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.RS,
                EffectiveFrom = new DateOnly(2010, 1, 1),
                EffectiveTo = new DateOnly(2021, 12, 31),
                AnnualRatePct = 12.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate RS (raniji period)",
                IsSystem = true
            },
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.RS,
                EffectiveFrom = new DateOnly(2022, 1, 1),
                EffectiveTo = new DateOnly(2023, 12, 31),
                AnnualRatePct = 8.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate RS (Sl. glasnik RS 109/21 — bazna stopa + 8%)",
                IsSystem = true
            },
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.RS,
                EffectiveFrom = new DateOnly(2024, 1, 1),
                EffectiveTo = null,
                AnnualRatePct = 10.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate RS (aktuelna referentna stopa — uredljivo u šifarniku)",
                IsSystem = true
            },
            // Brčko distrikt BiH
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.BrckoDistrikt,
                EffectiveFrom = new DateOnly(2004, 1, 1),
                EffectiveTo = new DateOnly(2020, 12, 31),
                AnnualRatePct = 12.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate Brčko distrikta BiH (raniji period)",
                IsSystem = true
            },
            new InterestRateEntry
            {
                Jurisdiction = Jurisdiction.BrckoDistrikt,
                EffectiveFrom = new DateOnly(2021, 1, 1),
                EffectiveTo = null,
                AnnualRatePct = 10.00m,
                LegalBasis = "Zakon o visini stope zatezne kamate Brčko distrikta BiH",
                IsSystem = true
            }
        );

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureRoleAsync(
        AppDbContext db,
        RoleManager<AppRole> roleManager,
        string name,
        string description,
        IEnumerable<string> permissions,
        CancellationToken ct)
    {
        var role = await roleManager.FindByNameAsync(name);
        if (role is null)
        {
            role = new AppRole
            {
                Name = name,
                Description = description,
                IsSystem = true
            };
            var result = await roleManager.CreateAsync(role);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Kreiranje role {name} nije uspjelo: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        var existing = (await db.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .Select(rp => rp.Permission)
            .ToListAsync(ct))
            .ToHashSet();

        foreach (var perm in permissions.Where(Permissions.Exists))
        {
            if (!existing.Contains(perm))
            {
                db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Permission = perm });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDevelopmentDataAsync(
        AppDbContext db,
        UserManager<AppUser> userManager,
        CancellationToken ct)
    {
        const string adminEmail = "admin@servis.local";
        if (await userManager.FindByEmailAsync(adminEmail) is null)
        {
            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Administrator (Razvoj)",
                IsActive = true,
                MustChangePassword = false,
                IsLinkedToProfile = true,
                MaxTenantsAllowed = 100
            };
            var created = await userManager.CreateAsync(admin, "Admin123!");
            if (created.Succeeded)
                await userManager.AddToRoleAsync(admin, AdminRoleName);
        }

        // Demo firma za razvojno testiranje ako nijedna ne postoji
        var demoTenant = await db.Tenants.FirstOrDefaultAsync(t => t.Code == "DEMO", ct);
        if (demoTenant is null)
        {
            demoTenant = new Tenant
            {
                Code = "DEMO",
                Name = "Demo Kompanija d.o.o.",
                TaxIdJib = "4200000000001",
                Jurisdiction = Jurisdiction.FBiH,
                Currency = "BAM",
                Address = "Zmaja od Bosne 1",
                City = "Sarajevo",
                IsActive = true
            };
            db.Tenants.Add(demoTenant);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.InterestCases.AnyAsync(c => c.TenantId == demoTenant.Id, ct))
        {
            var inv1 = new InterestInvoice
            {
                TenantId = demoTenant.Id,
                InvoiceNumber = "RN-2026-014",
                IssueDate = new DateOnly(2026, 1, 10),
                DueDate = new DateOnly(2026, 1, 25),
                Amount = 12500.00m,
                Description = "Isporuka opreme po ugovoru 01/26"
            };
            var inv2 = new InterestInvoice
            {
                TenantId = demoTenant.Id,
                InvoiceNumber = "RN-2026-038",
                IssueDate = new DateOnly(2026, 3, 5),
                DueDate = new DateOnly(2026, 3, 20),
                Amount = 8400.00m,
                Description = "Održavanje i montaža — Q1"
            };

            var demoCase = new InterestCase
            {
                TenantId = demoTenant.Id,
                CaseNumber = "KL-2026-001",
                Title = "Obračun zatezne kamate — Kupac Primjer d.o.o.",
                PartnerName = "Kupac Primjer d.o.o.",
                PartnerJib = "4200000008888",
                PartnerAddress = "Maršala Tita 15, Sarajevo",
                Currency = "BAM",
                CalculationDate = DateOnly.FromDateTime(DateTime.UtcNow),
                RateType = InterestRateType.StatutoryFBiH,
                Method = InterestCalculationMethod.Proportional,
                DayCount = DayCountConvention.ActualActual,
                AllocationOrder = PaymentAllocationOrder.PrincipalFirst,
                CapInterestAtPrincipal = true,
                Invoices = [inv1, inv2],
                Payments =
                [
                    new InterestPayment
                    {
                        TenantId = demoTenant.Id,
                        ReferenceNumber = "IZV-042",
                        PaymentDate = new DateOnly(2026, 4, 15),
                        Amount = 7000.00m,
                        LinkedInvoiceId = inv1.Id,
                        Description = "Djelimična uplata po opomeni"
                    }
                ]
            };
            db.InterestCases.Add(demoCase);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.LoanPlans.AnyAsync(p => p.TenantId == demoTenant.Id, ct))
        {
            db.LoanPlans.AddRange(
                new LoanPlan
                {
                    TenantId = demoTenant.Id,
                    Name = "Investicijski kredit — Ponuda A",
                    BankName = "Banka A (Fiksna stopa)",
                    Currency = "BAM",
                    DisbursementDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    PrincipalAmount = 100000m,
                    TermMonths = 60,
                    NominalAnnualRatePct = 5.45m,
                    BankQuotedEksPct = 6.18m,
                    RepaymentType = LoanRepaymentType.Annuity,
                    ProcessingFeePct = 1.00m,
                    ProcessingFeeHandling = LoanFeeHandling.DeductedUpfront,
                    MonthlyAccountFee = 6.00m,
                    UpfrontOtherCosts = 250m
                },
                new LoanPlan
                {
                    TenantId = demoTenant.Id,
                    Name = "Investicijski kredit — Ponuda B",
                    BankName = "Banka B (Niža NKS, viša obrada)",
                    Currency = "BAM",
                    DisbursementDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    PrincipalAmount = 100000m,
                    TermMonths = 60,
                    NominalAnnualRatePct = 5.20m,
                    BankQuotedEksPct = 6.45m,
                    RepaymentType = LoanRepaymentType.Annuity,
                    ProcessingFeePct = 2.00m,
                    ProcessingFeeHandling = LoanFeeHandling.DeductedUpfront,
                    MonthlyAccountFee = 10.00m,
                    UpfrontOtherCosts = 400m
                }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    public const string DefaultAdminEmail = "admin@biztools.ba";

    private static async Task SeedConfiguredAdminAsync(
        UserManager<AppUser> userManager,
        IConfiguration? configuration)
    {
        var configuredEmail = configuration?["Seed:AdminEmail"]?.Trim();
        var email = string.IsNullOrWhiteSpace(configuredEmail) ? DefaultAdminEmail : configuredEmail;
        var password = configuration?["Seed:AdminPassword"];

        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, AdminRoleName))
            {
                await userManager.AddToRoleAsync(existing, AdminRoleName);
            }
            if (await userManager.IsInRoleAsync(existing, SelfServiceRoleName))
            {
                await userManager.RemoveFromRoleAsync(existing, SelfServiceRoleName);
            }

            var needsUpdate = false;
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                needsUpdate = true;
            }
            if (existing.MaxTenantsAllowed < 100)
            {
                existing.MaxTenantsAllowed = 100;
                needsUpdate = true;
            }
            if (needsUpdate)
            {
                await userManager.UpdateAsync(existing);
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(password))
            return;

        var fullName = configuration?["Seed:AdminFullName"];
        var admin = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(fullName) ? "Administrator sistema" : fullName.Trim(),
            IsActive = true,
            MustChangePassword = true,
            IsLinkedToProfile = true,
            MaxTenantsAllowed = 100
        };

        var created = await userManager.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                $"Kreiranje inicijalnog administratora nije uspjelo: {string.Join(", ", created.Errors.Select(e => e.Description))}");
        }

        var roleResult = await userManager.AddToRoleAsync(admin, AdminRoleName);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Dodjela role {AdminRoleName} inicijalnom administratoru nije uspjela: {string.Join(", ", roleResult.Errors.Select(e => e.Description))}");
        }
    }

    private static async Task MigrateDatabaseAsync(AppDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql())
        {
            await db.Database.EnsureCreatedAsync(ct);
            return;
        }

        await EnsurePostgresDatabaseExistsAsync(db, ct);
        await db.Database.MigrateAsync(ct);
    }

    private static async Task EnsurePostgresDatabaseExistsAsync(AppDbContext db, CancellationToken ct)
    {
        var connStr = db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connStr)) return;

        var builder = new Npgsql.NpgsqlConnectionStringBuilder(connStr);
        var targetDb = builder.Database;
        if (string.IsNullOrWhiteSpace(targetDb) || string.Equals(targetDb, "postgres", StringComparison.OrdinalIgnoreCase))
            return;

        if (!targetDb.All(c => char.IsLetterOrDigit(c) || c is '_' or '-'))
            return;

        builder.Database = "postgres";
        builder.Pooling = false;

        try
        {
            await using var adminConn = new Npgsql.NpgsqlConnection(builder.ConnectionString);
            await adminConn.OpenAsync(ct);

            await using var checkCmd = adminConn.CreateCommand();
            checkCmd.CommandText = "SELECT 1 FROM pg_database WHERE datname = @name;";
            checkCmd.Parameters.AddWithValue("name", targetDb);
            var exists = await checkCmd.ExecuteScalarAsync(ct);

            if (exists is null)
            {
                await using var createCmd = adminConn.CreateCommand();
                createCmd.CommandText = $"CREATE DATABASE \"{targetDb}\";";
                await createCmd.ExecuteNonQueryAsync(ct);
            }
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42501")
        {
            // Nastavi prema MigrateAsync ako korisnik nema pristup sistemskoj bazi postgres
        }
    }

    private static async Task EnsurePostgresRlsPoliciesAsync(AppDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) return;

        const string sql = """
            ALTER TABLE tenants ENABLE ROW LEVEL SECURITY;
            ALTER TABLE interest_cases ENABLE ROW LEVEL SECURITY;
            ALTER TABLE interest_invoices ENABLE ROW LEVEL SECURITY;
            ALTER TABLE interest_payments ENABLE ROW LEVEL SECURITY;
            ALTER TABLE interest_expenses ENABLE ROW LEVEL SECURITY;
            ALTER TABLE loan_plans ENABLE ROW LEVEL SECURITY;
            ALTER TABLE loan_extra_payments ENABLE ROW LEVEL SECURITY;
            ALTER TABLE loan_rate_phases ENABLE ROW LEVEL SECURITY;

            DO $$
            DECLARE
                tbl text;
            BEGIN
                IF NOT EXISTS (
                    SELECT 1 FROM pg_policies
                    WHERE schemaname = 'public' AND tablename = 'tenants' AND policyname = 'tenants_rls_isolation'
                ) THEN
                    CREATE POLICY tenants_rls_isolation ON tenants
                        USING (
                            current_setting('app.all_tenants', true) = 'true'
                            OR "Id"::text = ANY (string_to_array(coalesce(current_setting('app.allowed_tenants', true), ''), ','))
                        );
                END IF;

                FOREACH tbl IN ARRAY ARRAY[
                    'interest_cases', 'interest_invoices', 'interest_payments', 'interest_expenses',
                    'loan_plans', 'loan_extra_payments', 'loan_rate_phases'
                ]
                LOOP
                    IF NOT EXISTS (
                        SELECT 1 FROM pg_policies
                        WHERE schemaname = 'public' AND tablename = tbl AND policyname = tbl || '_rls_isolation'
                    ) THEN
                        EXECUTE format(
                            'CREATE POLICY %I ON %I USING (current_setting(''app.all_tenants'', true) = ''true'' OR "TenantId"::text = ANY (string_to_array(coalesce(current_setting(''app.allowed_tenants'', true), ''''), '','')))',
                            tbl || '_rls_isolation', tbl
                        );
                    END IF;
                END LOOP;
            END
            $$;
            """;

        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}
