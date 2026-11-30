using System.Security.Claims;
using Bang.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Metadata;
using osu.Game.Users;

namespace Bang.Web.Hubs;

[Authorize]
public class MetadataHub(BangDbContext db) : Hub<IMetadataClient>, IMetadataServer
{
    private static UserPresence _presence = new()
    {
        Status = UserStatus.Online,
    };
    
    private int CurrentUserId => int.Parse(Context.UserIdentifier!);
    
    public Task<BeatmapUpdates> GetChangesSince(int queueId)
    {
        throw new NotImplementedException();
    }

    public Task UpdateActivity(UserActivity? activity)
    {
        _presence.Activity = activity;
        return Clients.All.UserPresenceUpdated(CurrentUserId, _presence);
    }

    public Task UpdateStatus(UserStatus? status)
    {
        _presence.Status = UserStatus.Online;
        return Clients.All.UserPresenceUpdated(CurrentUserId, _presence);
    }

    public Task BeginWatchingUserPresence() => Task.FromResult(_presence);

    public Task EndWatchingUserPresence() => Task.CompletedTask;

    public Task<MultiplayerPlaylistItemStats[]> BeginWatchingMultiplayerRoom(long id) => Task.FromResult(Array.Empty<MultiplayerPlaylistItemStats>());


    public Task EndWatchingMultiplayerRoom(long id) => Task.CompletedTask;


    public Task RefreshFriends() => Task.CompletedTask;
}