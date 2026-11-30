using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Spectator;

namespace Bang.Web.Hubs;

[Authorize]
public class SpectatorHub : Hub<ISpectatorClient>, ISpectatorServer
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
        throw new NotImplementedException();
    }

    public Task SendFrameDataV2(long? scoreToken, FrameDataBundle data)
    {
        throw new NotImplementedException();
    }

    public Task EndPlaySessionV2(long? scoreToken, SpectatedUserState finalState)
    {
        throw new NotImplementedException();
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