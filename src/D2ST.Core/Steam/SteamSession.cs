using D2ST.Core.Accounts;

namespace D2ST.Core.Steam;

/// <summary>
/// An authenticated session bound to a <see cref="SteamAccount"/>. The client
/// build is not known at logon (the shim only learns it once the game sends its
/// GCClientHello), so <see cref="ClientVersion"/> is filled in later and kept
/// here for the lifetime of the session.
/// </summary>
public sealed class SteamSession
{
    public required SteamAccount Account { get; init; }

    public required string Token { get; init; }

    public required string RefreshToken { get; init; }

    public required DateTimeOffset IssuedAt { get; init; }

    public uint AppId { get; init; }

    public string? PersonaName { get; set; }

    public int ClientVersion { get; set; }
}
