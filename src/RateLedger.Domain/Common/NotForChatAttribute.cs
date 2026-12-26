namespace RateLedger.Domain.Common;

/// <summary>
/// Označava polja DTO-a koja se nikada ne smiju slati u MCP odgovore (lični podaci, interne napomene).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotForChatAttribute : Attribute;
