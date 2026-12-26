namespace RateLedger.Api.Mcp;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class McpMirrorsAttribute(Type controllerType, string actionName) : Attribute
{
    public Type ControllerType { get; } = controllerType;
    public string ActionName { get; } = actionName;
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class NoMcpAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class McpOwnAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}
