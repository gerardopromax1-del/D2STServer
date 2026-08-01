using D2ST.GameCoordinator.Handlers;
using D2ST.Protocol;
using Microsoft.Extensions.DependencyInjection;

namespace D2ST.GameCoordinator;

public static class GameCoordinatorServiceCollectionExtensions
{
    public static IServiceCollection AddGameCoordinator(this IServiceCollection services)
    {
        services.AddSingleton<IGcProtoCodec, GcProtoCodec>();
        services.AddSingleton<IGcMessageHandler, ClientHelloHandler>();
        services.AddSingleton<GcRouter>();
        services.AddSingleton<GameCoordinatorService>();
        return services;
    }
}
