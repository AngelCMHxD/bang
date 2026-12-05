using System.Collections.Concurrent;
using osu.Game.Rulesets.Replays;

namespace Bang.Web.Services;

public class ReplayBufferService
{
	private readonly ConcurrentDictionary<long, List<ReplayFrame>> _replayBuffers = new();

	public void StartSession(long scoreToken)
	{
		_replayBuffers[scoreToken] = new List<ReplayFrame>();
	}

	public void AddFrames(long scoreToken, IEnumerable<ReplayFrame> frames)
	{
		if (_replayBuffers.TryGetValue(scoreToken, out var buffer))
		{
			lock (buffer)
			{
				buffer.AddRange(frames);
			}
		}
	}

	public List<ReplayFrame>? GetReplayBuffer(long scoreToken)
	{
		if (_replayBuffers.TryGetValue(scoreToken, out var buffer))
		{
			lock (buffer)
			{
				return buffer.ToList();
			}
		}

		return null;
	}

	public List<ReplayFrame>? EndSession(long scoreToken)
	{
		if (_replayBuffers.TryRemove(scoreToken, out var buffer))
		{
			lock (buffer)
			{
				return buffer.ToList();
			}
		}

		return null;
	}
}
