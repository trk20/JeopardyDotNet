using System.Security.Cryptography;
using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

/// <summary>Registry of seat tokens: the host's, and each player's. A client that reconnects with its token gets its seat back.</summary>
public sealed class Seats
{
    private readonly Dictionary<string, PlayerId> players = [];
    private string? hostToken;

    public bool IsHost(string? token) => token is not null && token == hostToken;

    /// <summary>Returns a new host token, which replaces any earlier one.</summary>
    public string IssueHostToken()
    {
        hostToken = NewToken();
        return hostToken;
    }

    public PlayerId? FindPlayer(string? token) =>
        token is not null && players.TryGetValue(token, out var player) ? player : null;

    public string IssuePlayerToken(PlayerId player)
    {
        var token = NewToken();
        players[token] = player;
        return token;
    }

    public void Forget(PlayerId player)
    {
        foreach (var (token, seated) in players.ToList())
        {
            if (seated == player) players.Remove(token);
        }
    }

    private static string NewToken() => RandomNumberGenerator.GetHexString(32, lowercase: true);
}
