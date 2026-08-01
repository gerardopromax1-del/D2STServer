using D2ST.Api;
using D2ST.Api.Contracts;
using D2ST.Core.Accounts;
using D2ST.Core.GameCoordinator;
using D2ST.Core.Steam;
using D2ST.GameCoordinator;
using D2ST.Persistence;
using D2ST.Protocol;
using D2ST.Protocol.Dota;
using D2ST.Steam;
using Microsoft.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("D2st") ?? "Data Source=Data/d2st.db";
EnsureSqliteDirectory(connectionString);

builder.Services.AddD2stPersistence(connectionString);
builder.Services.AddSteamServices();
builder.Services.AddGameCoordinator();

// The shim serializes/deserializes with PascalCase member names, so keep the
// property names verbatim instead of camel-casing them.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

var app = builder.Build();

// Scaffold-stage schema bootstrap. Replace with EF Core migrations before any
// data needs to survive a schema change.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<D2stDbContext>();
    db.Database.EnsureCreated();
}

app.MapGet("/api/version", () => Results.Ok(new VersionResponse(AppVersion.Current)));

app.MapPost("/api/auth/login", async (LoginRequest request, ISteamAuthService auth, CancellationToken ct) =>
{
    var session = await auth.LoginAsync(request.Username, request.Password, ct);
    if (session is null)
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new LoginResponse(session.Account.SteamId, session.Account.AccountId, session.Token));
});

app.MapPost("/api/auth/steam/session", async (
    SteamSessionRequest request,
    ISteamAuthService auth,
    CancellationToken ct) =>
{
    var session = await auth.CreateShimSessionAsync(
        request.SteamId,
        request.AccountId,
        request.PersonaName,
        request.AppId,
        ct);

    return Results.Ok(new SteamSessionResponse(
        session.Token,
        session.RefreshToken,
        new ApiUser(
            session.Account.AccountId,
            session.Account.SteamId,
            session.PersonaName ?? session.Account.Username,
            session.AppId)));
});

app.MapPost("/api/gamecoordinator/exchange", (
    GcExchangeRequest request,
    HttpContext http,
    ISessionStore sessions,
    GameCoordinatorService gc,
    IGcProtoCodec codec) =>
{
    var session = Authenticate(http, sessions);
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
    var session = Authenticate(http, sessions);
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

app.Run();

static SteamSession? Authenticate(HttpContext http, ISessionStore sessions)
{
    const string scheme = "Bearer ";
    var header = http.Request.Headers[HeaderNames.Authorization].ToString();
    if (!header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
    {
        return null;
    }

    return sessions.Find(header[scheme.Length..].Trim());
}

static GcContext ContextFor(SteamSession session, ulong steamId, IGcProtoCodec codec) => new()
{
    AccountId = AccountIdFor(session, steamId),
    SteamId = steamId != 0 ? steamId : session.Account.SteamId,
    ClientVersion = session.ClientVersion,
    Codec = codec
};

// A game server logs on under its own Steam id while reusing the client's
// session, so trust the id on the request when it carries one.
static uint AccountIdFor(SteamSession session, ulong steamId) =>
    steamId != 0 ? SteamAccount.AccountIdFromSteamId(steamId) : session.Account.AccountId;

static bool IsDota(uint appId) => appId is 0 or DotaApp.AppId;

static byte[] DecodeBody(string? bodyBase64) =>
    string.IsNullOrEmpty(bodyBase64) ? Array.Empty<byte>() : Convert.FromBase64String(bodyBase64);

// The shim uses ulong.MaxValue as "no job id".
static ulong? JobId(ulong jobId) => jobId == ulong.MaxValue ? null : jobId;

static GcMessageDto ToDto(GcMessage message) => new(
    DotaApp.AppId,
    message.MessageType,
    Convert.ToBase64String(message.Body),
    message.TargetJobId,
    Protobuf: true);

static void EnsureSqliteDirectory(string connectionString)
{
    var dataSource = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource;
    var directory = Path.GetDirectoryName(dataSource);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

// Exposed so WebApplicationFactory-based tests can reference the entry point.
public partial class Program
{
    private static readonly GcExchangeResponse EmptyExchange = new(false, Array.Empty<GcMessageDto>());
}
