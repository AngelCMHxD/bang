using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Spectator;

namespace Bang.Web.Hubs;

[Authorize]
public class SpectatorHub(
	ReplayBufferService replayBufferService,
	SpectatorStateService spectatorStateService
) : Hub<ISpectatorClient>, ISpectatorServer
{
	private int CurrentUserId => int.Parse(Context.UserIdentifier!);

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

	public async Task BeginPlaySessionV2(long? scoreToken, SpectatorState state)
	{
		if (scoreToken is { } token)
		{
			replayBufferService.StartSession(token);
		}

		spectatorStateService.UpdateSpectatorState(CurrentUserId, state);
		await Clients.Groups($"spectate:{CurrentUserId}").UserBeganPlaying(CurrentUserId, state);
	}

	public async Task SendFrameDataV2(long? scoreToken, FrameDataBundle data)
	{
		if (scoreToken is { } token)
		{
			replayBufferService.AddFrames(token, data.Frames);
		}

		await Clients.Groups($"spectate:{CurrentUserId}").UserSentFrames(CurrentUserId, data);
	}

	public async Task EndPlaySessionV2(long? scoreToken, SpectatedUserState finalState)
	{
		var state = spectatorStateService.GetSpectatorState(CurrentUserId);
		if (state is not null)
		{
			state.State = finalState;
			spectatorStateService.UpdateSpectatorState(CurrentUserId, state);
			await Clients
				.Groups($"spectate:{CurrentUserId}")
				.UserFinishedPlaying(CurrentUserId, state);
		}

		if (scoreToken is { } token && finalState != SpectatedUserState.Passed)
			replayBufferService.EndSession(token);
	}

	public async Task StartWatchingUser(int userId)
	{
		await Groups.AddToGroupAsync(Context.ConnectionId, $"spectate:{userId}");

		var state = spectatorStateService.GetSpectatorState(userId);
		if (state is { State: SpectatedUserState.Playing })
			await Clients.Caller.UserBeganPlaying(userId, state);
	}

	public async Task EndWatchingUser(int userId)
	{
		await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"spectate:{userId}");
	}

	public override async Task OnDisconnectedAsync(Exception? exception)
	{
		var state = spectatorStateService.GetSpectatorState(CurrentUserId);
		spectatorStateService.RemoveSpectatorState(CurrentUserId);

		if (state is not null && state.State == SpectatedUserState.Playing)
		{
			state.State = SpectatedUserState.Quit;
			await Clients
				.Groups($"spectate:{CurrentUserId}")
				.UserFinishedPlaying(CurrentUserId, state);
		}

		await base.OnDisconnectedAsync(exception);
	}
}
