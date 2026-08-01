using System.Security.Cryptography;
using D2ST.Core.Accounts;
using D2ST.Core.Steam;
using D2ST.Persistence;
using Microsoft.EntityFrameworkCore;

namespace D2ST.Steam;

/// <summary>
/// Password auth backed by the accounts table. Passwords are stored as salted
/// PBKDF2 hashes (never plaintext). Unknown usernames are registered on first
/// login, which is the usual flow for a private/LAN emulator.
/// </summary>
public sealed class SteamAuthService : ISteamAuthService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    private readonly D2stDbContext _db;
    private readonly ISessionStore _sessions;

    public SteamAuthService(D2stDbContext db, ISessionStore sessions)
    {
        _db = db;
        _sessions = sessions;
    }

    public async Task<SteamSession?> LoginAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var account = await _db.Accounts
            .SingleOrDefaultAsync(entity => entity.Username == username, cancellationToken);

        if (account is null)
        {
            account = await RegisterAsync(username, password, cancellationToken);
        }
        else if (!Verify(password, account.PasswordSalt, account.PasswordHash))
        {
            return null;
        }

        return IssueSession(account, appId: 0, personaName: account.Username);
    }

    public async Task<SteamSession> CreateShimSessionAsync(
        ulong steamId,
        uint accountId,
        string? personaName,
        uint appId,
        CancellationToken cancellationToken = default)
    {
        var resolvedAccountId = accountId != 0
            ? accountId
            : steamId != 0
                ? SteamAccount.AccountIdFromSteamId(steamId)
                : 0;

        var account = resolvedAccountId != 0
            ? await _db.Accounts.SingleOrDefaultAsync(entity => entity.AccountId == resolvedAccountId, cancellationToken)
            : null;

        account ??= await RegisterAsync(
            await AvailableUsernameAsync(resolvedAccountId, personaName, cancellationToken),
            RandomPassword(),
            cancellationToken,
            resolvedAccountId);

        return IssueSession(account, appId, personaName);
    }

    private SteamSession IssueSession(AccountEntity account, uint appId, string? personaName)
    {
        var session = new SteamSession
        {
            Account = new SteamAccount(SteamAccount.SteamIdFromAccountId(account.AccountId), account.Username),
            Token = GenerateToken(),
            RefreshToken = GenerateToken(),
            IssuedAt = DateTimeOffset.UtcNow,
            AppId = appId,
            PersonaName = string.IsNullOrWhiteSpace(personaName) ? account.Username : personaName
        };

        _sessions.Add(session);
        return session;
    }

    private async Task<AccountEntity> RegisterAsync(
        string username,
        string password,
        CancellationToken cancellationToken,
        uint accountId = 0)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var account = new AccountEntity
        {
            AccountId = accountId != 0 ? accountId : await NextAccountIdAsync(cancellationToken),
            Username = username,
            PasswordSalt = salt,
            PasswordHash = Hash(password, salt),
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.Accounts.Add(account);
        await _db.SaveChangesAsync(cancellationToken);
        return account;
    }

    private async Task<uint> NextAccountIdAsync(CancellationToken cancellationToken)
    {
        var hasAny = await _db.Accounts.AnyAsync(cancellationToken);
        if (!hasAny)
        {
            return 1;
        }

        var max = await _db.Accounts.MaxAsync(account => account.AccountId, cancellationToken);
        return max + 1;
    }

    private async Task<string> AvailableUsernameAsync(
        uint accountId,
        string? personaName,
        CancellationToken cancellationToken)
    {
        var fallback = $"account{accountId}";
        if (string.IsNullOrWhiteSpace(personaName))
        {
            return fallback;
        }

        var taken = await _db.Accounts.AnyAsync(entity => entity.Username == personaName, cancellationToken);
        return taken ? fallback : personaName;
    }

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

    private static bool Verify(string password, byte[] salt, byte[] expected) =>
        CryptographicOperations.FixedTimeEquals(Hash(password, salt), expected);

    private static string GenerateToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Shim accounts have no password: store an unguessable one so the row can
    /// never be claimed through the password endpoint.
    /// </summary>
    private static string RandomPassword() => GenerateToken();
}
