namespace RateLedger.Domain.Entities;

public enum InterestRateType
{
    StatutoryFBiH = 1,
    StatutoryRS = 2,
    StatutoryBrcko = 3,
    ContractualFixed = 4
}

public enum InterestCalculationMethod
{
    /// <summary>Proporcionalni (prosti) metod — standard u BiH praksi.</summary>
    Proportional = 1,
    /// <summary>Konformni (složeni) metod.</summary>
    Conformal = 2
}

public enum DayCountConvention
{
    /// <summary>Stvarni broj dana / 365 (ili 366 u prestupnoj godini — Actual/Actual).</summary>
    ActualActual = 1,
    /// <summary>Stvarni broj dana / 365 fiksno.</summary>
    Actual365 = 2,
    /// <summary>Stvarni broj dana / 360 (bankarska konvencija).</summary>
    Actual360 = 3
}

public enum PaymentAllocationOrder
{
    /// <summary>Član 313. ZOO BiH: prvo troškovi, zatim kamate, pa glavnica (FIFO po dospijeću).</summary>
    LegalZoo313 = 1,
    /// <summary>Prvo glavnica (FIFO po najstarijem dospijeću), a kamata teče na neplaćenu glavnicu.</summary>
    PrincipalFirst = 2,
    /// <summary>Prvo zatvara direktno vezani račun (ako je označen), inače FIFO glavnica.</summary>
    LinkedInvoiceThenFifo = 3
}

/// <summary>
/// Zakonska (ili referentna) stopa zatezne kamate po entitetima u BiH.
/// </summary>
public sealed class InterestRateEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Jurisdiction Jurisdiction { get; set; } = Jurisdiction.FBiH;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal AnnualRatePct { get; set; }
    public string LegalBasis { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Predmet obračuna kamatnog lista (računi, plaćanja i troškovi za određenog partnera / dužnika).
/// </summary>
public sealed class InterestCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    public string CaseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public string? PartnerJib { get; set; }
    public string? PartnerAddress { get; set; }
    public string Currency { get; set; } = "BAM";

    /// <summary>Datum zaključno sa kojim se obračunava kamatni list.</summary>
    public DateOnly CalculationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public InterestRateType RateType { get; set; } = InterestRateType.StatutoryFBiH;
    public decimal? CustomAnnualRatePct { get; set; }
    public InterestCalculationMethod Method { get; set; } = InterestCalculationMethod.Proportional;
    public DayCountConvention DayCount { get; set; } = DayCountConvention.ActualActual;
    public PaymentAllocationOrder AllocationOrder { get; set; } = PaymentAllocationOrder.PrincipalFirst;

    /// <summary>Član 3. Zakona o visini stope zatezne kamate FBiH: obračunata kamata ne može preći iznos glavnice.</summary>
    public bool CapInterestAtPrincipal { get; set; } = true;
    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<InterestInvoice> Invoices { get; set; } = new List<InterestInvoice>();
    public ICollection<InterestPayment> Payments { get; set; } = new List<InterestPayment>();
    public ICollection<InterestExpense> Expenses { get; set; } = new List<InterestExpense>();
}

/// <summary>
/// Račun (faktura / osnovica zaduženja) unutar kamatnog lista.
/// </summary>
public sealed class InterestInvoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InterestCaseId { get; set; }
    public InterestCase InterestCase { get; set; } = null!;

    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Uplata / plaćanje unutar kamatnog lista.
/// </summary>
public sealed class InterestPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InterestCaseId { get; set; }
    public InterestCase InterestCase { get; set; } = null!;

    public string ReferenceNumber { get; set; } = string.Empty;
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public Guid? LinkedInvoiceId { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Trošak opomene ili postupka (relevantno za ZOO čl. 313 redoslijed namirenja).
/// </summary>
public sealed class InterestExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid InterestCaseId { get; set; }
    public InterestCase InterestCase { get; set; } = null!;

    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
