using System.Collections.Concurrent;
using osu.Game.Users;

namespace Bang.Web.Services;

public class PlayerStatusService
{
	private readonly ConcurrentDictionary<int, UserPresence> _userPresences = new();

	public UserPresence? GetUserPresence(int userId)
	{
		return _userPresences.TryGetValue(userId, out var presence) ? presence : null;
	}

	public void UpdateUserPresence(int userId, UserPresence newPresence)
	{
		_userPresences[userId] = newPresence;
	}

	public void RemoveUserPresence(int userId)
	{
		_userPresences.TryRemove(userId, out _);
	}

	public IEnumerable<KeyValuePair<int, UserPresence>> GetAllUserPresences()
	{
		return _userPresences.ToList();
	}
}
