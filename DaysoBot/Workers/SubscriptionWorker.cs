using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using DaysoBot.Data;
using DaysoBot.Models;

namespace DaysoBot.Workers;

public class SubscriptionWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ITelegramBotClient _bot;
    private const long AdminId = 8005080354;

    public SubscriptionWorker(IServiceProvider services, ITelegramBotClient bot)
    {
        _services = services;
        _bot = bot;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Console.WriteLine("⏰ SubscriptionWorker ishga tushdi — har soatda tekshiradi.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckSubscriptionsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SubscriptionWorker XATO]: {ex.Message}");
            }

            // Har 1 soatda bir marta tekshiradi
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task CheckSubscriptionsAsync(CancellationToken token)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        DateTime now = DateTime.UtcNow;

        // ----------------------------------------------------------------
        // 1. MUDDATI TUGAGANLARNI CHIQARISH
        // ----------------------------------------------------------------
        var expired = await db.Users
            .Where(u => u.IsVip
                        && u.VipExpiresAt.HasValue
                        && u.VipExpiresAt.Value <= now)
            .ToListAsync(token);

        foreach (var user in expired)
        {
            user.IsVip = false;

            // Obunani ham Expired deb belgilaymiz
            var activeSub = await db.Subscriptions
                .Where(s => s.UserId == user.Id && s.Status == SubscriptionStatus.Active)
                .FirstOrDefaultAsync(token);

            if (activeSub != null)
                activeSub.Status = SubscriptionStatus.Expired;

            Console.WriteLine($"[Worker] VIP tugadi: {user.FullName} ({user.Id})");

            try
            {
                await _bot.SendMessage(
                    user.Id,
                    "⏰ <b>VIP obuna muddati tugadi.</b>\n\n" +
                    "Afsuski, VIP obunangiz tugadi va siz VIP kanaldan chiqarildingiz.\n\n" +
                    "♻️ Obunani yangilash uchun '⭐️ VIP Obunalar' bo'limiga o'ting.",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                    cancellationToken: token);
            }
            catch { /* Foydalanuvchi botni bloklagan bo'lishi mumkin */ }
        }

        // ----------------------------------------------------------------
        // 2. 24 SOAT QOLGANDA ESLATMA
        // ----------------------------------------------------------------
        var expiringSoon = await db.Users
            .Where(u => u.IsVip
                        && u.VipExpiresAt.HasValue
                        && u.VipExpiresAt.Value > now
                        && u.VipExpiresAt.Value <= now.AddHours(25)
                        && u.VipExpiresAt.Value > now.AddHours(23))
            .ToListAsync(token);

        foreach (var user in expiringSoon)
        {
            Console.WriteLine($"[Worker] Eslatma yuborildi: {user.FullName}");

            try
            {
                await _bot.SendMessage(
                    user.Id,
                    $"⚠️ <b>VIP obuna eslatmasi!</b>\n\n" +
                    $"Sizning VIP obunangiz <b>24 soatdan kamroq vaqtda</b> tugaydi.\n" +
                    $"📅 Tugash vaqti: {user.VipExpiresAt:dd.MM.yyyy HH:mm} UTC\n\n" +
                    "Uzluksiz foydalanish uchun hoziroq yangilang:\n" +
                    "👉 '⭐️ VIP Obunalar' bo'limiga o'ting.",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                    cancellationToken: token);
            }
            catch { }
        }

        if (expired.Any() || expiringSoon.Any())
        {
            await db.SaveChangesAsync(token);

            // Adminga kun oxirida hisobot
            if (expired.Any())
            {
                await _bot.SendMessage(
                    AdminId,
                    $"📊 <b>Avtomatik hisobot</b>\n\n" +
                    $"⏰ Bugun VIP tugaganlar: <b>{expired.Count} ta</b>\n" +
                    $"⚠️ Ertaga tugaydiganlar: <b>{expiringSoon.Count} ta</b>",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                    cancellationToken: token);
            }
        }
    }
}