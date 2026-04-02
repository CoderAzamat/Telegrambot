namespace DaysoBot.Models;

public class BotSettings
{
    public int Id { get; set; }
    public string WelcomeMessage { get; set; } =
        "Assalomu alaykum! DAYSO FX rasmiy botiga xush kelibsiz.";
    public string CardNumber { get; set; } = string.Empty;
    public string CardOwner { get; set; } = string.Empty;
    public string SupportUsername { get; set; } = string.Empty;
    public string ClickDeepLinkTemplate { get; set; } = string.Empty;
    public string PaymeDeepLinkTemplate { get; set; } = string.Empty;
    public decimal MinTopUpAmount { get; set; } = 10000;
}