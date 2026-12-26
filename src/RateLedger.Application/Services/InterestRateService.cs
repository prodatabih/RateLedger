using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;

namespace RateLedger.Application.Services;

public sealed record InterestRateEntryDto(
    Guid Id,
    Jurisdiction Jurisdiction,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal AnnualRatePct,
    string LegalBasis,
    bool IsSystem,
    DateTimeOffset CreatedAt);

public sealed record UpsertInterestRateRequest(
    Jurisdiction Jurisdiction,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal AnnualRatePct,
    string LegalBasis);

public sealed class InterestRateService(IAppDbContext db, IAuditService audit)
{
    public async Task<IReadOnlyList<InterestRateEntryDto>> ListAsync(Jurisdiction? jurisdiction = null, CancellationToken ct = default)
    {
        var q = db.InterestRateEntries.AsNoTracking().AsQueryable();
        if (jurisdiction.HasValue)
            q = q.Where(x => x.Jurisdiction == jurisdiction.Value);

        return await q
            .OrderBy(x => x.Jurisdiction)
            .ThenByDescending(x => x.EffectiveFrom)
            .Select(x => ToDto(x))
            .ToListAsync(ct);
    }

    public async Task<InterestRateEntryDto> CreateAsync(UpsertInterestRateRequest request, CancellationToken ct = default)
    {
        Validate(request);

        var entry = new InterestRateEntry
        {
            Jurisdiction = request.Jurisdiction,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            AnnualRatePct = Math.Round(request.AnnualRatePct, 4, MidpointRounding.AwayFromZero),
            LegalBasis = request.LegalBasis.Trim(),
            IsSystem = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.InterestRateEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("InterestRateEntry", entry.Id.ToString(), "Created",
            changes: new { entry.Jurisdiction, entry.EffectiveFrom, entry.EffectiveTo, entry.AnnualRatePct, entry.LegalBasis }, ct: ct);

        return ToDto(entry);
    }

    public async Task<InterestRateEntryDto> UpdateAsync(Guid id, UpsertInterestRateRequest request, CancellationToken ct = default)
    {
        Validate(request);

        var entry = await db.InterestRateEntries.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw DomainException.NotFound("RATE_NOT_FOUND", "Kamatna stopa nije pronađena.");

        entry.Jurisdiction = request.Jurisdiction;
        entry.EffectiveFrom = request.EffectiveFrom;
        entry.EffectiveTo = request.EffectiveTo;
        entry.AnnualRatePct = Math.Round(request.AnnualRatePct, 4, MidpointRounding.AwayFromZero);
        entry.LegalBasis = request.LegalBasis.Trim();

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("InterestRateEntry", entry.Id.ToString(), "Updated",
            changes: new { entry.Jurisdiction, entry.EffectiveFrom, entry.EffectiveTo, entry.AnnualRatePct, entry.LegalBasis }, ct: ct);

        return ToDto(entry);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entry = await db.InterestRateEntries.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw DomainException.NotFound("RATE_NOT_FOUND", "Kamatna stopa nije pronađena.");

        db.InterestRateEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("InterestRateEntry", id.ToString(), "Deleted",
            changes: new { entry.Jurisdiction, entry.EffectiveFrom, entry.AnnualRatePct }, ct: ct);
    }

    private static void Validate(UpsertInterestRateRequest request)
    {
        if (request.AnnualRatePct < 0m || request.AnnualRatePct > 200m)
            throw DomainException.Validation("INVALID_RATE", "Godišnja kamatna stopa mora biti između 0 % i 200 %.");
        if (request.EffectiveTo.HasValue && request.EffectiveTo.Value < request.EffectiveFrom)
            throw DomainException.Validation("INVALID_RATE_DATES", "Datum 'Važi do' ne može biti prije datuma 'Važi od'.");
        if (string.IsNullOrWhiteSpace(request.LegalBasis) || request.LegalBasis.Trim().Length < 3)
            throw DomainException.Validation("INVALID_LEGAL_BASIS", "Unesite pravni osnov / opis kamatne stope (najmanje 3 znaka).");
    }

    private static InterestRateEntryDto ToDto(InterestRateEntry x) => new(
        x.Id, x.Jurisdiction, x.EffectiveFrom, x.EffectiveTo, x.AnnualRatePct, x.LegalBasis, x.IsSystem, x.CreatedAt);
}
