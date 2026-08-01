namespace D2ST.Core.Events;

/// <summary>
/// Event type discriminators. The strings are the client's dispatch keys, so
/// they must match the shim's event pump verbatim.
/// </summary>
public static class SteamEventTypes
{
    public const string PersonaStateChanged = "persona_state_changed";
    public const string FriendPresenceChanged = "friend_presence_changed";
    public const string FriendAdded = "friend_added";
    public const string FriendRemoved = "friend_removed";
    public const string FriendRequestReceived = "friend_request_received";
    public const string FriendRequestSent = "friend_request_sent";
}
