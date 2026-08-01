using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using D2ST.Core.Social;
using D2ST.Core.Steam;
using D2ST.Protocol.Dota;
using Xunit;

namespace D2ST.Tests;

/// <summary>
/// Covers the identity surface the shim drives: self/other lookups, the friend
/// list, rich presence, avatars and the long-polled event stream.
/// </summary>
public sealed class SteamIdentityTests : IClassFixture<D2stTestServer>
{
    private const ulong Neo = 76561197960265741UL;
    private const ulong Trinity = 76561197960265742UL;
    private const ulong Morpheus = 76561197960265743UL;
    private const ulong Switch = 76561197960265744UL;
    private const ulong Cypher = 76561197960265745UL;
    private const ulong Tank = 76561197960265746UL;
    private const ulong Dozer = 76561197960265747UL;

    private readonly D2stTestServer _server;

    public SteamIdentityTests(D2stTestServer server)
    {
        _server = server;
    }

    [Fact]
    public async Task UsersMeRequiresBearerToken()
    {
        using var client = _server.CreateClient();

        var response = await client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UsersMeReturnsOnlineIdentity()
    {
        using var client = await ClientFor(Neo, "neo");

        var me = await ReadObject(client, "/api/users/me");

        Assert.Equal(Neo, (ulong)me["SteamId"]!);
        Assert.Equal("neo", (string?)me["PersonaName"]);
        Assert.Equal(DotaApp.AppId, (uint)me["AppId"]!);
        Assert.Equal(1, (int)me["PersonaState"]!);
    }

    [Fact]
    public async Task PersonaUpdateRenamesTheAccount()
    {
        using var client = await ClientFor(Trinity, "trinity");

        var patched = await client.PatchAsJsonAsync("/api/users/me/persona", new { PersonaName = "t" });
        patched.EnsureSuccessStatusCode();

        var me = await ReadObject(client, "/api/users/me");
        Assert.Equal("t", (string?)me["PersonaName"]);
    }

    [Fact]
    public async Task FriendRequestBecomesMutualFriendshipOnAccept()
    {
        using var inviter = await ClientFor(Morpheus, "morpheus");
        using var invitee = await ClientFor(Switch, "switch");

        var requested = await inviter.PostAsJsonAsync("/api/friends/request", new { SteamId = Switch, Identifier = (string?)null });
        requested.EnsureSuccessStatusCode();

        var pending = await ReadObject(invitee, $"/api/users/{Morpheus}");
        Assert.Equal((int)FriendRelationship.RequestRecipient, (int)pending["FriendRelationship"]!);
        Assert.False((bool)pending["HasFriend"]!);

        var accepted = await invitee.PostAsync($"/api/friends/{Morpheus}/accept", content: null);
        accepted.EnsureSuccessStatusCode();

        var friends = await ReadArray(inviter, "/api/friends");
        var friend = Assert.Single(friends);
        Assert.Equal(Switch, (ulong)friend!["SteamId"]!);
        Assert.True((bool)friend["HasFriend"]!);
        Assert.Equal((int)FriendRelationship.Friend, (int)friend["FriendRelationship"]!);

        var mirrored = await ReadArray(invitee, "/api/friends");
        Assert.Equal(Morpheus, (ulong)Assert.Single(mirrored)!["SteamId"]!);
    }

    [Fact]
    public async Task RemovingAFriendClearsBothSides()
    {
        using var left = await ClientFor(Cypher, "cypher");
        using var right = await ClientFor(Tank, "tank");
        await Befriend(left, right, Cypher, Tank);

        var removed = await left.PostAsync($"/api/friends/{Tank}/remove", content: null);
        removed.EnsureSuccessStatusCode();

        Assert.Empty(await ReadArray(left, "/api/friends"));
        Assert.Empty(await ReadArray(right, "/api/friends"));
    }

    [Fact]
    public async Task RichPresenceIsVisibleToFriendsAndClearedWhenOffline()
    {
        using var player = await ClientFor(Dozer, "dozer");
        using var friend = await ClientFor(76561197960265748UL, "apoc");
        await Befriend(player, friend, Dozer, 76561197960265748UL);

        var published = await player.PutAsJsonAsync("/api/presence", new { Key = "status", Value = "In match" });
        published.EnsureSuccessStatusCode();

        var seen = await ReadObject(friend, $"/api/users/{Dozer}");
        Assert.Equal("In match", (string?)seen["RichPresence"]!["status"]);
        Assert.Equal(DotaApp.AppId, (uint)seen["AppId"]!);

        var offline = await player.PostAsync("/api/presence/offline", content: null);
        offline.EnsureSuccessStatusCode();

        // Offline players must advertise nothing: the client reads a non-zero
        // AppId as "currently playing".
        var afterLogoff = await ReadObject(friend, $"/api/users/{Dozer}");
        Assert.Equal(0, (int)afterLogoff["PersonaState"]!);
        Assert.Equal(0U, (uint)afterLogoff["AppId"]!);
        Assert.Empty(afterLogoff["RichPresence"]!.AsObject());
    }

    [Fact]
    public async Task EventStreamDeliversFriendRequestToTheInvitee()
    {
        using var inviter = await ClientFor(76561197960265751UL, "mouse");
        using var invitee = await ClientFor(76561197960265752UL, "choi");

        var requested = await inviter.PostAsJsonAsync(
            "/api/friends/request",
            new { SteamId = 76561197960265752UL, Identifier = (string?)null });
        requested.EnsureSuccessStatusCode();

        var envelope = await ReadObject(invitee, "/api/events?since=0&waitMs=1000");
        var events = envelope["Events"]!.AsArray();
        var received = Assert.Single(events, node => (string?)node!["Type"] == "friend_request_received");

        Assert.Equal(76561197960265751UL, (ulong)received!["SteamId"]!);
        Assert.Equal("mouse", (string?)received["PersonaName"]);
        Assert.Equal((int)FriendRelationship.RequestRecipient, (int)received["FriendRelationship"]!);
        Assert.Equal((int)PersonaChange.Relationship, (int)received["ChangeFlags"]!);
        Assert.NotEqual("0", (string?)envelope["Cursor"]);
    }

    [Fact]
    public async Task EventStreamResumesFromTheCursor()
    {
        using var client = await ClientFor(76561197960265753UL, "rhineheart");

        var first = await ReadObject(client, "/api/events?since=0&waitMs=0");
        var cursor = (string?)first["Cursor"];

        var replay = await ReadObject(client, $"/api/events?since={cursor}&waitMs=0");

        Assert.Empty(replay["Events"]!.AsArray());
        Assert.Equal(cursor, (string?)replay["Cursor"]);
    }

    [Fact]
    public async Task AvatarRoundTripsAndReportsIdentity()
    {
        const ulong steamId = 76561197960265754UL;
        using var client = await ClientFor(steamId, "seraph");

        var placeholder = await client.GetAsync($"/api/users/{steamId}/avatar");
        placeholder.EnsureSuccessStatusCode();
        Assert.Equal("true", Assert.Single(placeholder.Headers.GetValues("X-SKYNET-Avatar-Default")));

        var content = new byte[] { 1, 2, 3, 4, 5 };
        var uploaded = await client.PutAsJsonAsync(
            "/api/users/me/avatar",
            new { ContentBase64 = Convert.ToBase64String(content) });
        uploaded.EnsureSuccessStatusCode();

        var stored = await client.GetAsync($"/api/users/{steamId}/avatar");
        stored.EnsureSuccessStatusCode();
        Assert.Equal("image/png", stored.Content.Headers.ContentType?.MediaType);
        Assert.Equal(steamId.ToString(), Assert.Single(stored.Headers.GetValues("X-SKYNET-Avatar-SteamId")));
        Assert.Equal("false", Assert.Single(stored.Headers.GetValues("X-SKYNET-Avatar-Default")));
        Assert.Equal(content, await stored.Content.ReadAsByteArrayAsync());
    }

    private async Task<HttpClient> ClientFor(ulong steamId, string personaName)
    {
        var client = _server.CreateClient();
        var token = await D2stTestServer.LogonAsync(client, steamId, personaName);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task Befriend(HttpClient inviter, HttpClient invitee, ulong inviterSteamId, ulong inviteeSteamId)
    {
        var requested = await inviter.PostAsJsonAsync(
            "/api/friends/request",
            new { SteamId = inviteeSteamId, Identifier = (string?)null });
        requested.EnsureSuccessStatusCode();

        var accepted = await invitee.PostAsync($"/api/friends/{inviterSteamId}/accept", content: null);
        accepted.EnsureSuccessStatusCode();
    }

    private static async Task<JsonObject> ReadObject(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
    }

    private static async Task<JsonArray> ReadArray(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray();
    }
}
