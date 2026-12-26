using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;

namespace RateLedger.Application.Services;

public sealed record McpTokenDto(
    Guid Id,
    string Name,
    string TokenPrefix,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    string Status);

public sealed record CreatedMcpTokenDto(
    Guid Id,
    string Name,
    string PlaintextToken,
    string TokenPrefix,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);

public sealed class McpTokenService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditService audit)
{
    public const string TokenPrefixMarker = "rateledgermcp_";
    public const int MaxActiveTokensPerUser = 10;
    public const int TokenLifetimeDays = 90;

    public async Task<IReadOnlyList<McpTokenDto>> ListMyTokensAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw DomainException.Forbidden();
        var now = DateTimeOffset.UtcNow;

        var tokens = await db.McpTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        return tokens.Select(t => ToDto(t, now)).ToList();
    }

    public async Task<CreatedMcpTokenDto> CreateTokenAsync(string name, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw DomainException.Forbidden();
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length < 2 || trimmed.Length > 150)
            throw DomainException.Validation("INVALID_TOKEN_NAME", "Unesite naziv tokena (2–150 znakova), npr. 'Laptop, Claude Desktop'.");

        var now = DateTimeOffset.UtcNow;
        var activeCount = await db.McpTokens.CountAsync(
            t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now, ct);

        if (activeCount >= MaxActiveTokensPerUser)
            throw DomainException.PreconditionFailed("TOKEN_LIMIT_REACHED",
                $"Dosegnut je limit od {MaxActiveTokensPerUser} aktivnih tokena. Opozovite neki stari token.");

        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var plaintext = TokenPrefixMarker + Convert.ToHexString(randomBytes).ToLowerInvariant();
        var hash = ComputeSha256Hex(plaintext);
        var prefix = plaintext[..Math.Min(plaintext.Length, 22)] + "…";

        var entity = new McpToken
        {
            UserId = userId,
            Name = trimmed,
            TokenPrefix = prefix,
            TokenHash = hash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(TokenLifetimeDays)
        };

        db.McpTokens.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("McpToken", entity.Id.ToString(), "Created",
            changes: new { entity.Name, entity.TokenPrefix, entity.ExpiresAt }, ct: ct);

        return new CreatedMcpTokenDto(entity.Id, entity.Name, plaintext, entity.TokenPrefix, entity.CreatedAt, entity.ExpiresAt);
    }

    public async Task RevokeTokenAsync(Guid tokenId, bool allowAnyUser = false, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw DomainException.Forbidden();
        var token = await db.McpTokens.FirstOrDefaultAsync(t => t.Id == tokenId, ct);

        if (token is null || (!allowAnyUser && token.UserId != userId))
            throw DomainException.NotFound("TOKEN_NOT_FOUND", "Token nije pronađen.");

        if (token.RevokedAt is null)
        {
            token.RevokedAt = DateTimeOffset.UtcNow;
            token.RevokedByUserId = userId;
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("McpToken", token.Id.ToString(), "Revoked",
                changes: new { token.Name, token.UserId }, ct: ct);
        }
    }

    public static string ComputeSha256Hex(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static McpTokenDto ToDto(McpToken t, DateTimeOffset now)
    {
        var status = t.RevokedAt is not null ? "opozvan" : t.ExpiresAt <= now ? "istekao" : "aktivan";
        return new McpTokenDto(t.Id, t.Name, t.TokenPrefix, t.CreatedAt, t.ExpiresAt, t.LastUsedAt, t.RevokedAt, status);
    }
}
