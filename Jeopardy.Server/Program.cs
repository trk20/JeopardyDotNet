using Jeopardy.Server.Boards;
using Jeopardy.Server.Game;
using Jeopardy.Server.Hosting;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["text/javascript", "application/wasm"]);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(Random.Shared);
builder.Services.AddSingleton<IReadOnlyList<BoardDefinition>>(BoardCatalog.FindBoards(typeof(Program).Assembly));
builder.Services.AddSingleton<GameActor>();
builder.Services.AddHostedService(services => services.GetRequiredService<GameActor>());

var app = builder.Build();

app.UseResponseCompression();

// Short keep-alives so that a phone that went to sleep shows as disconnected soon after. This comes before the dev
// server, which adds WebSockets with the default options, because the first to run applies its options.
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(10),
    KeepAliveTimeout = TimeSpan.FromSeconds(10),
});

if (app.Environment.IsDevelopment())
{
    // Live reload: a change in the client rebuilds it and reloads the browser, keeping signal and form state.
    app.UseNetWasmUIDevServer();

    // Fresh game for the drive tool's scenarios, without restarting the server.
    app.MapPost("/dev/reset", (GameActor actor) => actor.Post(new ActorMessage.Reset()));
}

app.MapGameSocket();
app.MapJoinEndpoints();

// The NetWasm.UI client (NetWasmUIClientProject in Jeopardy.Server.csproj): its files, and index.html for every other path.
app.UsePrecompressedClientFiles();
app.MapNetWasmUI();

app.Run();

public partial class Program;
