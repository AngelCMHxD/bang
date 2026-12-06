using System.Collections.Concurrent;
using osu.Game.Online.Spectator;

namespace Bang.Web.Services;

public class SpectatorStateService
{
	private readonly ConcurrentDictionary<int, SpectatorState> _spectatorStates = new();

	public SpectatorState? GetSpectatorState(int userId)
	{
		return _spectatorStates.GetValueOrDefault(userId);
	}

	public void UpdateSpectatorState(int userId, SpectatorState newState)
	{
		_spectatorStates.AddOrUpdate(userId, newState, (_, _) => newState);
	}

	public void RemoveSpectatorState(int userId)
	{
		_spectatorStates.TryRemove(userId, out _);
	}
}
