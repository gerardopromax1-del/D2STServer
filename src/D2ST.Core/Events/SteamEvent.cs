using D2ST.Core.Social;
using D2ST.Core.Steam;

namespace D2ST.Core.Events;

/// <summary>
/// One server-pushed event drained by the client through the event stream. The
/// client dispatches on <see cref="Type"/> and only reads the fields that type
/// carries, so unrelated members stay at their defaults.
/// </summary>
public sealed record SteamEvent
{
    public required string Type { get; init; }

    /// <summary>Player the event is about (not the recipient).</summary>
    public ulong SteamId { get; init; }

    public uint AccountId { get; init; }

    public string PersonaName { get; init; } = string.Empty;

    public uint AppId { get; init; }

    public ulong LobbyId { get; init; }

    public ulong GameServerSteamId { get; init; }

    public uint GameServerIp { get; init; }

    public ushort GameServerPort { get; init; }

    public int PersonaState { get; init; }

    public PersonaChange ChangeFlags { get; init; }

    public FriendRelationship FriendRelationship { get; init; }

    public string RequestId { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, string> RichPresence { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}
