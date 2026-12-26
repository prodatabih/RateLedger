namespace RateLedger.Api.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var corrId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(corrId) || corrId.Length > 64)
            corrId = Guid.NewGuid().ToString("N")[..12];

        context.Items["CorrelationId"] = corrId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = corrId;
            return Task.CompletedTask;
        });

        await next(context);
    }
}
