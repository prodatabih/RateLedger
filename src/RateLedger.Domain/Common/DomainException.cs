namespace RateLedger.Domain.Common;

/// <summary>
/// Poslovni izuzetak sa stabilnim kodom (za mapiranje poruka na frontendu) i HTTP statusom (400/403/404/409/412).
/// </summary>
public sealed class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }

    public DomainException(string code, string message, int statusCode = 400) : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public static DomainException Validation(string code, string message) => new(code, message, 400);
    public static DomainException Forbidden(string code = "FORBIDDEN", string message = "Nemate pravo za ovu radnju.") => new(code, message, 403);
    public static DomainException NotFound(string code = "NOT_FOUND", string message = "Traženi zapis nije pronađen.") => new(code, message, 404);
    public static DomainException Conflict(string code, string message) => new(code, message, 409);
    public static DomainException PreconditionFailed(string code, string message) => new(code, message, 412);
}
