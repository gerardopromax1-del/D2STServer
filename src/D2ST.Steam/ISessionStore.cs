using D2ST.Core.Steam;

namespace D2ST.Steam;

/// <summary>
/// Holds the access tokens handed out at logon so later calls (GC exchange and
/// poll) can be tied back to an account instead of trusting whatever account id
/// the caller puts in the request body.
/// </summary>
public interface ISessionStore
{
    void Add(SteamSession session);

    SteamSession? Find(string? token);

    bool Remove(string? token);
}
