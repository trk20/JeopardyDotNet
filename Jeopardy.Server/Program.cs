using Jeopardy.Server.Boards;
using Jeopardy.Server.Game;
using Jeopardy.Server.Hosting;
using Jeopardy.Shared;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["text/javascript", "application/wasm"]);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddGrpc(o => o.MaxReceiveMessageSize = 16 * 1024);
builder.Services.AddMagicOnion(o =>
{
    o.EnableStreamingHubHeartbeat = true;
    o.StreamingHubHeartbeatInterval = TimeSpan.FromMilliseconds(HubConnection.HeartbeatIntervalMs);
    o.StreamingHubHeartbeatTimeout = TimeSpan.FromMilliseconds(HubConnection.HeartbeatIntervalMs);
});
builder.Services.AddSingleton(Random.Shared);
builder.Services.AddSingleton<IReadOnlyList<BoardDefinition>>(BoardCatalog.FindBoards(typeof(Program).Assembly));
builder.Services.AddSingleton(new HostAccess(builder.Configuration["HostPassword"]));
builder.Services.AddSingleton<GameActor>();
builder.Services.AddHostedService(services => services.GetRequiredService<GameActor>());

var app = builder.Build();

app.UseResponseCompression();

// Show clients as having disconnected quickly with short keep-alives
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(10),
    KeepAliveTimeout = TimeSpan.FromSeconds(10),
});

// gRPC over ws - browsers can't make streaming gRPC calls normally
app.UseGrpcWebSocketRequestRoutingEnabler();
app.UseRouting();
app.UseGrpcWebSocketBridge();

if (app.Environment.IsDevelopment())
{
    // Live reload: a change in the client rebuilds it and reloads the browser, keeping signal and form state.
    app.UseNetWasmUIDevServer();

    // Reset to a fresh game without restarting the server.
    app.MapPost("/dev/reset", (GameActor actor) => actor.Post(new ActorMessage.Reset()));
}

app.MapMagicOnionService();
app.MapJoinEndpoints();

// The precompressed NetWasm.UI client
app.UsePrecompressedClientFiles();
app.MapNetWasmUI();

app.Run();

