namespace D2ST.Protocol.Dota;

/// <summary>
/// Game Coordinator message ids, taken from the generated Valve enums so they
/// cannot drift from the wire protocol.
/// </summary>
public static class GcMsg
{
    public const uint ClientWelcome = (uint)EGCBaseClientMsg.kEMsgGCClientWelcome;
    public const uint ClientHello = (uint)EGCBaseClientMsg.kEMsgGCClientHello;
    public const uint ClientConnectionStatus = (uint)EGCBaseClientMsg.kEMsgGCClientConnectionStatus;
    public const uint ServerWelcome = (uint)EGCBaseClientMsg.kEMsgGCServerWelcome;
    public const uint ServerHello = (uint)EGCBaseClientMsg.kEMsgGCServerHello;
    public const uint ServerConnectionStatus = (uint)EGCBaseClientMsg.kEMsgGCServerConnectionStatus;
    public const uint PingRequest = (uint)EGCBaseClientMsg.kEMsgGCPingRequest;
    public const uint PingResponse = (uint)EGCBaseClientMsg.kEMsgGCPingResponse;

    public const uint SoCacheSubscribed = (uint)ESOMsg.kESOMsgCacheSubscribed;
    public const uint SoCacheUnsubscribed = (uint)ESOMsg.kESOMsgCacheUnsubscribed;
    public const uint SoCreate = (uint)ESOMsg.kESOMsgCreate;
    public const uint SoUpdate = (uint)ESOMsg.kESOMsgUpdate;
    public const uint SoDestroy = (uint)ESOMsg.kESOMsgDestroy;
    public const uint SoUpdateMultiple = (uint)ESOMsg.kESOMsgUpdateMultiple;
}
