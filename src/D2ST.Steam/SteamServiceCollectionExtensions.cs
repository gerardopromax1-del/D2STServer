using Microsoft.Extensions.DependencyInjection;

namespace D2ST.Steam;

public static class SteamServiceCollectionExtensions
{
    public static IServiceCollection AddSteamServices(this IServiceCollection services)
    {
        services.AddSingleton<ISessionStore, SessionStore>();
        services.AddScoped<ISteamAuthService, SteamAuthService>();
        return services;
    }
}
