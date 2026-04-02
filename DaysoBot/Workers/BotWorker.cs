using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;
using DaysoBot.Handlers;

namespace DaysoBot.Workers;

public class BotWorker : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly IServiceProvider _services;

    public BotWorker(ITelegramBotClient botClient, IServiceProvider services)
    {
        _botClient = botClient;
        _services = services;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = Array.Empty<UpdateType>()
        };

        _botClient.StartReceiving(
            updateHandler: async (bot, update, token) =>
            {
                try
                {
                    await UpdateHandler.ProcessUpdateAsync(bot, update, _services, token);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[XATO] Xabarni ishlashda xatolik: {ex.Message}");
                }
            },
            errorHandler: async (bot, ex, token) =>
            {
                Console.WriteLine($"[XATO] Telegram API xatosi: {ex.Message}");
                await Task.CompletedTask;
            },
            receiverOptions: receiverOptions,
            cancellationToken: stoppingToken
        );

        // Async so'zi olib tashlandi
        var me = await _botClient.GetMe(stoppingToken);
        Console.WriteLine($"\n🤖 Bot ismi: @{me.Username} - Telegram bilan aloqa o'rnatildi va xabarlarni kutyapti!");

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}