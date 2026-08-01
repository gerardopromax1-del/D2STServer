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

public sealed record ApiUser(uint AccountId, ulong SteamId, string PersonaName, uint AppId);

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
