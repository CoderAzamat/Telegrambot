namespace DaysoBot.Models;

public enum UserStep
{
    New,
    EnteringName,
    EnteringPhone,
    Active,
    EnteringTopUpAmount,
    WaitingForPaymentScreenshot,
    Banned,

    // Admin steplari
    AdminSearchingUser,
    AdminBroadcasting,
    AdminEnteringCardNumber,
    AdminEnteringCardOwner,
    AdminEnteringSupportUsername,
    AdminEnteringWelcomeMessage,
    AdminEnteringMinPayment
}

public class User
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public decimal Balance { get; set; } = 0;
    public bool IsVip { get; set; } = false;
    public DateTime? VipExpiresAt { get; set; }
    public UserStep Step { get; set; } = UserStep.New;
    public decimal TempTopUpAmount { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
    public int TempPlanId { get; set; } = 0;
}