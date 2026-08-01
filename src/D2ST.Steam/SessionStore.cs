using System.Collections.Concurrent;
using D2ST.Core.Steam;

namespace D2ST.Steam;

/// <summary>
/// In-memory session table. Sessions are process-lifetime only: a server restart
/// forces the shim to re-run its logon handshake, which it already does whenever
/// a call comes back 401.
/// </summary>
public sealed class SessionStore : ISessionStore
{
    private readonly ConcurrentDictionary<string, SteamSession> _sessions = new(StringComparer.Ordinal);

    public void Add(SteamSession session) => _sessions[session.Token] = session;

    public SteamSession? Find(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        return _sessions.TryGetValue(token, out var session) ? session : null;
    }

    public bool Remove(string? token) =>
        !string.IsNullOrWhiteSpace(token) && _sessions.TryRemove(token, out _);
}
