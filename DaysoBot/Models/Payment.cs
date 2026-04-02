namespace DaysoBot.Models;

public enum PaymentStatus
{
    Pending,
    Approved,
    Rejected
}

public enum PaymentMethod
{
    Screenshot,
    Click,
    Payme
}

public class Payment
{
    public int Id { get; set; }
    public long UserId { get; set; }
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public PaymentMethod Method { get; set; } = PaymentMethod.Screenshot;
    public string? ScreenshotFileId { get; set; }
    public string? AdminComment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }

    public User User { get; set; } = null!;
}