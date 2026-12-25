namespace Jeopardy.Server.Hosting;

/// <summary>The host password that a browser needs to connect as the host, if one is configured.</summary>
public sealed record HostAccess(string? Password)
{
    public bool Allows(string? password) => string.IsNullOrEmpty(Password) || password == Password;
}
