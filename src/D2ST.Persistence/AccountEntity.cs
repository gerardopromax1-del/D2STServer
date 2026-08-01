using System.ComponentModel.DataAnnotations;

namespace D2ST.Persistence;

/// <summary>Persisted player account. AccountId is the 32-bit Steam account id.</summary>
public sealed class AccountEntity
{
    [Key]
    public uint AccountId { get; set; }

    [MaxLength(64)]
    public required string Username { get; set; }

    public required byte[] PasswordHash { get; set; }

    public required byte[] PasswordSalt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
