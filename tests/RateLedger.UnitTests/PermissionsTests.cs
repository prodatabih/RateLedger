using RateLedger.Domain.Security;
using Xunit;

namespace RateLedger.UnitTests;

public sealed class PermissionsTests
{
    [Fact]
    public void AllPermissions_FollowDomainScopeActionFormatAndAreUnique()
    {
        Assert.NotEmpty(Permissions.All);
        Assert.Equal(Permissions.All.Count, Permissions.All.Distinct(StringComparer.Ordinal).Count());

        foreach (var p in Permissions.All)
        {
            Assert.True(Permissions.Exists(p));
            var parts = p.Split('.');
            Assert.True(parts.Length is 2 or 3, $"Permisija '{p}' nema ispravan format.");
        }

        Assert.False(Permissions.Exists("non.existent.permission"));
        Assert.False(Permissions.Exists(null));
    }
}
