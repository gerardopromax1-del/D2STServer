using D2ST.Steam.Events;
using D2ST.Steam.Presence;
using D2ST.Steam.Social;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D2ST.Steam;

public static class SteamServiceCollectionExtensions
{
    public static IServiceCollection AddSteamServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SteamOptions>(configuration.GetSection(SteamOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ISessionStore, SessionStore>();
        services.AddSingleton<IPresenceTracker, PresenceTracker>();
        services.AddSingleton<IEventStream, EventStream>();
        services.AddScoped<ISteamAuthService, SteamAuthService>();
        services.AddScoped<FriendGraph>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<IFriendService, FriendService>();
        services.AddScoped<SocialEventPublisher>();
        services.AddHostedService<PresenceSweepService>();
        return services;
    }
}
