using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Spectator;

namespace Bang.Web.Hubs;

[Authorize]
public class SpectatorHub(ReplayBufferService replayBufferService)
	: Hub<ISpectatorClient>,
		ISpectatorServer
{
	public Task BeginPlaySession(long? scoreToken, SpectatorState state)
	{
		throw new NotImplementedException();
	}

	public Task SendFrameData(FrameDataBundle data)
	{
		throw new NotImplementedException();
	}

	public Task EndPlaySession(SpectatorState state)
	{
		throw new NotImplementedException();
	}

	public Task BeginPlaySessionV2(long? scoreToken, SpectatorState state)
	{
		if (scoreToken is { } token)
			replayBufferService.StartSession(token);

		return Task.CompletedTask;
	}

	public Task SendFrameDataV2(long? scoreToken, FrameDataBundle data)
	{
		if (scoreToken is { } token)
			replayBufferService.AddFrames(token, data.Frames);

		return Task.CompletedTask;
	}

	public Task EndPlaySessionV2(long? scoreToken, SpectatedUserState finalState)
	{
		if (scoreToken is { } token && finalState != SpectatedUserState.Passed)
			replayBufferService.EndSession(token);

		return Task.CompletedTask;
	}

	public Task StartWatchingUser(int userId)
	{
		throw new NotImplementedException();
	}

	public Task EndWatchingUser(int userId)
	{
		throw new NotImplementedException();
	}
}
