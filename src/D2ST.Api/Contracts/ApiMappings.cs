using D2ST.Core.Events;
using D2ST.Core.Steam;

namespace D2ST.Api.Contracts;

/// <summary>Domain to wire conversions for the shim-facing endpoints.</summary>
public static class ApiMappings
{
    public static ApiUser ToApiUser(this UserProfile profile) => new(
        profile.AccountId,
        profile.SteamId,
        profile.PersonaName,
        profile.AppId,
        profile.LobbyId,
        profile.GameServerSteamId,
        profile.GameServerIp,
        profile.GameServerPort,
        profile.IsFriend,
        (int)profile.Relationship,
        profile.PersonaState,
        PlayerLevel: 0,
        profile.RichPresence);

    public static ApiEvent ToApiEvent(this SteamEvent steamEvent) => new(
        steamEvent.Type,
        steamEvent.SteamId,
        steamEvent.AccountId,
        steamEvent.PersonaName,
        steamEvent.AppId,
        steamEvent.LobbyId,
        steamEvent.GameServerSteamId,
        steamEvent.GameServerIp,
        steamEvent.GameServerPort,
        steamEvent.PersonaState,
        (int)steamEvent.ChangeFlags,
        (int)steamEvent.FriendRelationship,
        steamEvent.RequestId,
        steamEvent.RichPresence);
}
