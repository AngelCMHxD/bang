using System.Security.Claims;
using Bang.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.API;
using osu.Game.Online.Matchmaking;
using osu.Game.Online.Matchmaking.Requests;
using osu.Game.Online.Matchmaking.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.MatchTypes.RankedPlay;
using osu.Game.Online.RankedPlay;
using osu.Game.Online.Rooms;
using osu.Game.Users;

namespace Bang.Web.Hubs;

[Authorize]
public class MultiplayerHub
	: Hub<IMultiplayerClient>,
		IMultiplayerServer,
		IMatchmakingServer,
		IRankedPlayServer
{
	public Task LeaveRoom()
	{
		throw new NotImplementedException();
	}

	public Task TransferHost(int userId)
	{
		throw new NotImplementedException();
	}

	public Task KickUser(int userId)
	{
		throw new NotImplementedException();
	}

	public Task ChangeSettings(MultiplayerRoomSettings settings)
	{
		throw new NotImplementedException();
	}

	public Task ChangeState(MultiplayerUserState newState)
	{
		throw new NotImplementedException();
	}

	public Task ChangeBeatmapAvailability(BeatmapAvailability newBeatmapAvailability)
	{
		throw new NotImplementedException();
	}

	public Task ChangeUserStyle(int? beatmapId, int? rulesetId)
	{
		throw new NotImplementedException();
	}

	public Task ChangeUserMods(IEnumerable<APIMod> newMods)
	{
		throw new NotImplementedException();
	}

	public Task SendMatchRequest(MatchUserRequest request)
	{
		throw new NotImplementedException();
	}

	public Task StartMatch()
	{
		throw new NotImplementedException();
	}

	public Task AbortMatch()
	{
		throw new NotImplementedException();
	}

	public Task AbortGameplay()
	{
		throw new NotImplementedException();
	}

	public Task AddPlaylistItem(MultiplayerPlaylistItem item)
	{
		throw new NotImplementedException();
	}

	public Task EditPlaylistItem(MultiplayerPlaylistItem item)
	{
		throw new NotImplementedException();
	}

	public Task RemovePlaylistItem(long playlistItemId)
	{
		throw new NotImplementedException();
	}

	public Task VoteToSkipIntro()
	{
		throw new NotImplementedException();
	}

	public Task InvitePlayer(int userId)
	{
		throw new NotImplementedException();
	}

	public Task<MultiplayerRoom> CreateRoom(MultiplayerRoom room)
	{
		throw new NotImplementedException();
	}

	public Task<MultiplayerRoom> JoinRoom(long roomId)
	{
		throw new NotImplementedException();
	}

	public Task<MultiplayerRoom> JoinRoomWithPassword(long roomId, string password)
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingPool[]> GetMatchmakingPoolsOfType(MatchmakingPoolType type)
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingJoinLobbyResponse> MatchmakingJoinLobbyWithParams(
		MatchmakingJoinLobbyRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingLeaveLobby()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingJoinQueue(int poolId)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingLeaveQueue()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingAcceptInvitation()
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingIssueDuelResponse> MatchmakingIssueDuel(
		MatchmakingIssueDuelRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingAcceptDuelResponse> MatchmakingAcceptDuel(
		MatchmakingAcceptDuelRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingDeclineInvitation()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingToggleSelection(long playlistItemId)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingSkipToNextStage()
	{
		throw new NotImplementedException();
	}

	public Task DiscardCards(RankedPlayCardItem[] cards)
	{
		throw new NotImplementedException();
	}

	public Task PlayCard(RankedPlayCardItem card)
	{
		throw new NotImplementedException();
	}
}
