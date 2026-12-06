namespace gestaotcc.Domain.Entities;

public class BrowserSessionEntity
{
    public string TokenHash { get; set; } = string.Empty;
    public long UserId { get; set; }
    public string AccountStamp { get; set; } = string.Empty;
    public DateTimeOffset IdleUntil { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
