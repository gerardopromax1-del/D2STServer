using D2ST.Core.GameCoordinator;
using D2ST.Protocol.Dota;

namespace D2ST.GameCoordinator.Handlers;

/// <summary>
/// Answers GCClientHello with the three-packet welcome sequence Dota expects:
/// out-of-logon-queue status, the welcome payload (version, game data and the
/// subscribed SO caches), then a have-session status.
/// </summary>
public sealed class ClientHelloHandler : IGcMessageHandler
{
    public uint MessageType => GcMsg.ClientHello;

    public IReadOnlyList<GcMessage> Handle(GcContext context, GcMessage request)
    {
        var hello = context.Codec.Decode<CMsgClientHello>(request.Body);
        if (hello.Version != 0)
        {
            context.ClientVersion = (int)hello.Version;
        }

        var connecting = context.Codec.Encode(new CMsgConnectionStatus
        {
            Status = GCConnectionStatus.GCConnectionStatusNOSESSIONINLOGONQUEUE
        });

        var welcome = context.Codec.Encode(WelcomeBuilder.Build(context));

        var connected = context.Codec.Encode(new CMsgConnectionStatus
        {
            Status = GCConnectionStatus.GCConnectionStatusHAVESESSION
        });

        return new[]
        {
            new GcMessage(GcMsg.ClientConnectionStatus, connecting),
            new GcMessage(GcMsg.ClientWelcome, welcome, TargetJobId: request.SourceJobId),
            new GcMessage(GcMsg.ClientConnectionStatus, connected)
        };
    }
}
