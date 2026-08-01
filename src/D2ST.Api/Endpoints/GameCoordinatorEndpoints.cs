using D2ST.Api.Contracts;
using D2ST.Core.Accounts;
using D2ST.Core.GameCoordinator;
using D2ST.Core.Steam;
using D2ST.GameCoordinator;
using D2ST.Protocol;
using D2ST.Protocol.Dota;
using D2ST.Steam;

namespace D2ST.Api.Endpoints;

public static class GameCoordinatorEndpoints
{
    private static readonly GcExchangeResponse EmptyExchange = new(false, Array.Empty<GcMessageDto>());

    public static IEndpointRouteBuilder MapGameCoordinatorEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/gamecoordinator/exchange", (
            GcExchangeRequest request,
            HttpContext http,
            ISessionStore sessions,
            GameCoordinatorService gc,
            IGcProtoCodec codec) =>
        {
            var session = http.Authenticate(sessions);
            if (session is null)
            {
                return Results.Unauthorized();
            }

            if (!IsDota(request.AppId))
            {
                return Results.Ok(EmptyExchange);
            }

            var context = ContextFor(session, request.SteamId, codec);
            var message = new GcMessage(
                request.MessageType,
                DecodeBody(request.BodyBase64),
                SourceJobId: JobId(request.SourceJobId));

            var responses = gc.Exchange(context, message);
            session.ClientVersion = context.ClientVersion;

            return Results.Ok(new GcExchangeResponse(
                gc.CanHandle(request.MessageType),
                responses.Select(ToDto).ToList()));
        });

        app.MapPost("/api/gamecoordinator/poll", (
            GcPollRequest request,
            HttpContext http,
            ISessionStore sessions,
            GameCoordinatorService gc) =>
        {
            var session = http.Authenticate(sessions);
            if (session is null)
            {
                return Results.Unauthorized();
            }

            if (!IsDota(request.AppId))
            {
                return Results.Ok(EmptyExchange);
            }

            var responses = gc.Poll(AccountIdFor(session, request.SteamId));
            return Results.Ok(new GcExchangeResponse(true, responses.Select(ToDto).ToList()));
        });

        return app;
    }

    private static GcContext ContextFor(SteamSession session, ulong steamId, IGcProtoCodec codec) => new()
    {
        AccountId = AccountIdFor(session, steamId),
        SteamId = steamId != 0 ? steamId : session.Account.SteamId,
        ClientVersion = session.ClientVersion,
        Codec = codec
    };

    // A game server logs on under its own Steam id while reusing the client's
    // session, so trust the id on the request when it carries one.
    private static uint AccountIdFor(SteamSession session, ulong steamId) =>
        steamId != 0 ? SteamAccount.AccountIdFromSteamId(steamId) : session.Account.AccountId;

    private static bool IsDota(uint appId) => appId is 0 or DotaApp.AppId;

    private static byte[] DecodeBody(string? bodyBase64) =>
        string.IsNullOrEmpty(bodyBase64) ? Array.Empty<byte>() : Convert.FromBase64String(bodyBase64);

    // The shim uses ulong.MaxValue as "no job id".
    private static ulong? JobId(ulong jobId) => jobId == ulong.MaxValue ? null : jobId;

    private static GcMessageDto ToDto(GcMessage message) => new(
        DotaApp.AppId,
        message.MessageType,
        Convert.ToBase64String(message.Body),
        message.TargetJobId,
        Protobuf: true);
}
