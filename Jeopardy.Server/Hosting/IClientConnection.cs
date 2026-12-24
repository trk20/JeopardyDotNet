using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

/// <summary>Connection to a browser. Sends are queued, so they never wait on the network.</summary>
public interface IClientConnection
{
    void Send(ServerMessage message);

    /// <summary>Close the connection at once, without sending the queued messages.</summary>
    void Abort();
}

public enum ClientRole
{
    Board,
    Host,
    Player,
}
