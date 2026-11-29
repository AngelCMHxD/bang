using System.Net.WebSockets;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR().AddMessagePackProtocol();
var app = builder.Build();

app.UseWebSockets();

app.MapGet("/", () => "Bang server is alive!");

app.MapPost("/oauth/token", () => Results.Ok(new
{
    token_type = "Bearer",
    expires_in = 86400,
    access_token = "dev-access-token",
    refresh_token = "dev-refresh-token"
}));

app.MapGet("/api/v2/me/{mode?}", () => Results.Ok(new
{
    id = 1,
    username = "Angel",
    country_code = "CO",
    avatar_url = "https://a.ppy.sh/2",
    is_online = true,
    statistics = new
    {
        global_rank = 1,
        pp = 727.0
    }
}));

app.MapGet("/api/v2/notifications", (HttpContext context) => Results.Ok(new
{
    hasMore = false,
    notifications = Array.Empty<object>(),
    unread_count = 0,
    notification_endpoint = $"ws://{context.Request.Host}/api/v2/notifications/websocket"
}));

app.MapGet("/api/v2/chat/updates", () => Results.Ok(new
{
    presence = Array.Empty<object>(),
    silences = Array.Empty<object>()
}));

app.MapPost("/api/v2/chat/ack", () => Results.Ok(new
{
    silences = Array.Empty<object>(),
}));

app.MapGet("/api/v2/chat/channels", () => Results.Ok(Array.Empty<object>()));

app.MapGet("/api/v2/seasonal-backgrounds", () => Results.Ok(new
{
    ends_at = DateTimeOffset.Now.AddDays(7),
    backgrounds = Array.Empty<object>()
}));

app.MapGet("/api/v2/notifications/websocket", async (HttpContext context) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        return Results.BadRequest();
    }
    
    using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
    var buffer = new byte[1024];

    while (webSocket.State == WebSocketState.Open)
    {
        var result = await webSocket.ReceiveAsync(buffer, context.RequestAborted);
        if (result.MessageType == WebSocketMessageType.Close)
            await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", context.RequestAborted);
    }

    return Results.Empty;
});

app.MapHub<MetadataHub>("/signalr/metadata");
app.MapHub<SpectatorHub>("/signalr/spectator");
app.MapHub<MultiplayerHub>("/signalr/multiplayer");

app.Run();

public class SpectatorHub : Hub
{}

public class MultiplayerHub : Hub
{}

public class MetadataHub : Hub
{}

