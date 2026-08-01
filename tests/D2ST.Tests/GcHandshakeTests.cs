using D2ST.Core.GameCoordinator;
using D2ST.GameCoordinator;
using D2ST.GameCoordinator.Handlers;
using D2ST.Protocol;
using D2ST.Protocol.Dota;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D2ST.Tests;

public sealed class GcHandshakeTests
{
    private static (GameCoordinatorService Gc, IGcProtoCodec Codec) BuildService()
    {
        var codec = new GcProtoCodec();
        var router = new GcRouter(new IGcMessageHandler[] { new ClientHelloHandler() }, NullLogger<GcRouter>.Instance);
        return (new GameCoordinatorService(router), codec);
    }

    private static GcContext Context(IGcProtoCodec codec, int clientVersion) => new()
    {
        AccountId = 1,
        SteamId = 76561197960265729,
        ClientVersion = clientVersion,
        Codec = codec
    };

    [Fact]
    public void ClientHelloProducesThreePacketWelcome()
    {
        var (gc, codec) = BuildService();
        var body = codec.Encode(new CMsgClientHello { Version = 3756 });

        var responses = gc.Exchange(Context(codec, 3756), new GcMessage(GcMsg.ClientHello, body, SourceJobId: 42));

        Assert.Equal(3, responses.Count);
        Assert.Equal(GcMsg.ClientConnectionStatus, responses[0].MessageType);
        Assert.Equal(GcMsg.ClientWelcome, responses[1].MessageType);
        Assert.Equal(GcMsg.ClientConnectionStatus, responses[2].MessageType);
        Assert.Equal(42UL, responses[1].TargetJobId);

        Assert.Equal(
            GCConnectionStatus.GCConnectionStatusNOSESSIONINLOGONQUEUE,
            codec.Decode<CMsgConnectionStatus>(responses[0].Body).Status);
        Assert.Equal(
            GCConnectionStatus.GCConnectionStatusHAVESESSION,
            codec.Decode<CMsgConnectionStatus>(responses[2].Body).Status);

        var welcome = codec.Decode<CMsgClientWelcome>(responses[1].Body);
        Assert.Equal(3756U, welcome.Version);
        Assert.Equal(20U, welcome.GcSocacheFileVersion);
        Assert.Equal(20U, codec.Decode<CMsgDOTAWelcome>(welcome.GameData).GcSocacheFileVersion);
    }

    [Fact]
    public void WelcomeCarriesAccountAndEconSoCaches()
    {
        var (gc, codec) = BuildService();
        var body = codec.Encode(new CMsgClientHello { Version = 3756 });

        var responses = gc.Exchange(Context(codec, 3756), new GcMessage(GcMsg.ClientHello, body));
        var welcome = codec.Decode<CMsgClientWelcome>(responses[1].Body);

        var game = welcome.OutofdateSubscribedCaches.Single(cache => cache.ServiceId == DotaSoCache.ServiceGame);
        var econ = welcome.OutofdateSubscribedCaches.Single(cache => cache.ServiceId == DotaSoCache.ServiceEcon);

        // Both caches must be owned by the player's Steam id and point at each
        // other's service, or the client ignores them.
        foreach (var cache in new[] { game, econ })
        {
            Assert.Equal((uint)DotaSoCache.OwnerTypeSteamId, cache.OwnerSoid.Type);
            Assert.Equal(76561197960265729UL, cache.OwnerSoid.Id);
            Assert.Equal(20UL, cache.Version);
            Assert.Equal(1UL, cache.SyncVersion);
        }

        Assert.Equal(new[] { DotaSoCache.ServiceEcon }, game.ServiceLists);
        Assert.Equal(new[] { DotaSoCache.ServiceGame }, econ.ServiceLists);

        var account = game.Objects.Single(o => o.TypeId == DotaSoCache.TypeDotaGameAccountClient);
        Assert.Equal(1U, codec.Decode<CSODOTAGameAccountClient>(account.ObjectDatas.Single()).AccountId);

        var plus = game.Objects.Single(o => o.TypeId == DotaSoCache.TypeDotaGameAccountPlus);
        Assert.Equal(1U, codec.Decode<CSODOTAGameAccountPlus>(plus.ObjectDatas.Single()).AccountId);

        Assert.Contains(econ.Objects, o => o.TypeId == DotaSoCache.TypeEconGameAccountClient);
        Assert.Contains(econ.Objects, o => o.TypeId == DotaSoCache.TypeEconItem);
    }

    [Fact]
    public void UnknownMessageProducesNoResponse()
    {
        var (gc, codec) = BuildService();
        var responses = gc.Exchange(Context(codec, 3756), new GcMessage(9999, Array.Empty<byte>()));
        Assert.Empty(responses);
    }
}
