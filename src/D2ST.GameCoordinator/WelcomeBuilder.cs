using D2ST.Protocol.Dota;

namespace D2ST.GameCoordinator;

/// <summary>
/// Builds the CMsgClientWelcome payload, including the Shared Object caches the
/// client subscribes to at logon. Dota only unlocks GC-backed UI once it has an
/// account cache (service 0) and an econ cache (service 1) owned by its own
/// Steam id, so both are always published even when they are still empty.
/// </summary>
public static class WelcomeBuilder
{
    public static CMsgClientWelcome Build(GcContext context)
    {
        var profile = context.Profile;
        var socacheFileVersion = (uint)profile.SocacheFileVersion;

        var welcome = new CMsgClientWelcome
        {
            Version = (uint)context.ClientVersion,
            GcSocacheFileVersion = socacheFileVersion,
            GameData = context.Codec.Encode(new CMsgDOTAWelcome
            {
                GcSocacheFileVersion = socacheFileVersion,
                Allow3rdPartyMatchHistory = true
            })
        };

        welcome.OutofdateSubscribedCaches.Add(GameCache(context, socacheFileVersion));
        welcome.OutofdateSubscribedCaches.Add(EconCache(context, socacheFileVersion));
        return welcome;
    }

    private static CMsgSOCacheSubscribed GameCache(GcContext context, uint version)
    {
        var cache = Cache(context, version, DotaSoCache.ServiceGame, DotaSoCache.ServiceEcon);

        cache.Objects.Add(SubscribedType(
            DotaSoCache.TypeDotaGameAccountClient,
            context.Codec.Encode(new CSODOTAGameAccountClient { AccountId = context.AccountId })));

        // Dota Plus shipped in 2018; older builds have no 2012 cache bucket.
        if (context.Profile.IncludeDotaPlus)
        {
            cache.Objects.Add(SubscribedType(
                DotaSoCache.TypeDotaGameAccountPlus,
                context.Codec.Encode(new CSODOTAGameAccountPlus { AccountId = context.AccountId })));
        }

        return cache;
    }

    private static CMsgSOCacheSubscribed EconCache(GcContext context, uint version)
    {
        var cache = Cache(context, version, DotaSoCache.ServiceEcon, DotaSoCache.ServiceGame);

        cache.Objects.Add(SubscribedType(
            DotaSoCache.TypeEconGameAccountClient,
            context.Codec.Encode(new CSOEconGameAccountClient { EligibleForOnlinePlay = true })));

        // Empty inventory bucket: the client still expects the type to exist.
        cache.Objects.Add(new CMsgSOCacheSubscribed.SubscribedType { TypeId = DotaSoCache.TypeEconItem });
        return cache;
    }

    private static CMsgSOCacheSubscribed Cache(GcContext context, uint version, uint serviceId, uint peerServiceId) =>
        new()
        {
            Version = version,
            SyncVersion = 1,
            ServiceId = serviceId,
            ServiceLists = new[] { peerServiceId },
            OwnerSoid = new CMsgSOIDOwner
            {
                Type = DotaSoCache.OwnerTypeSteamId,
                Id = context.SteamId
            }
        };

    private static CMsgSOCacheSubscribed.SubscribedType SubscribedType(int typeId, byte[] objectData)
    {
        var subscribed = new CMsgSOCacheSubscribed.SubscribedType { TypeId = typeId };
        subscribed.ObjectDatas.Add(objectData);
        return subscribed;
    }
}
