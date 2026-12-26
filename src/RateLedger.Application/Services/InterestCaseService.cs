using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Application.Engine;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;

namespace RateLedger.Application.Services;

public sealed record InterestInvoiceDto(
    Guid Id,
    string InvoiceNumber,
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal Amount,
    string? Description);

public sealed record InterestPaymentDto(
    Guid Id,
    string ReferenceNumber,
    DateOnly PaymentDate,
    decimal Amount,
    Guid? LinkedInvoiceId,
    string? Description);

public sealed record InterestExpenseDto(
    Guid Id,
    DateOnly ExpenseDate,
    decimal Amount,
    string Description);

public sealed record InterestCaseSummaryDto(
    Guid Id,
    Guid TenantId,
    string CaseNumber,
    string Title,
    string PartnerName,
    string? PartnerJib,
    string Currency,
    DateOnly CalculationDate,
    InterestRateType RateType,
    decimal? CustomAnnualRatePct,
    InterestCalculationMethod Method,
    DayCountConvention DayCount,
    PaymentAllocationOrder AllocationOrder,
    bool CapInterestAtPrincipal,
    int InvoiceCount,
    int PaymentCount,
    decimal TotalInvoiced,
    decimal TotalPaid,
    DateTimeOffset UpdatedAt);

public sealed record InterestCaseDetailDto(
    Guid Id,
    Guid TenantId,
    string CaseNumber,
    string Title,
    string PartnerName,
    string? PartnerJib,
    string? PartnerAddress,
    string Currency,
    DateOnly CalculationDate,
    InterestRateType RateType,
    decimal? CustomAnnualRatePct,
    InterestCalculationMethod Method,
    DayCountConvention DayCount,
    PaymentAllocationOrder AllocationOrder,
    bool CapInterestAtPrincipal,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<InterestInvoiceDto> Invoices,
    IReadOnlyList<InterestPaymentDto> Payments,
    IReadOnlyList<InterestExpenseDto> Expenses,
    InterestStatementResult Statement);

public sealed record CreateOrUpdateInterestCaseRequest(
    string CaseNumber,
    string Title,
    string PartnerName,
    string? PartnerJib,
    string? PartnerAddress,
    string Currency,
    DateOnly CalculationDate,
    InterestRateType RateType,
    decimal? CustomAnnualRatePct,
    InterestCalculationMethod Method,
    DayCountConvention DayCount,
    PaymentAllocationOrder AllocationOrder,
    bool CapInterestAtPrincipal,
    string? Notes);

public sealed record UpsertInvoiceRequest(
    string InvoiceNumber,
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal Amount,
    string? Description);

public sealed record UpsertPaymentRequest(
    string ReferenceNumber,
    DateOnly PaymentDate,
    decimal Amount,
    Guid? LinkedInvoiceId,
    string? Description);

public sealed record UpsertExpenseRequest(
    DateOnly ExpenseDate,
    decimal Amount,
    string Description);

public sealed record ImportInterestItemsRequest(
    string FileName,
    string FileContentBase64,
    bool ReplaceExisting = false);

public sealed record ImportInterestItemsResultDto(
    int InvoicesImported,
    int PaymentsImported,
    int ExpensesImported,
    IReadOnlyList<string> Warnings);

public sealed class InterestCaseService(
    IAppDbContext db,
    ITenantScopeService scopeService,
    IInterestItemsFileParser fileParser,
    IAuditService audit)
{
    public async Task<IReadOnlyList<InterestCaseSummaryDto>> ListAsync(Guid tenantId, string? search = null, CancellationToken ct = default)
    {
        await scopeService.RequireTenantReadAccessAsync(tenantId, ct);

        var q = db.InterestCases
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(c =>
                c.CaseNumber.ToLower().Contains(term) ||
                c.Title.ToLower().Contains(term) ||
                c.PartnerName.ToLower().Contains(term));
        }

        return await q
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new InterestCaseSummaryDto(
                c.Id,
                c.TenantId,
                c.CaseNumber,
                c.Title,
                c.PartnerName,
                c.PartnerJib,
                c.Currency,
                c.CalculationDate,
                c.RateType,
                c.CustomAnnualRatePct,
                c.Method,
                c.DayCount,
                c.AllocationOrder,
                c.CapInterestAtPrincipal,
                c.Invoices.Count,
                c.Payments.Count,
                c.Invoices.Sum(i => i.Amount),
                c.Payments.Sum(p => p.Amount),
                c.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<InterestCaseDetailDto> GetDetailAsync(Guid tenantId, Guid caseId, DateOnly? overrideCalculationDate = null, CancellationToken ct = default)
    {
        var tenant = await scopeService.RequireTenantReadAccessAsync(tenantId, ct);

        var entity = await db.InterestCases
            .AsNoTracking()
            .Include(c => c.Invoices)
            .Include(c => c.Payments)
            .Include(c => c.Expenses)
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        var statement = await ComputeStatementForCaseAsync(tenant, entity, overrideCalculationDate, ct);

        return new InterestCaseDetailDto(
            entity.Id,
            entity.TenantId,
            entity.CaseNumber,
            entity.Title,
            entity.PartnerName,
            entity.PartnerJib,
            entity.PartnerAddress,
            entity.Currency,
            overrideCalculationDate ?? entity.CalculationDate,
            entity.RateType,
            entity.CustomAnnualRatePct,
            entity.Method,
            entity.DayCount,
            entity.AllocationOrder,
            entity.CapInterestAtPrincipal,
            entity.Notes,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.Invoices
                .OrderBy(i => i.DueDate).ThenBy(i => i.InvoiceNumber)
                .Select(i => new InterestInvoiceDto(i.Id, i.InvoiceNumber, i.IssueDate, i.DueDate, i.Amount, i.Description))
                .ToList(),
            entity.Payments
                .OrderBy(p => p.PaymentDate).ThenBy(p => p.ReferenceNumber)
                .Select(p => new InterestPaymentDto(p.Id, p.ReferenceNumber, p.PaymentDate, p.Amount, p.LinkedInvoiceId, p.Description))
                .ToList(),
            entity.Expenses
                .OrderBy(e => e.ExpenseDate)
                .Select(e => new InterestExpenseDto(e.Id, e.ExpenseDate, e.Amount, e.Description))
                .ToList(),
            statement);
    }

    public async Task<InterestCaseDetailDto> CreateAsync(Guid tenantId, CreateOrUpdateInterestCaseRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidateCase(request);

        var caseNumber = request.CaseNumber.Trim().ToUpperInvariant();
        if (await db.InterestCases.AsNoTracking().AnyAsync(c => c.TenantId == tenantId && c.CaseNumber == caseNumber, ct))
            throw DomainException.Conflict("CASE_NUMBER_EXISTS", "Oznaka kamatnog lista već postoji za ovu firmu — izaberite drugu.");

        var now = DateTimeOffset.UtcNow;
        var entity = new InterestCase
        {
            TenantId = tenantId,
            CaseNumber = caseNumber,
            Title = request.Title.Trim(),
            PartnerName = request.PartnerName.Trim(),
            PartnerJib = request.PartnerJib?.Trim(),
            PartnerAddress = request.PartnerAddress?.Trim(),
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant(),
            CalculationDate = request.CalculationDate,
            RateType = request.RateType,
            CustomAnnualRatePct = request.RateType == InterestRateType.ContractualFixed ? request.CustomAnnualRatePct : null,
            Method = request.Method,
            DayCount = request.DayCount,
            AllocationOrder = request.AllocationOrder,
            CapInterestAtPrincipal = request.CapInterestAtPrincipal,
            Notes = request.Notes?.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.InterestCases.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestCase", entity.Id.ToString(), "Created", tenantId,
            changes: new { entity.CaseNumber, entity.PartnerName, entity.RateType, entity.CalculationDate }, ct: ct);

        return await GetDetailAsync(tenantId, entity.Id, ct: ct);
    }

    public async Task<InterestCaseDetailDto> UpdateAsync(Guid tenantId, Guid caseId, CreateOrUpdateInterestCaseRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidateCase(request);

        var entity = await db.InterestCases.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        var caseNumber = request.CaseNumber.Trim().ToUpperInvariant();
        if (caseNumber != entity.CaseNumber &&
            await db.InterestCases.AsNoTracking().AnyAsync(c => c.TenantId == tenantId && c.CaseNumber == caseNumber && c.Id != caseId, ct))
            throw DomainException.Conflict("CASE_NUMBER_EXISTS", "Oznaka kamatnog lista već postoji za ovu firmu — izaberite drugu.");

        entity.CaseNumber = caseNumber;
        entity.Title = request.Title.Trim();
        entity.PartnerName = request.PartnerName.Trim();
        entity.PartnerJib = request.PartnerJib?.Trim();
        entity.PartnerAddress = request.PartnerAddress?.Trim();
        entity.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant();
        entity.CalculationDate = request.CalculationDate;
        entity.RateType = request.RateType;
        entity.CustomAnnualRatePct = request.RateType == InterestRateType.ContractualFixed ? request.CustomAnnualRatePct : null;
        entity.Method = request.Method;
        entity.DayCount = request.DayCount;
        entity.AllocationOrder = request.AllocationOrder;
        entity.CapInterestAtPrincipal = request.CapInterestAtPrincipal;
        entity.Notes = request.Notes?.Trim();
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("InterestCase", entity.Id.ToString(), "Updated", tenantId,
            changes: new { entity.CaseNumber, entity.PartnerName, entity.RateType, entity.CalculationDate, entity.AllocationOrder }, ct: ct);

        return await GetDetailAsync(tenantId, entity.Id, ct: ct);
    }

    public async Task DeleteAsync(Guid tenantId, Guid caseId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var entity = await db.InterestCases.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        db.InterestCases.Remove(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("InterestCase", caseId.ToString(), "Deleted", tenantId,
            changes: new { entity.CaseNumber, entity.PartnerName }, ct: ct);
    }

    public async Task<InterestInvoiceDto> AddInvoiceAsync(Guid tenantId, Guid caseId, UpsertInvoiceRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidateInvoice(request);

        var entity = await db.InterestCases.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        var inv = new InterestInvoice
        {
            TenantId = tenantId,
            InterestCaseId = caseId,
            InvoiceNumber = request.InvoiceNumber.Trim(),
            IssueDate = request.IssueDate,
            DueDate = request.DueDate,
            Amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Description = request.Description?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.InterestInvoices.Add(inv);
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestInvoice", inv.Id.ToString(), "Created", tenantId,
            changes: new { caseId, inv.InvoiceNumber, inv.DueDate, inv.Amount }, ct: ct);

        return new InterestInvoiceDto(inv.Id, inv.InvoiceNumber, inv.IssueDate, inv.DueDate, inv.Amount, inv.Description);
    }

    public async Task DeleteInvoiceAsync(Guid tenantId, Guid caseId, Guid invoiceId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var inv = await db.InterestInvoices.FirstOrDefaultAsync(i => i.TenantId == tenantId && i.InterestCaseId == caseId && i.Id == invoiceId, ct)
            ?? throw DomainException.NotFound("INVOICE_NOT_FOUND", "Račun nije pronađen.");

        // Očisti veze sa uplata na ovaj račun
        var linkedPayments = await db.InterestPayments
            .Where(p => p.TenantId == tenantId && p.InterestCaseId == caseId && p.LinkedInvoiceId == invoiceId)
            .ToListAsync(ct);
        foreach (var p in linkedPayments) p.LinkedInvoiceId = null;

        db.InterestInvoices.Remove(inv);
        await TouchCaseAsync(caseId, ct);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestInvoice", invoiceId.ToString(), "Deleted", tenantId,
            changes: new { caseId, inv.InvoiceNumber, inv.Amount }, ct: ct);
    }

    public async Task<InterestPaymentDto> AddPaymentAsync(Guid tenantId, Guid caseId, UpsertPaymentRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        ValidatePayment(request);

        var entity = await db.InterestCases.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        if (request.LinkedInvoiceId.HasValue)
        {
            var invExists = await db.InterestInvoices.AnyAsync(
                i => i.TenantId == tenantId && i.InterestCaseId == caseId && i.Id == request.LinkedInvoiceId.Value, ct);
            if (!invExists)
                throw DomainException.Validation("LINKED_INVOICE_NOT_FOUND", "Odabrani vezani račun ne postoji u ovom kamatnom listu.");
        }

        var pay = new InterestPayment
        {
            TenantId = tenantId,
            InterestCaseId = caseId,
            ReferenceNumber = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? "UPLATA" : request.ReferenceNumber.Trim(),
            PaymentDate = request.PaymentDate,
            Amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            LinkedInvoiceId = request.LinkedInvoiceId,
            Description = request.Description?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.InterestPayments.Add(pay);
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestPayment", pay.Id.ToString(), "Created", tenantId,
            changes: new { caseId, pay.ReferenceNumber, pay.PaymentDate, pay.Amount }, ct: ct);

        return new InterestPaymentDto(pay.Id, pay.ReferenceNumber, pay.PaymentDate, pay.Amount, pay.LinkedInvoiceId, pay.Description);
    }

    public async Task DeletePaymentAsync(Guid tenantId, Guid caseId, Guid paymentId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var pay = await db.InterestPayments.FirstOrDefaultAsync(p => p.TenantId == tenantId && p.InterestCaseId == caseId && p.Id == paymentId, ct)
            ?? throw DomainException.NotFound("PAYMENT_NOT_FOUND", "Uplata nije pronađena.");

        db.InterestPayments.Remove(pay);
        await TouchCaseAsync(caseId, ct);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestPayment", paymentId.ToString(), "Deleted", tenantId,
            changes: new { caseId, pay.ReferenceNumber, pay.Amount }, ct: ct);
    }

    public async Task<InterestExpenseDto> AddExpenseAsync(Guid tenantId, Guid caseId, UpsertExpenseRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);
        if (request.Amount <= 0m)
            throw DomainException.Validation("INVALID_AMOUNT", "Iznos troška mora biti veći od 0.");
        if (string.IsNullOrWhiteSpace(request.Description))
            throw DomainException.Validation("INVALID_DESCRIPTION", "Unesite opis troška.");

        var entity = await db.InterestCases.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        var exp = new InterestExpense
        {
            TenantId = tenantId,
            InterestCaseId = caseId,
            ExpenseDate = request.ExpenseDate,
            Amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Description = request.Description.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.InterestExpenses.Add(exp);
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestExpense", exp.Id.ToString(), "Created", tenantId,
            changes: new { caseId, exp.ExpenseDate, exp.Amount, exp.Description }, ct: ct);

        return new InterestExpenseDto(exp.Id, exp.ExpenseDate, exp.Amount, exp.Description);
    }

    public async Task DeleteExpenseAsync(Guid tenantId, Guid caseId, Guid expenseId, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var exp = await db.InterestExpenses.FirstOrDefaultAsync(e => e.TenantId == tenantId && e.InterestCaseId == caseId && e.Id == expenseId, ct)
            ?? throw DomainException.NotFound("EXPENSE_NOT_FOUND", "Trošak nije pronađen.");

        db.InterestExpenses.Remove(exp);
        await TouchCaseAsync(caseId, ct);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestExpense", expenseId.ToString(), "Deleted", tenantId,
            changes: new { caseId, exp.Amount }, ct: ct);
    }

    public async Task<ImportInterestItemsResultDto> ImportItemsAsync(Guid tenantId, Guid caseId, ImportInterestItemsRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(tenantId, ct);

        var entity = await db.InterestCases
            .Include(c => c.Invoices)
            .Include(c => c.Payments)
            .Include(c => c.Expenses)
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(request.FileContentBase64);
        }
        catch
        {
            throw DomainException.Validation("INVALID_BASE64", "Sadržaj fajla nije ispravno kodiran.");
        }

        var parsed = fileParser.Parse(request.FileName, bytes);

        if (request.ReplaceExisting)
        {
            db.InterestInvoices.RemoveRange(entity.Invoices);
            db.InterestPayments.RemoveRange(entity.Payments);
            db.InterestExpenses.RemoveRange(entity.Expenses);
            await db.SaveChangesAsync(ct);
        }

        var invoiceByNumber = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        if (!request.ReplaceExisting)
        {
            foreach (var existing in entity.Invoices)
                invoiceByNumber[existing.InvoiceNumber] = existing.Id;
        }

        int invCount = 0, payCount = 0, expCount = 0;

        // Prvo dodaj račune kako bi se uplate mogle povezati po broju računa
        foreach (var row in parsed.Rows.Where(r => r.RowType == "RACUN"))
        {
            var inv = new InterestInvoice
            {
                TenantId = tenantId,
                InterestCaseId = caseId,
                InvoiceNumber = row.ReferenceNumber,
                IssueDate = row.Date,
                DueDate = row.DueDate ?? row.Date,
                Amount = Math.Round(row.Amount, 2, MidpointRounding.AwayFromZero),
                Description = row.Description,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.InterestInvoices.Add(inv);
            invoiceByNumber[inv.InvoiceNumber] = inv.Id;
            invCount++;
        }

        foreach (var row in parsed.Rows.Where(r => r.RowType == "UPLATA"))
        {
            Guid? linkedId = null;
            if (!string.IsNullOrWhiteSpace(row.LinkedInvoiceNumber) &&
                invoiceByNumber.TryGetValue(row.LinkedInvoiceNumber.Trim(), out var foundId))
            {
                linkedId = foundId;
            }

            db.InterestPayments.Add(new InterestPayment
            {
                TenantId = tenantId,
                InterestCaseId = caseId,
                ReferenceNumber = row.ReferenceNumber,
                PaymentDate = row.Date,
                Amount = Math.Round(row.Amount, 2, MidpointRounding.AwayFromZero),
                LinkedInvoiceId = linkedId,
                Description = row.Description,
                CreatedAt = DateTimeOffset.UtcNow
            });
            payCount++;
        }

        foreach (var row in parsed.Rows.Where(r => r.RowType == "TROSAK"))
        {
            db.InterestExpenses.Add(new InterestExpense
            {
                TenantId = tenantId,
                InterestCaseId = caseId,
                ExpenseDate = row.Date,
                Amount = Math.Round(row.Amount, 2, MidpointRounding.AwayFromZero),
                Description = string.IsNullOrWhiteSpace(row.Description) ? row.ReferenceNumber : row.Description,
                CreatedAt = DateTimeOffset.UtcNow
            });
            expCount++;
        }

        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestCase", caseId.ToString(), "ImportedItems", tenantId,
            changes: new { request.FileName, request.ReplaceExisting, invCount, payCount, expCount }, ct: ct);

        return new ImportInterestItemsResultDto(invCount, payCount, expCount, parsed.Warnings);
    }

    public async Task<InterestStatementResult> ComputeStatementAsync(Guid tenantId, Guid caseId, DateOnly? overrideCalculationDate = null, CancellationToken ct = default)
    {
        var tenant = await scopeService.RequireTenantReadAccessAsync(tenantId, ct);
        var entity = await db.InterestCases
            .AsNoTracking()
            .Include(c => c.Invoices)
            .Include(c => c.Payments)
            .Include(c => c.Expenses)
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == caseId, ct)
            ?? throw DomainException.NotFound("INTEREST_CASE_NOT_FOUND", "Kamatni list nije pronađen.");

        return await ComputeStatementForCaseAsync(tenant, entity, overrideCalculationDate, ct);
    }

    private async Task<InterestStatementResult> ComputeStatementForCaseAsync(
        Tenant tenant,
        InterestCase entity,
        DateOnly? overrideCalculationDate,
        CancellationToken ct)
    {
        IReadOnlyList<InterestRatePeriodInput> rateSchedule = [];
        if (entity.RateType != InterestRateType.ContractualFixed)
        {
            var jur = entity.RateType switch
            {
                InterestRateType.StatutoryFBiH => Jurisdiction.FBiH,
                InterestRateType.StatutoryRS => Jurisdiction.RS,
                InterestRateType.StatutoryBrcko => Jurisdiction.BrckoDistrikt,
                _ => Jurisdiction.FBiH
            };

            rateSchedule = await db.InterestRateEntries
                .AsNoTracking()
                .Where(r => r.Jurisdiction == jur)
                .OrderBy(r => r.EffectiveFrom)
                .Select(r => new InterestRatePeriodInput(r.EffectiveFrom, r.EffectiveTo, r.AnnualRatePct, r.LegalBasis))
                .ToListAsync(ct);
        }

        var creditorAddress = string.Join(", ", new[] { tenant.Address, tenant.City }.Where(s => !string.IsNullOrWhiteSpace(s)));

        var input = new InterestStatementInput(
            CaseId: entity.Id,
            CaseNumber: entity.CaseNumber,
            Title: entity.Title,
            CreditorName: tenant.Name,
            CreditorJib: tenant.TaxIdJib,
            CreditorAddress: string.IsNullOrWhiteSpace(creditorAddress) ? null : creditorAddress,
            PartnerName: entity.PartnerName,
            PartnerJib: entity.PartnerJib,
            PartnerAddress: entity.PartnerAddress,
            Currency: entity.Currency,
            CalculationDate: overrideCalculationDate ?? entity.CalculationDate,
            RateType: entity.RateType,
            CustomAnnualRatePct: entity.CustomAnnualRatePct,
            Method: entity.Method,
            DayCount: entity.DayCount,
            AllocationOrder: entity.AllocationOrder,
            CapInterestAtPrincipal: entity.CapInterestAtPrincipal,
            RateSchedule: rateSchedule,
            Invoices: entity.Invoices.Select(i => new InterestInvoiceInput(i.Id, i.InvoiceNumber, i.IssueDate, i.DueDate, i.Amount, i.Description)).ToList(),
            Payments: entity.Payments.Select(p => new InterestPaymentInput(p.Id, p.ReferenceNumber, p.PaymentDate, p.Amount, p.LinkedInvoiceId, p.Description)).ToList(),
            Expenses: entity.Expenses.Select(e => new InterestExpenseInput(e.Id, e.ExpenseDate, e.Amount, e.Description)).ToList());

        return InterestStatementEngine.Calculate(input);
    }

    private async Task TouchCaseAsync(Guid caseId, CancellationToken ct)
    {
        var c = await db.InterestCases.FirstOrDefaultAsync(x => x.Id == caseId, ct);
        if (c is not null) c.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static void ValidateCase(CreateOrUpdateInterestCaseRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CaseNumber) || request.CaseNumber.Trim().Length > 64)
            throw DomainException.Validation("INVALID_CASE_NUMBER", "Unesite oznaku predmeta (1–64 znaka).");
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 2)
            throw DomainException.Validation("INVALID_TITLE", "Unesite naziv kamatnog lista (najmanje 2 znaka).");
        if (string.IsNullOrWhiteSpace(request.PartnerName) || request.PartnerName.Trim().Length < 2)
            throw DomainException.Validation("INVALID_PARTNER", "Unesite naziv dužnika / partnera.");
        if (request.RateType == InterestRateType.ContractualFixed &&
            (request.CustomAnnualRatePct is null || request.CustomAnnualRatePct < 0m || request.CustomAnnualRatePct > 200m))
            throw DomainException.Validation("INVALID_CUSTOM_RATE", "Unesite ugovornu godišnju stopu između 0 % i 200 %.");
    }

    private static void ValidateInvoice(UpsertInvoiceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw DomainException.Validation("INVALID_INVOICE_NUMBER", "Unesite broj računa.");
        if (request.Amount <= 0m)
            throw DomainException.Validation("INVALID_AMOUNT", "Iznos računa mora biti veći od 0.");
        if (request.DueDate < request.IssueDate)
            throw DomainException.Validation("INVALID_DUE_DATE", "Datum dospijeća ne može biti prije datuma izdavanja računa.");
    }

    private static void ValidatePayment(UpsertPaymentRequest request)
    {
        if (request.Amount <= 0m)
            throw DomainException.Validation("INVALID_AMOUNT", "Iznos uplate mora biti veći od 0.");
    }
}
