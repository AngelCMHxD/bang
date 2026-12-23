using System.Collections.Concurrent;
using osu.Game.Rulesets.Replays;

namespace Bang.Web.Services;

public class ReplayBuffer
{
	public List<ReplayFrame> Frames { get; } = new();
	public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.UtcNow;
}

public class ReplayBufferService
{
	private readonly ConcurrentDictionary<long, ReplayBuffer> _replayBuffers = new();

	public void StartSession(long scoreToken)
	{
		_replayBuffers[scoreToken] = new ReplayBuffer();
	}

	public void AddFrames(long scoreToken, IEnumerable<ReplayFrame> frames)
	{
		if (_replayBuffers.TryGetValue(scoreToken, out var buffer))
		{
			lock (buffer)
			{
				buffer.Frames.AddRange(frames);
				buffer.LastUpdated = DateTimeOffset.UtcNow;
			}
		}
	}

	public List<ReplayFrame>? GetReplayBuffer(long scoreToken)
	{
		if (_replayBuffers.TryGetValue(scoreToken, out var buffer))
		{
			lock (buffer)
			{
				return buffer.Frames.ToList();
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
				return buffer.Frames.ToList();
			}
		}

		return null;
	}

	public void CleanupOldSessions(TimeSpan maxIdle, CancellationToken cancellationToken)
	{
		var now = DateTimeOffset.UtcNow;
		foreach (var replayKeyValue in _replayBuffers)
		{
			if (cancellationToken.IsCancellationRequested)
				break;

			lock (replayKeyValue.Value)
			{
				if (cancellationToken.IsCancellationRequested)
					break;

				if (now - replayKeyValue.Value.LastUpdated > maxIdle)
				{
					_replayBuffers.TryRemove(replayKeyValue.Key, out _);
				}
			}
		}
	}
}
