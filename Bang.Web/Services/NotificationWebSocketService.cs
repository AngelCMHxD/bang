using System.Collections.Concurrent;
using System.Net.WebSockets;
using Bang.Web.Mapping.BanchoAPI;
using osu.Game.Users;

namespace Bang.Web.Services;

public class NotificationWebSocketService
{
	private readonly ConcurrentDictionary<int, WebSocket> _connections = new();

	public void RegisterConnection(int userId, WebSocket webSocket)
	{
		_connections[userId] = webSocket;
	}

	public async Task SendEventAsync(
		IEnumerable<int> userIds,
		string eventName,
		object? data = null
	)
	{
		foreach (var userId in userIds)
		{
			_connections.TryGetValue(userId, out var webSocket);

			if (webSocket == null || webSocket.State == WebSocketState.Connecting)
				continue;

			if (webSocket.State != WebSocketState.Open)
			{
				RemoveConnection(userId);
				continue;
			}

			var message = new { Event = eventName, Data = data };

			var jsonMessage = System.Text.Json.JsonSerializer.Serialize(
				message,
				BanchoJson.Options
			);
			var messageBytes = System.Text.Encoding.UTF8.GetBytes(jsonMessage);
			var buffer = new ArraySegment<byte>(messageBytes);

			try
			{
				await webSocket.SendAsync(
					buffer,
					WebSocketMessageType.Text,
					true,
					CancellationToken.None
				);
			}
			catch { }
		}
	}

	public void RemoveConnection(int userId)
	{
		_connections.TryRemove(userId, out _);
	}
}
