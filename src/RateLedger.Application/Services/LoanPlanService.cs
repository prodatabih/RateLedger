using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Application.Engine;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;

namespace RateLedger.Application.Services;

public sealed record LoanPlanSummaryDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string BankName,
    string Currency,
    DateOnly DisbursementDate,
    decimal PrincipalAmount,
    int TermMonths,
    decimal NominalAnnualRatePct,
    decimal? BankQuotedEksPct,
    decimal ComputedEksPct,
    decimal FirstRegularInstallment,
    decimal TotalInterest,
    decimal TotalFeesAndCosts,
    decimal TotalCreditCost,
    decimal TotalAmountRepaid,
    LoanRepaymentType RepaymentType,
    DateTimeOffset UpdatedAt);

public sealed record LoanExtraPaymentDto(
    Guid Id,
    int MonthNumber,
    decimal Amount,
    decimal FeePct,
    ExtraPaymentEffect Effect,
    string? Description);

public sealed record LoanRatePhaseDto(
    Guid Id,
    int FromMonth,
    decimal AnnualRatePct,
    string? Description);

public sealed record LoanPlanDetailDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string BankName,
    string Currency,
    DateOnly DisbursementDate,
    DateOnly? FirstPaymentDate,
    decimal PrincipalAmount,
    int TermMonths,
    decimal NominalAnnualRatePct,
    decimal? BankQuotedEksPct,
    LoanRepaymentType RepaymentType,
    decimal ProcessingFeePct,
    decimal ProcessingFeeFixed,
    LoanFeeHandling ProcessingFeeHandling,
    decimal MonthlyAccountFee,
    decimal UpfrontOtherCosts,
    decimal InsuranceUpfront,
    decimal InsuranceMonthly,
    decimal InsuranceAnnual,
    int GracePeriodMonths,
    GracePeriodMode GraceMode,
    int IntercalaryDays,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<LoanExtraPaymentDto> ExtraPayments,
    IReadOnlyList<LoanRatePhaseDto> RatePhases,
    LoanCalculationResult Calculation);

public sealed record SaveLoanPlanRequest(
    string Name,
    string BankName,
    string Currency,
    DateOnly DisbursementDate,
    DateOnly? FirstPaymentDate,
    decimal PrincipalAmount,
    int TermMonths,
    decimal NominalAnnualRatePct,
    decimal? BankQuotedEksPct,
    LoanRepaymentType RepaymentType,
    decimal ProcessingFeePct = 0m,
    decimal ProcessingFeeFixed = 0m,
    LoanFeeHandling ProcessingFeeHandling = LoanFeeHandling.DeductedUpfront,
    decimal MonthlyAccountFee = 0m,
    decimal UpfrontOtherCosts = 0m,
    decimal InsuranceUpfront = 0m,
    decimal InsuranceMonthly = 0m,
    decimal InsuranceAnnual = 0m,
    int GracePeriodMonths = 0,
    GracePeriodMode GraceMode = GracePeriodMode.InterestOnly,
    int IntercalaryDays = 0,
    string? Notes = null,
    IReadOnlyList<LoanExtraPaymentInput>? ExtraPayments = null,
    IReadOnlyList<LoanRatePhaseInput>? RatePhases = null);

public sealed record ReverseSolveRequest(
    string Mode, // "FROM_EKS" | "FROM_INSTALLMENT"
    decimal TargetValue,
    SaveLoanPlanRequest LoanParams);

public sealed record LoanComparisonItemDto(
    Guid PlanId,
    string Name,
    string BankName,
    string Currency,
    decimal PrincipalAmount,
    decimal NetDisbursedAmount,
    int TermMonths,
    int ActualMonths,
    LoanRepaymentType RepaymentType,
    decimal NominalAnnualRatePct,
    decimal? BankQuotedEksPct,
    decimal ComputedEksPct,
    decimal FirstRegularInstallment,
    decimal TotalInterest,
    decimal TotalFeesAndCosts,
    decimal TotalCreditCost,
    decimal TotalAmountRepaid,
    decimal CostDifferenceVsBest,
    bool IsBestOffer);

public sealed record LoanComparisonResultDto(
    Guid TenantId,
    IReadOnlyList<LoanComparisonItemDto> Offers,
    Guid? BestOfferPlanId,
    string Recommendation);

public sealed class LoanPlanService(
    IAppDbContext db,
    ITenantScopeService scopeService,
    IAuditService audit)
{
    public async Task<IReadOnlyList<LoanPlanSummaryDto>> ListAsync(Guid tenantId, string? search = null, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);

        var q = db.LoanPlans
            .AsNoTracking()
            .Include(p => p.ExtraPayments)
            .Include(p => p.RatePhases)
            .Where(p => p.TenantId == tenantId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(p => p.Name.ToLower().Contains(term) || p.BankName.ToLower().Contains(term));
        }

        var plans = await q.OrderByDescending(p => p.UpdatedAt).ToListAsync(ct);

        return plans.Select(p =>
        {
            var calc = LoanPlannerEngine.Calculate(ToCalculationInput(p), includeStressScenarios: false, includeExtraSavings: false);
            return new LoanPlanSummaryDto(
                p.Id, p.TenantId, p.Name, p.BankName, p.Currency, p.DisbursementDate,
                p.PrincipalAmount, p.TermMonths, p.NominalAnnualRatePct, p.BankQuotedEksPct,
                calc.ComputedEksPct, calc.FirstRegularInstallment, calc.TotalInterest,
                calc.TotalFeesAndCosts, calc.TotalCreditCost, calc.TotalAmountRepaid,
                p.RepaymentType, p.UpdatedAt);
        }).ToList();
    }

    public async Task<LoanPlanDetailDto> GetDetailAsync(Guid tenantId, Guid planId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);

        var plan = await db.LoanPlans
            .AsNoTracking()
            .Include(p => p.ExtraPayments)
            .Include(p => p.RatePhases)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == planId, ct)
            ?? throw DomainException.NotFound("LOAN_PLAN_NOT_FOUND", "Kreditni plan nije pronađen.");

        var calc = LoanPlannerEngine.Calculate(ToCalculationInput(plan));
        return ToDetailDto(plan, calc);
    }

    public async Task<LoanCalculationResult> SimulateAsync(Guid tenantId, SaveLoanPlanRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);
        return LoanPlannerEngine.Calculate(ToCalculationInput(request, null));
    }

    public async Task<ReverseSolveResult> ReverseSolveAsync(Guid tenantId, ReverseSolveRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);
        var baseInput = ToCalculationInput(request.LoanParams, null);

        return request.Mode?.Trim().ToUpperInvariant() switch
        {
            "FROM_EKS" => LoanPlannerEngine.SolveNominalRateFromEks(baseInput, request.TargetValue),
            "FROM_INSTALLMENT" => LoanPlannerEngine.SolveNominalRateFromInstallment(baseInput, request.TargetValue),
            _ => throw DomainException.Validation("INVALID_REVERSE_MODE", "Podržani modovi obrnutog izračuna su FROM_EKS i FROM_INSTALLMENT.")
        };
    }

    public async Task<LoanPlanDetailDto> CreateAsync(Guid tenantId, SaveLoanPlanRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidateNameAndBank(request);

        // Provjeri deterministički proračun prije snimanja
        LoanPlannerEngine.Calculate(ToCalculationInput(request, null), includeStressScenarios: false, includeExtraSavings: false);

        var now = DateTimeOffset.UtcNow;
        var entity = new LoanPlan
        {
            TenantId = tenantId,
            Name = request.Name.Trim(),
            BankName = request.BankName.Trim(),
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant(),
            DisbursementDate = request.DisbursementDate,
            FirstPaymentDate = request.FirstPaymentDate,
            PrincipalAmount = Math.Round(request.PrincipalAmount, 2, MidpointRounding.AwayFromZero),
            TermMonths = request.TermMonths,
            NominalAnnualRatePct = Math.Round(request.NominalAnnualRatePct, 4, MidpointRounding.AwayFromZero),
            BankQuotedEksPct = request.BankQuotedEksPct.HasValue ? Math.Round(request.BankQuotedEksPct.Value, 4, MidpointRounding.AwayFromZero) : null,
            RepaymentType = request.RepaymentType,
            ProcessingFeePct = request.ProcessingFeePct,
            ProcessingFeeFixed = request.ProcessingFeeFixed,
            ProcessingFeeHandling = request.ProcessingFeeHandling,
            MonthlyAccountFee = request.MonthlyAccountFee,
            UpfrontOtherCosts = request.UpfrontOtherCosts,
            InsuranceUpfront = request.InsuranceUpfront,
            InsuranceMonthly = request.InsuranceMonthly,
            InsuranceAnnual = request.InsuranceAnnual,
            GracePeriodMonths = request.GracePeriodMonths,
            GraceMode = request.GraceMode,
            IntercalaryDays = request.IntercalaryDays,
            Notes = request.Notes?.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        if (request.ExtraPayments is not null)
        {
            foreach (var ex in request.ExtraPayments.Where(e => e.Amount > 0m && e.MonthNumber >= 1 && e.MonthNumber <= request.TermMonths))
            {
                entity.ExtraPayments.Add(new LoanExtraPayment
                {
                    TenantId = tenantId,
                    MonthNumber = ex.MonthNumber,
                    Amount = Math.Round(ex.Amount, 2, MidpointRounding.AwayFromZero),
                    FeePct = ex.FeePct,
                    Effect = ex.Effect,
                    Description = ex.Description?.Trim()
                });
            }
        }

        if (request.RatePhases is not null)
        {
            foreach (var ph in request.RatePhases.Where(p => p.FromMonth >= 1 && p.FromMonth <= request.TermMonths))
            {
                entity.RatePhases.Add(new LoanRatePhase
                {
                    TenantId = tenantId,
                    FromMonth = ph.FromMonth,
                    AnnualRatePct = Math.Round(ph.AnnualRatePct, 4, MidpointRounding.AwayFromZero),
                    Description = ph.Description?.Trim()
                });
            }
        }

        db.LoanPlans.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("LoanPlan", entity.Id.ToString(), "Created", tenantId,
            changes: new { entity.Name, entity.BankName, entity.PrincipalAmount, entity.TermMonths, entity.NominalAnnualRatePct }, ct: ct);

        return await GetDetailAsync(tenantId, entity.Id, ct);
    }

    public async Task<LoanPlanDetailDto> UpdateAsync(Guid tenantId, Guid planId, SaveLoanPlanRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidateNameAndBank(request);
        LoanPlannerEngine.Calculate(ToCalculationInput(request, planId), includeStressScenarios: false, includeExtraSavings: false);

        var entity = await db.LoanPlans
            .Include(p => p.ExtraPayments)
            .Include(p => p.RatePhases)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == planId, ct)
            ?? throw DomainException.NotFound("LOAN_PLAN_NOT_FOUND", "Kreditni plan nije pronađen.");

        entity.Name = request.Name.Trim();
        entity.BankName = request.BankName.Trim();
        entity.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant();
        entity.DisbursementDate = request.DisbursementDate;
        entity.FirstPaymentDate = request.FirstPaymentDate;
        entity.PrincipalAmount = Math.Round(request.PrincipalAmount, 2, MidpointRounding.AwayFromZero);
        entity.TermMonths = request.TermMonths;
        entity.NominalAnnualRatePct = Math.Round(request.NominalAnnualRatePct, 4, MidpointRounding.AwayFromZero);
        entity.BankQuotedEksPct = request.BankQuotedEksPct.HasValue ? Math.Round(request.BankQuotedEksPct.Value, 4, MidpointRounding.AwayFromZero) : null;
        entity.RepaymentType = request.RepaymentType;
        entity.ProcessingFeePct = request.ProcessingFeePct;
        entity.ProcessingFeeFixed = request.ProcessingFeeFixed;
        entity.ProcessingFeeHandling = request.ProcessingFeeHandling;
        entity.MonthlyAccountFee = request.MonthlyAccountFee;
        entity.UpfrontOtherCosts = request.UpfrontOtherCosts;
        entity.InsuranceUpfront = request.InsuranceUpfront;
        entity.InsuranceMonthly = request.InsuranceMonthly;
        entity.InsuranceAnnual = request.InsuranceAnnual;
        entity.GracePeriodMonths = request.GracePeriodMonths;
        entity.GraceMode = request.GraceMode;
        entity.IntercalaryDays = request.IntercalaryDays;
        entity.Notes = request.Notes?.Trim();
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        db.LoanExtraPayments.RemoveRange(entity.ExtraPayments);
        db.LoanRatePhases.RemoveRange(entity.RatePhases);

        if (request.ExtraPayments is not null)
        {
            foreach (var ex in request.ExtraPayments.Where(e => e.Amount > 0m && e.MonthNumber >= 1 && e.MonthNumber <= request.TermMonths))
            {
                db.LoanExtraPayments.Add(new LoanExtraPayment
                {
                    TenantId = tenantId,
                    LoanPlanId = entity.Id,
                    MonthNumber = ex.MonthNumber,
                    Amount = Math.Round(ex.Amount, 2, MidpointRounding.AwayFromZero),
                    FeePct = ex.FeePct,
                    Effect = ex.Effect,
                    Description = ex.Description?.Trim()
                });
            }
        }

        if (request.RatePhases is not null)
        {
            foreach (var ph in request.RatePhases.Where(p => p.FromMonth >= 1 && p.FromMonth <= request.TermMonths))
            {
                db.LoanRatePhases.Add(new LoanRatePhase
                {
                    TenantId = tenantId,
                    LoanPlanId = entity.Id,
                    FromMonth = ph.FromMonth,
                    AnnualRatePct = Math.Round(ph.AnnualRatePct, 4, MidpointRounding.AwayFromZero),
                    Description = ph.Description?.Trim()
                });
            }
        }

        await db.SaveChangesAsync(ct);

        await audit.LogAsync("LoanPlan", entity.Id.ToString(), "Updated", tenantId,
            changes: new { entity.Name, entity.BankName, entity.PrincipalAmount, entity.TermMonths, entity.NominalAnnualRatePct }, ct: ct);

        return await GetDetailAsync(tenantId, entity.Id, ct);
    }

    public async Task DeleteAsync(Guid tenantId, Guid planId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var entity = await db.LoanPlans.FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == planId, ct)
            ?? throw DomainException.NotFound("LOAN_PLAN_NOT_FOUND", "Kreditni plan nije pronađen.");

        db.LoanPlans.Remove(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("LoanPlan", planId.ToString(), "Deleted", tenantId,
            changes: new { entity.Name, entity.BankName }, ct: ct);
    }

    public async Task<LoanComparisonResultDto> CompareAsync(Guid tenantId, IReadOnlyList<Guid> planIds, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);

        var q = db.LoanPlans
            .AsNoTracking()
            .Include(p => p.ExtraPayments)
            .Include(p => p.RatePhases)
            .Where(p => p.TenantId == tenantId);

        if (planIds.Count > 0)
            q = q.Where(p => planIds.Contains(p.Id));

        var plans = await q.OrderByDescending(p => p.UpdatedAt).ToListAsync(ct);
        if (plans.Count == 0)
            return new LoanComparisonResultDto(tenantId, [], null, "Nema sačuvanih kreditnih ponuda za poređenje.");

        var calculated = plans
            .Select(p => (Plan: p, Calc: LoanPlannerEngine.Calculate(ToCalculationInput(p), includeStressScenarios: false, includeExtraSavings: false)))
            .OrderBy(x => x.Calc.TotalCreditCost)
            .ThenBy(x => x.Calc.ComputedEksPct)
            .ToList();

        var best = calculated[0];
        var items = calculated.Select(x => new LoanComparisonItemDto(
            PlanId: x.Plan.Id,
            Name: x.Plan.Name,
            BankName: x.Plan.BankName,
            Currency: x.Plan.Currency,
            PrincipalAmount: x.Calc.PrincipalAmount,
            NetDisbursedAmount: x.Calc.NetDisbursedAmount,
            TermMonths: x.Calc.TermMonths,
            ActualMonths: x.Calc.ActualMonths,
            RepaymentType: x.Plan.RepaymentType,
            NominalAnnualRatePct: x.Calc.NominalAnnualRatePct,
            BankQuotedEksPct: x.Calc.BankQuotedEksPct,
            ComputedEksPct: x.Calc.ComputedEksPct,
            FirstRegularInstallment: x.Calc.FirstRegularInstallment,
            TotalInterest: x.Calc.TotalInterest,
            TotalFeesAndCosts: x.Calc.TotalFeesAndCosts,
            TotalCreditCost: x.Calc.TotalCreditCost,
            TotalAmountRepaid: x.Calc.TotalAmountRepaid,
            CostDifferenceVsBest: Math.Round(x.Calc.TotalCreditCost - best.Calc.TotalCreditCost, 2, MidpointRounding.AwayFromZero),
            IsBestOffer: x.Plan.Id == best.Plan.Id)).ToList();

        var second = calculated.Count > 1 ? calculated[1] : (Plan: (LoanPlan?)null, Calc: (LoanCalculationResult?)null);
        var rec = second.Calc is not null
            ? $"Najpovoljnija ponuda je „{best.Plan.Name}“ ({best.Plan.BankName}) sa stvarnim EKS-om {best.Calc.ComputedEksPct:0.00} % i ukupnim troškom kredita od {best.Calc.TotalCreditCost:N2} {best.Plan.Currency} — ušteda u odnosu na drugu najbolju ponudu iznosi {Math.Round(second.Calc.TotalCreditCost - best.Calc.TotalCreditCost, 2):N2} {best.Plan.Currency}."
            : $"Trenutno je odabrana jedna ponuda: „{best.Plan.Name}“ ({best.Plan.BankName}), EKS {best.Calc.ComputedEksPct:0.00} %.";

        return new LoanComparisonResultDto(tenantId, items, best.Plan.Id, rec);
    }

    private static void ValidateNameAndBank(SaveLoanPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            throw DomainException.Validation("INVALID_LOAN_NAME", "Unesite naziv kreditne ponude (najmanje 2 znaka).");
        if (string.IsNullOrWhiteSpace(request.BankName) || request.BankName.Trim().Length < 2)
            throw DomainException.Validation("INVALID_BANK_NAME", "Unesite naziv banke.");
    }

    private static LoanCalculationInput ToCalculationInput(LoanPlan p) => new(
        PlanId: p.Id,
        Name: p.Name,
        BankName: p.BankName,
        Currency: p.Currency,
        DisbursementDate: p.DisbursementDate,
        FirstPaymentDate: p.FirstPaymentDate,
        PrincipalAmount: p.PrincipalAmount,
        TermMonths: p.TermMonths,
        NominalAnnualRatePct: p.NominalAnnualRatePct,
        BankQuotedEksPct: p.BankQuotedEksPct,
        RepaymentType: p.RepaymentType,
        ProcessingFeePct: p.ProcessingFeePct,
        ProcessingFeeFixed: p.ProcessingFeeFixed,
        ProcessingFeeHandling: p.ProcessingFeeHandling,
        MonthlyAccountFee: p.MonthlyAccountFee,
        UpfrontOtherCosts: p.UpfrontOtherCosts,
        InsuranceUpfront: p.InsuranceUpfront,
        InsuranceMonthly: p.InsuranceMonthly,
        InsuranceAnnual: p.InsuranceAnnual,
        GracePeriodMonths: p.GracePeriodMonths,
        GraceMode: p.GraceMode,
        IntercalaryDays: p.IntercalaryDays,
        ExtraPayments: p.ExtraPayments.Select(e => new LoanExtraPaymentInput(e.MonthNumber, e.Amount, e.FeePct, e.Effect, e.Description)).ToList(),
        RatePhases: p.RatePhases.Select(r => new LoanRatePhaseInput(r.FromMonth, r.AnnualRatePct, r.Description)).ToList());

    private static LoanCalculationInput ToCalculationInput(SaveLoanPlanRequest r, Guid? id) => new(
        PlanId: id,
        Name: string.IsNullOrWhiteSpace(r.Name) ? "Simulacija kredita" : r.Name.Trim(),
        BankName: string.IsNullOrWhiteSpace(r.BankName) ? "Ponuda banke" : r.BankName.Trim(),
        Currency: string.IsNullOrWhiteSpace(r.Currency) ? "BAM" : r.Currency.Trim().ToUpperInvariant(),
        DisbursementDate: r.DisbursementDate,
        FirstPaymentDate: r.FirstPaymentDate,
        PrincipalAmount: r.PrincipalAmount,
        TermMonths: r.TermMonths,
        NominalAnnualRatePct: r.NominalAnnualRatePct,
        BankQuotedEksPct: r.BankQuotedEksPct,
        RepaymentType: r.RepaymentType,
        ProcessingFeePct: r.ProcessingFeePct,
        ProcessingFeeFixed: r.ProcessingFeeFixed,
        ProcessingFeeHandling: r.ProcessingFeeHandling,
        MonthlyAccountFee: r.MonthlyAccountFee,
        UpfrontOtherCosts: r.UpfrontOtherCosts,
        InsuranceUpfront: r.InsuranceUpfront,
        InsuranceMonthly: r.InsuranceMonthly,
        InsuranceAnnual: r.InsuranceAnnual,
        GracePeriodMonths: r.GracePeriodMonths,
        GraceMode: r.GraceMode,
        IntercalaryDays: r.IntercalaryDays,
        ExtraPayments: r.ExtraPayments,
        RatePhases: r.RatePhases);

    private static LoanPlanDetailDto ToDetailDto(LoanPlan p, LoanCalculationResult calc) => new(
        p.Id, p.TenantId, p.Name, p.BankName, p.Currency, p.DisbursementDate, p.FirstPaymentDate,
        p.PrincipalAmount, p.TermMonths, p.NominalAnnualRatePct, p.BankQuotedEksPct,
        p.RepaymentType, p.ProcessingFeePct, p.ProcessingFeeFixed, p.ProcessingFeeHandling,
        p.MonthlyAccountFee, p.UpfrontOtherCosts, p.InsuranceUpfront, p.InsuranceMonthly,
        p.InsuranceAnnual, p.GracePeriodMonths, p.GraceMode, p.IntercalaryDays, p.Notes,
        p.CreatedAt, p.UpdatedAt,
        p.ExtraPayments.OrderBy(e => e.MonthNumber).Select(e => new LoanExtraPaymentDto(e.Id, e.MonthNumber, e.Amount, e.FeePct, e.Effect, e.Description)).ToList(),
        p.RatePhases.OrderBy(r => r.FromMonth).Select(r => new LoanRatePhaseDto(r.Id, r.FromMonth, r.AnnualRatePct, r.Description)).ToList(),
        calc);
}
