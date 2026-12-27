using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RateLedger.Api.Mcp;
using RateLedger.Api.Middleware;
using RateLedger.Api.Security;
using RateLedger.Application.Abstractions;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Infrastructure.Email;
using RateLedger.Infrastructure.Exports;
using RateLedger.Infrastructure.Ingestion;
using RateLedger.Infrastructure.Persistence;
using RateLedger.Infrastructure.Security;
using RateLedger.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();

// PostgreSQL + RLS connection interceptor
builder.Services.AddScoped<PostgresRlsConnectionInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
                  ?? throw new InvalidOperationException("Nedostaje ConnectionStrings:DefaultConnection.");
    options.UseNpgsql(connStr);
    options.AddInterceptors(sp.GetRequiredService<PostgresRlsConnectionInterceptor>());
});
builder.Services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

// ASP.NET Core Identity sa dinamičkim rolama i jedinstvenom fabrikom claimova
builder.Services.AddIdentity<AppUser, AppRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IUserClaimsPrincipalFactory<AppUser>, AppUserClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "rateledger.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.Events.OnRedirectToLogin = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return WriteAuthProblemAsync(ctx.HttpContext, 401, "SESSION_EXPIRED", "Sesija je istekla — prijavite se ponovo.");
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return WriteAuthProblemAsync(ctx.HttpContext, 403, "FORBIDDEN", "Nemate pravo za ovu radnju.");
    };
});

// Šema prijave za MCP lični Bearer token (nikad cookie)
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, McpTokenAuthenticationHandler>(
        McpTokenAuthenticationHandler.SchemeName, _ => { });

// Dinamička autorizacija po permisijama
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorization();

// Aplikacijski servisi (dijele ih REST kontroleri i MCP alati)
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<ITenantScopeService, TenantScopeService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<TenantService>();
builder.Services.AddScoped<InterestRateService>();
builder.Services.AddScoped<InterestCaseService>();
builder.Services.AddScoped<LoanPlanService>();
builder.Services.AddScoped<McpTokenService>();
builder.Services.AddScoped<AuditQueryService>();
builder.Services.AddScoped<IAdminService, AdminService>();

// Parseri i izvozi (Excel + PDF)
builder.Services.AddSingleton<IInterestItemsFileParser, InterestItemsFileParser>();
builder.Services.AddSingleton<IInterestStatementExporter, InterestStatementExporter>();
builder.Services.AddSingleton<ILoanPlanExporter, LoanPlanExporter>();

// Konfigurabilan SMTP mail server
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddScoped<IEmailSenderService, SmtpEmailSenderService>();

// REST kontroleri
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    });

// MCP server u istom procesu na /mcp
builder.Services.AddRateLedgerMcp();

var app = builder.Build();

if (builder.Configuration.GetValue("Database:AutoSeed", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
    await DbSeeder.SeedAsync(db, userManager, roleManager, app.Environment.IsDevelopment(), builder.Configuration);
}

var forwardedOptions = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

if (app.Environment.IsDevelopment())
{
    // U Preview iframe-u preko HTTPS proxy-ja pregledač zahtijeva SameSite=None; Secure za kolačić sesije.
    app.UseCookiePolicy(new CookiePolicyOptions
    {
        OnAppendCookie = ctx =>
        {
            if (ctx.Context.Request.IsHttps && ctx.CookieOptions.SameSite == SameSiteMode.Lax)
            {
                ctx.CookieOptions.SameSite = SameSiteMode.None;
                ctx.CookieOptions.Secure = true;
            }
        }
    });
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<DomainExceptionMiddleware>();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<MustChangePasswordMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapMcp("/mcp")
    .RequireAuthorization(McpRegistration.McpPolicyName)
    .RequireRateLimiting(McpRegistration.McpRateLimitPolicyName);

app.MapFallback(context =>
{
    if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
    if (!File.Exists(indexPath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return context.Response.WriteAsync("Frontend build nije pronađen u wwwroot. Pokrenite npm run build u src/RateLedger.Web.");
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    return context.Response.SendFileAsync(indexPath);
});

app.Run();

static Task WriteAuthProblemAsync(HttpContext ctx, int status, string code, string detail)
{
    var corrId = ctx.Items["CorrelationId"] as string ?? ctx.TraceIdentifier;
    var problem = new ProblemDetails
    {
        Status = status,
        Title = status == 401 ? "Potrebna prijava" : "Pristup odbijen",
        Detail = detail,
        Instance = ctx.Request.Path
    };
    problem.Extensions["code"] = code;
    problem.Extensions["correlationId"] = corrId;
    ctx.Response.ContentType = "application/problem+json; charset=utf-8";
    return ctx.Response.WriteAsync(JsonSerializer.Serialize(problem, new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }));
}

public partial class Program;
