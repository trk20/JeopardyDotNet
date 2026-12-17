using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

/// <summary>Connection to a browser. Sends are queued, so they never wait on the network.</summary>
public interface IClientConnection
{
    void Send(ServerMessage message);

    /// <summary>Close the connection once the queued messages have been sent.</summary>
    void Close();
}

public enum ClientRole
{
    Board,
    Host,
    Player,
}
