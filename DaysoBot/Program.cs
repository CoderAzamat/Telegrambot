using DaysoBot.Data;
using DaysoBot.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace DaysoBot;

public class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("⏳ DAYSO FX Bot ishga tushmoqda...");

        var host = Host.CreateDefaultBuilder(args)
            .ConfigureAppConfiguration((context, config) =>
            {
                config.AddJsonFile("appsettings.json",
                    optional: false, reloadOnChange: true);
            })
            .ConfigureServices((context, services) =>
            {
                var connectionString = context.Configuration
                    .GetConnectionString("DefaultConnection");

                services.AddDbContext<AppDbContext>(options =>
                    options.UseNpgsql(connectionString));

                var botToken = context.Configuration["BotSettings:Token"];
                services.AddSingleton<ITelegramBotClient>(
                    new TelegramBotClient(botToken!));

                // Bot xabarlarini qabul qiluvchi worker
                services.AddHostedService<BotWorker>();

                // Obunalarni avtomatik tekshiruvchi worker
                services.AddHostedService<SubscriptionWorker>();
            })
            .Build();

        await ApplyMigrationsAsync(host);

        Console.WriteLine("✅ Tizim 100% tayyor!");
        Console.WriteLine("🤖 Bot ishlamoqda. To'xtatish: Ctrl + C\n");

        await host.RunAsync();
    }

    private static async Task ApplyMigrationsAsync(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Console.WriteLine("⏳ Ma'lumotlar bazasi tekshirilmoqda...");
        await db.Database.MigrateAsync();
        Console.WriteLine("✅ Baza ulandi va yangilandi!");
    }
}
