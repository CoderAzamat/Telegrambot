namespace DaysoBot.Models;

public enum SubscriptionStatus
{
    Active,
    Expired,
    Cancelled
}

public class Subscription
{
    public int Id { get; set; }
    public long UserId { get; set; }
    public int PlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public string? InviteLinkUsed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public SubscriptionPlan Plan { get; set; } = null!;
}