namespace D2ST.Api.Contracts;

// Wire shapes below mirror the DTOs the injected Steamworks shim
// (soulhuntermax/steam_api, Managers/APIClient.cs) serializes, including their
// PascalCase member names, so the two sides stay byte-compatible.

public sealed record VersionResponse(string Version);

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(ulong SteamId, uint AccountId, string Token);

/// <summary>Body of the shim's POST /api/auth/steam/session logon.</summary>
public sealed record SteamSessionRequest(
    uint AccountId,
    ulong SteamId,
    uint AppId,
    string? PersonaName,
    string? ClientInstanceId,
    string? ProcessRole,
    bool UseActiveWebUser);

public sealed record SteamSessionResponse(string AccessToken, string RefreshToken, ApiUser User);

/// <summary>
/// A player as the client renders it. Presence members are zeroed for offline
/// players: the client treats a non-zero AppId as "currently playing".
/// </summary>
public sealed record ApiUser(
    uint AccountId,
    ulong SteamId,
    string PersonaName,
    uint AppId,
    ulong LobbyId,
    ulong GameServerSteamId,
    uint GameServerIp,
    ushort GameServerPort,
    bool HasFriend,
    int FriendRelationship,
    int PersonaState,
    int PlayerLevel,
    IReadOnlyDictionary<string, string> RichPresence);

public sealed record PersonaUpdateRequest(string PersonaName);

public sealed record PresenceUpdateRequest(string Key, string? Value);

public sealed record GameServerPresenceUpdateRequest(ulong SteamId, uint Ip, ushort Port);

public sealed record AvatarUpdateRequest(string ContentBase64);

/// <summary>Target of a friend action, by Steam id or by persona/username.</summary>
public sealed record FriendActionRequest(ulong SteamId, string? Identifier);

/// <summary>
/// One pushed event. Members outside the event's own type stay at their
/// defaults; the client only reads the ones its handler for
/// <paramref name="Type"/> cares about.
/// </summary>
public sealed record ApiEvent(
    string Type,
    ulong SteamId,
    uint AccountId,
    string PersonaName,
    uint AppId,
    ulong LobbyId,
    ulong GameServerSteamId,
    uint GameServerIp,
    ushort GameServerPort,
    int PersonaState,
    int ChangeFlags,
    int FriendRelationship,
    string RequestId,
    IReadOnlyDictionary<string, string> RichPresence);

/// <param name="Cursor">Echoed back on the next poll to resume where this batch ended.</param>
public sealed record ApiEventEnvelope(string Cursor, IReadOnlyList<ApiEvent> Events);

/// <summary>
/// One GC message in either direction. The body is the protobuf payload only:
/// the shim builds and strips the 8-byte GC header itself, carrying the job id
/// out of band in <paramref name="TargetJobId"/>.
/// </summary>
public sealed record GcMessageDto(
    uint AppId,
    uint MessageType,
    string PayloadBase64,
    ulong? TargetJobId,
    bool Protobuf);

public sealed record GcExchangeRequest(
    uint AppId,
    uint MessageType,
    string? BodyBase64,
    ulong SourceJobId,
    ulong SteamId,
    bool GameServer);

public sealed record GcPollRequest(uint AppId, ulong SteamId, bool GameServer);

public sealed record GcExchangeResponse(bool Handled, IReadOnlyList<GcMessageDto> Messages);
