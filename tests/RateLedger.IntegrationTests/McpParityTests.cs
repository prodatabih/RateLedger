using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using ModelContextProtocol.Server;
using RateLedger.Api.Mcp;
using Xunit;

namespace RateLedger.IntegrationTests;

/// <summary>
/// Automatski test pariteta kontrolera i MCP alata po skill-neapp 4.9 standardu.
/// </summary>
public sealed class McpParityTests
{
    private static readonly Assembly ApiAssembly = typeof(McpRegistration).Assembly;

    [Fact]
    public void AllControllerActions_HaveMatchingMcpToolOrNoMcpReason()
    {
        var toolMethods = McpRegistration.RegisteredToolTypes
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null)
            .ToList();

        var mirrorMap = new Dictionary<(Type Controller, string Action), List<MethodInfo>>();
        foreach (var tm in toolMethods)
        {
            foreach (var mirror in tm.GetCustomAttributes<McpMirrorsAttribute>())
            {
                var key = (mirror.ControllerType, mirror.ActionName);
                if (!mirrorMap.TryGetValue(key, out var list))
                {
                    list = [];
                    mirrorMap[key] = list;
                }
                list.Add(tm);
            }
        }

        var controllers = ApiAssembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .ToList();

        Assert.NotEmpty(controllers);

        foreach (var controller in controllers)
        {
            var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
                .ToList();

            foreach (var action in actions)
            {
                var noMcp = action.GetCustomAttribute<NoMcpAttribute>();
                var isAnonymous = action.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
                var hasMirror = mirrorMap.TryGetValue((controller, action.Name), out var mirrors);

                if (isAnonymous)
                {
                    Assert.False(hasMirror, $"Javna akcija {controller.Name}.{action.Name} se ne smije zrcaliti — označite je sa [NoMcp].");
                    Assert.NotNull(noMcp);
                }

                if (noMcp is not null)
                {
                    Assert.True(noMcp.Reason.Trim().Length >= 10,
                        $"{controller.Name}.{action.Name} — razlog izuzeća u [NoMcp] mora biti rečenica (najmanje 10 znakova).");
                    continue;
                }

                Assert.True(hasMirror,
                    $"{controller.Name}.{action.Name} — dodajte MCP alat sa [McpMirrors(typeof({controller.Name}), nameof({controller.Name}.{action.Name}))] ili [NoMcp(\"razlog\")].");

                var actionPolicies = ExtractPolicies(controller).Concat(ExtractPolicies(action)).OrderBy(p => p).ToList();
                var isGet = action.GetCustomAttributes<HttpGetAttribute>().Any();

                foreach (var tm in mirrors!)
                {
                    var toolAttr = tm.GetCustomAttribute<McpServerToolAttribute>()!;
                    var toolPolicies = ExtractPolicies(tm.DeclaringType!).Concat(ExtractPolicies(tm)).OrderBy(p => p).ToList();

                    Assert.Equal(actionPolicies, toolPolicies);
                    Assert.Equal(isGet, toolAttr.ReadOnly);
                }
            }
        }
    }

    [Fact]
    public void AllMcpTools_HaveValidMirrorOrMcpOwn_AndAllToolTypesRegistered()
    {
        var allToolTypes = ApiAssembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .ToHashSet();

        foreach (var tt in allToolTypes)
        {
            Assert.Contains(tt, McpRegistration.RegisteredToolTypes);
        }

        foreach (var tt in McpRegistration.RegisteredToolTypes)
        {
            var methods = tt.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null);

            foreach (var m in methods)
            {
                var mirrors = m.GetCustomAttributes<McpMirrorsAttribute>().ToList();
                var own = m.GetCustomAttribute<McpOwnAttribute>();

                Assert.True(mirrors.Count > 0 || own is not null,
                    $"MCP alat {m.Name} mora imati [McpMirrors] ili [McpOwn].");

                foreach (var mirror in mirrors)
                {
                    var target = mirror.ControllerType.GetMethod(mirror.ActionName);
                    Assert.NotNull(target);
                }
            }
        }
    }

    private static IEnumerable<string> ExtractPolicies(MemberInfo member) =>
        member.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Select(a => a.Policy)
            .Where(p => !string.IsNullOrWhiteSpace(p))!;
}
