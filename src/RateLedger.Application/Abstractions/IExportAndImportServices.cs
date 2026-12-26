using RateLedger.Application.Engine;

namespace RateLedger.Application.Abstractions;

public sealed record ParsedInterestImportRow(
    string RowType, // "RACUN" | "UPLATA" | "TROSAK"
    string ReferenceNumber,
    DateOnly Date,
    DateOnly? DueDate,
    decimal Amount,
    string? LinkedInvoiceNumber,
    string? Description);

public sealed record ParsedInterestImportResult(
    IReadOnlyList<ParsedInterestImportRow> Rows,
    IReadOnlyList<string> Warnings);

public interface IInterestItemsFileParser
{
    ParsedInterestImportResult Parse(string fileName, byte[] content);
}

public interface IInterestStatementExporter
{
    byte[] ExportToExcel(InterestStatementResult result);
    byte[] ExportToPdf(InterestStatementResult result);
    byte[] ExportImportTemplateExcel();
}

public interface ILoanPlanExporter
{
    byte[] ExportToExcel(LoanCalculationResult result);
    byte[] ExportToPdf(LoanCalculationResult result);
}
