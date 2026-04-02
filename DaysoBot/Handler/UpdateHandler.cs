using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using DaysoBot.Data;
using DaysoBot.Models;
using DaysoBot.Helpers;
using User = DaysoBot.Models.User;

namespace DaysoBot.Handlers;

public static class UpdateHandler
{
    private const long AdminId = 8005080354;
    private const long VipChannelId = -1003548286105;

    public static async Task ProcessUpdateAsync(
        ITelegramBotClient bot, Update update,
        IServiceProvider services, CancellationToken token)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (update.Type == UpdateType.Message && update.Message != null)
            await HandleMessageAsync(bot, update.Message, db, token);
        else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
            await HandleCallbackQueryAsync(bot, update.CallbackQuery, db, token);
    }

    // =================================================================
    // XABARLARNI QAYTA ISHLASH
    // =================================================================
    private static async Task HandleMessageAsync(
        ITelegramBotClient bot, Message message,
        AppDbContext db, CancellationToken token)
    {
        if (message.Text == null && message.Contact == null
            && message.Type != MessageType.Photo) return;

        long chatId = message.Chat.Id;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == chatId, token);

        // YANGI FOYDALANUVCHI
        if (user == null)
        {
            user = new User { Id = chatId, Step = UserStep.EnteringName };
            db.Users.Add(user);
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                "Assalomu alaykum! 👋\n\n" +
                "📊 <b>DAYSO FX</b> rasmiy treyding botiga xush kelibsiz!\n\n" +
                "Bu bot orqali siz:\n" +
                "🔹 VIP signallar kanaliga obuna bo'lishingiz\n" +
                "🔹 Eksklyuziv treyding materiallardan foydalanishingiz mumkin.\n\n" +
                "📝 <i>Boshlash uchun ism va familiyangizni yozib yuboring:</i>",
                parseMode: ParseMode.Html,
                replyMarkup: new ReplyKeyboardRemove(),
                cancellationToken: token);
            return;
        }

        // BLOKLANGAN
        if (user.Step == UserStep.Banned)
        {
            await bot.SendMessage(chatId,
                "🚫 Sizning hisobingiz bloklangan. Murojaat: @admin",
                cancellationToken: token);
            return;
        }

        // ISM KIRITISH
        if (user.Step == UserStep.EnteringName)
        {
            if (message.Text == null) return;
            if (message.Text.Length < 3 || message.Text.Length > 60)
            {
                await bot.SendMessage(chatId,
                    "❗️ Ism 3 dan 60 belgigacha bo'lishi kerak. Qaytadan kiriting:",
                    cancellationToken: token);
                return;
            }
            user.FullName = message.Text.Trim();
            user.Step = UserStep.EnteringPhone;
            await db.SaveChangesAsync(token);
            var contactBtn = new ReplyKeyboardMarkup(
                new[] { KeyboardButton.WithRequestContact("📱 Telefon raqamni tasdiqlash") })
            { ResizeKeyboard = true };
            await bot.SendMessage(chatId,
                $"✅ Ajoyib, <b>{user.FullName}</b>!\n\n" +
                "Xavfsizlik uchun telefon raqamingizni tasdiqlashingiz kerak.\n" +
                "Pastdagi tugmani bosing 👇",
                parseMode: ParseMode.Html,
                replyMarkup: contactBtn,
                cancellationToken: token);
            return;
        }

        // TELEFON KIRITISH
        if (user.Step == UserStep.EnteringPhone)
        {
            if (message.Contact == null)
            {
                await bot.SendMessage(chatId,
                    "❗️ Iltimos, '📱 Telefon raqamni tasdiqlash' tugmasini bosing.",
                    cancellationToken: token);
                return;
            }
            user.PhoneNumber = message.Contact.PhoneNumber;
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            string customId = BuildCustomId(user.Id);
            var menu = chatId == AdminId
                ? KeyboardHelper.GetMainAdminMenu()
                : KeyboardHelper.GetMainMenu();
            await bot.SendMessage(chatId,
                $"🎉 <b>Muvaffaqiyatli ro'yxatdan o'tdingiz!</b>\n\n" +
                $"🆔 Sizning tizim ID: <code>{customId}</code>\n\n" +
                "👇 Kerakli bo'limni tanlang:",
                parseMode: ParseMode.Html,
                replyMarkup: menu,
                cancellationToken: token);
            return;
        }

        // BALANS TO'LDIRISH — SUMMA
        if (user.Step == UserStep.EnteringTopUpAmount)
        {
            if (message.Text == "⬅️ Bekor qilish")
            {
                await CancelAndGoMain(bot, user, db, chatId, token);
                return;
            }
            string? rawText = message.Text?.Replace(" ", "").Replace(",", ".");
            if (!decimal.TryParse(rawText, out decimal amount) || amount <= 0)
            {
                await bot.SendMessage(chatId,
                    "❗️ Noto'g'ri format. Faqat raqam yozing, masalan: <code>100 000</code>",
                    parseMode: ParseMode.Html, cancellationToken: token);
                return;
            }
            var settingsTopUp = await GetSettingsAsync(db, token);
            decimal minAmount = settingsTopUp?.MinTopUpAmount ?? 10000;
            if (amount < minAmount)
            {
                await bot.SendMessage(chatId,
                    $"❗️ Minimal to'ldirish: <b>{minAmount:N0} UZS</b>. Kattaroq summa kiriting:",
                    parseMode: ParseMode.Html, cancellationToken: token);
                return;
            }
            user.TempTopUpAmount = amount;
            user.Step = UserStep.WaitingForPaymentScreenshot;
            user.TempPlanId = 0; // Balans to'ldirish, VIP emas
            await db.SaveChangesAsync(token);
            var settingsCard = await GetSettingsAsync(db, token);
            string cardNum = settingsCard?.CardNumber ?? "8600 XXXX XXXX XXXX";
            string cardOwner2 = settingsCard?.CardOwner ?? "DAYSO FX";
            string support2 = settingsCard?.SupportUsername ?? "@admin";
            var cancelBtn = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };
            await bot.SendMessage(chatId,
                $"💳 <b>Hisobni to'ldirish</b>\n\n" +
                $"📌 To'lov miqdori: <b>{amount:N0} UZS</b>\n\n" +
                $"Quyidagi karta raqamiga o'tkazing:\n\n" +
                $"💳 <code>{cardNum}</code>\n" +
                $"👤 Egasi: <b>{cardOwner2}</b>\n\n" +
                $"✅ To'lovni amalga oshirgach, chekni rasm ko'rinishida yuboring.\n\n" +
                $"📞 Muammo bo'lsa: {support2}",
                parseMode: ParseMode.Html,
                replyMarkup: cancelBtn,
                cancellationToken: token);
            return;
        }

        // CHEK RASMI KUTISH
        if (user.Step == UserStep.WaitingForPaymentScreenshot)
        {
            if (message.Text == "⬅️ Bekor qilish")
            {
                await CancelAndGoMain(bot, user, db, chatId, token);
                return;
            }
            if (message.Type != MessageType.Photo)
            {
                await bot.SendMessage(chatId,
                    "❗️ Iltimos, to'lov chekini <b>rasm</b> ko'rinishida yuboring.",
                    parseMode: ParseMode.Html, cancellationToken: token);
                return;
            }
            var photo = message.Photo!.Last();
            int savedPlanId = user.TempPlanId;
            decimal requestedAmount = user.TempTopUpAmount;
            var payment = new Payment
            {
                UserId = user.Id,
                Amount = requestedAmount,
                ScreenshotFileId = photo.FileId,
                Status = PaymentStatus.Pending,
                Method = PaymentMethod.Screenshot,
                CreatedAt = DateTime.UtcNow
            };
            db.Payments.Add(payment);
            user.Step = UserStep.Active;
            user.TempTopUpAmount = 0;
            user.TempPlanId = 0;
            await db.SaveChangesAsync(token);
            var settingsSup = await GetSettingsAsync(db, token);
            string supportMsg = settingsSup?.SupportUsername ?? "@admin";
            var menuAfterPay = chatId == AdminId
                ? KeyboardHelper.GetMainAdminMenu()
                : KeyboardHelper.GetMainMenu();
            await bot.SendMessage(chatId,
                "⏳ <b>To'lov cheki qabul qilindi!</b>\n\n" +
                "Sizning to'lovingiz administrator tomonidan tekshirilmoqda.\n" +
                "Odatda <b>5 daqiqadan 24 soatgacha</b> ichida tasdiqlanadi.\n\n" +
                $"📞 Kechikish bo'lsa: {supportMsg}",
                parseMode: ParseMode.Html,
                replyMarkup: menuAfterPay,
                cancellationToken: token);

            // Adminga yuborish
            string isVipPay = savedPlanId > 0 ? "VIP TO'LOV" : "BALANS TO'LDIRISH";
            string adminTxt =
                $"💰 <b>YANGI {isVipPay}!</b>\n\n" +
                $"👤 Kimdan: <b>{user.FullName}</b>\n" +
                $"📱 Tel: <code>{user.PhoneNumber}</code>\n" +
                $"🆔 ID: <code>{BuildCustomId(user.Id)}</code>\n" +
                $"💵 Summa: <b>{requestedAmount:N0} UZS</b>\n" +
                $"📅 Vaqt: {DateTime.UtcNow:dd.MM.yyyy HH:mm} UTC\n" +
                $"🔢 To'lov #: <code>{payment.Id}</code>" +
                (savedPlanId > 0 ? $"\n📋 Plan ID: {savedPlanId}" : "");
            await bot.SendPhoto(AdminId,
                InputFile.FromFileId(photo.FileId),
                caption: adminTxt,
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetPaymentApprovalKeyboard(payment.Id),
                cancellationToken: token);
            return;
        }

        // ADMIN STEPLARI
        if (user.Step == UserStep.AdminEnteringCardNumber && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            var s = await GetOrCreateSettingsAsync(db, token);
            s.CardNumber = message.Text!.Trim();
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"✅ Karta raqami yangilandi: <code>{s.CardNumber}</code>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminEnteringCardOwner && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            var s = await GetOrCreateSettingsAsync(db, token);
            s.CardOwner = message.Text!.Trim();
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"✅ Karta egasi yangilandi: <b>{s.CardOwner}</b>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminEnteringSupportUsername && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            var s = await GetOrCreateSettingsAsync(db, token);
            s.SupportUsername = message.Text!.Trim();
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"✅ Support yangilandi: {s.SupportUsername}",
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminEnteringWelcomeMessage && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            var s = await GetOrCreateSettingsAsync(db, token);
            s.WelcomeMessage = message.Text!.Trim();
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId, "✅ Xush kelibsiz xabari yangilandi!",
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminEnteringMinPayment && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            if (!decimal.TryParse(message.Text, out decimal minVal) || minVal <= 0)
            {
                await bot.SendMessage(chatId, "❗️ Noto'g'ri format. Raqam kiriting:",
                    cancellationToken: token);
                return;
            }
            var s = await GetOrCreateSettingsAsync(db, token);
            s.MinTopUpAmount = minVal;
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"✅ Minimal to'lov: <b>{minVal:N0} UZS</b>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminSearchingUser && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            string query = message.Text!.Trim();
            User? foundUser = null;
            if (long.TryParse(query, out long searchId))
                foundUser = await db.Users.FirstOrDefaultAsync(u => u.Id == searchId, token);
            if (foundUser == null)
                foundUser = await db.Users.FirstOrDefaultAsync(
                    u => u.PhoneNumber.Contains(query) || u.FullName.Contains(query), token);
            if (foundUser == null)
            {
                await bot.SendMessage(chatId, "❌ Foydalanuvchi topilmadi. Qaytadan:",
                    cancellationToken: token);
                return;
            }
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            string vipInfo = foundUser.IsVip
                ? $"✅ ({foundUser.VipExpiresAt:dd.MM.yyyy})" : "❌";
            await bot.SendMessage(chatId,
                $"👤 <b>Foydalanuvchi</b>\n\n" +
                $"🆔 ID: <code>{BuildCustomId(foundUser.Id)}</code>\n" +
                $"🔑 Telegram: <code>{foundUser.Id}</code>\n" +
                $"👤 Ism: <b>{foundUser.FullName}</b>\n" +
                $"📱 Tel: <code>{foundUser.PhoneNumber}</code>\n" +
                $"💰 Balans: <b>{foundUser.Balance:N0} UZS</b>\n" +
                $"⭐️ VIP: {vipInfo}\n" +
                $"📅 Ro'yxatdan: {foundUser.CreatedAt:dd.MM.yyyy}",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetUserManagementKeyboard(foundUser.Id),
                cancellationToken: token);
            return;
        }

        if (user.Step == UserStep.AdminBroadcasting && chatId == AdminId)
        {
            if (message.Text == "⬅️ Bekor qilish")
            { await BackToAdminPanel(bot, user, db, chatId, token); return; }
            user.Step = UserStep.Active;
            await db.SaveChangesAsync(token);
            var allUsers = await db.Users
                .Where(u => u.Step == UserStep.Active)
                .ToListAsync(token);
            int success = 0, failed = 0;
            await bot.SendMessage(chatId,
                $"📢 Broadcast boshlandi. {allUsers.Count} ta foydalanuvchiga...",
                cancellationToken: token);
            foreach (var u in allUsers)
            {
                try
                {
                    await bot.SendMessage(u.Id, message.Text ?? ".",
                        parseMode: ParseMode.Html, cancellationToken: token);
                    success++;
                    await Task.Delay(50, token);
                }
                catch { failed++; }
            }
            await bot.SendMessage(chatId,
                $"✅ Broadcast yakunlandi!\n✅ Muvaffaqiyatli: {success}\n❌ Yuborilmadi: {failed}",
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        // AKTIV FOYDALANUVCHI
        if (user.Step == UserStep.Active && message.Text != null)
            await HandleActiveUserAsync(bot, message, user, db, token);
    }

    // =================================================================
    // AKTIV FOYDALANUVCHI MENYULARI
    // =================================================================
    private static async Task HandleActiveUserAsync(
        ITelegramBotClient bot, Message message,
        User user, AppDbContext db, CancellationToken token)
    {
        long chatId = message.Chat.Id;
        string text = message.Text!;

        if (text == "/start" || text == "⬅️ Asosiy menyuga qaytish")
        {
            var menu = chatId == AdminId
                ? KeyboardHelper.GetMainAdminMenu()
                : KeyboardHelper.GetMainMenu();
            await bot.SendMessage(chatId,
                chatId == AdminId
                    ? "👨‍💻 <b>Xo'jayin rejimi.</b> Bosh menyu:"
                    : "📊 <b>DAYSO FX</b> — Bosh menyu:",
                parseMode: ParseMode.Html,
                replyMarkup: menu, cancellationToken: token);
            return;
        }

        if (text == "💼 Mening Hisobim")
        {
            await SendUserProfile(bot, user, chatId, token);
            return;
        }

        if (text == "💳 Balans to'ldirish")
        {
            user.Step = UserStep.EnteringTopUpAmount;
            await db.SaveChangesAsync(token);
            var cancelBtn = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };
            await bot.SendMessage(chatId,
                "💰 <b>Hisobni to'ldirish</b>\n\n" +
                "Qancha summa kiritmoqchisiz?\n\n" +
                "<i>Faqat raqam yozing, masalan: <code>100 000</code></i>",
                parseMode: ParseMode.Html,
                replyMarkup: cancelBtn, cancellationToken: token);
            return;
        }

        if (text == "⭐️ VIP Obunalar")
        {
            var plans = await db.SubscriptionPlans
                .Where(p => p.IsActive)
                .OrderBy(p => p.Price)
                .ToListAsync(token);
            if (!plans.Any())
            {
                await bot.SendMessage(chatId,
                    "⚠️ Hozircha faol VIP obuna rejalari mavjud emas.",
                    cancellationToken: token);
                return;
            }
            string plansText = "⭐️ <b>VIP Obuna Rejalari</b>\n\n";
            foreach (var p in plans)
                plansText +=
                    $"🔹 <b>{p.Name}</b>\n" +
                    $"   💵 Narx: {p.Price:N0} UZS\n" +
                    $"   ⏳ Muddat: {p.DurationDays} kun\n" +
                    $"   📝 {p.Description}\n\n";
            plansText += "Quyidagi rejani tanlang 👇";
            var planList = plans.Select(p => (p.Id, p.Name, p.Price, p.DurationDays)).ToList();
            await bot.SendMessage(chatId, plansText,
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetVipPlansKeyboard(planList),
                cancellationToken: token);
            return;
        }

        if (text == "📢 Bepul Kanallar")
        {
            await bot.SendMessage(chatId,
                "📢 <b>Bepul Kanallar</b>\n\n" +
                "Quyidagi kanallarga a'zo bo'ling:\n\n" +
                "📊 Asosiy kanal: @dayso_fx\n" +
                "📈 Tahlillar: @dayso_analysis",
                parseMode: ParseMode.Html, cancellationToken: token);
            return;
        }

        if (text == "📞 Qo'llab-quvvatlash")
        {
            var s = await GetSettingsAsync(db, token);
            await bot.SendMessage(chatId,
                "📞 <b>Qo'llab-quvvatlash</b>\n\n" +
                $"Murojaat: {s?.SupportUsername ?? "@admin"}\n\n" +
                "<i>Ish vaqti: 09:00 — 22:00</i>",
                parseMode: ParseMode.Html, cancellationToken: token);
            return;
        }

        if (text == "🛠 Admin Panel" && chatId == AdminId)
        {
            await bot.SendMessage(chatId,
                "👨‍💻 <b>Boshqaruv Paneli</b>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (chatId == AdminId)
            await HandleAdminMenuAsync(bot, message, user, db, token);
    }

    // =================================================================
    // ADMIN MENYU
    // =================================================================
    private static async Task HandleAdminMenuAsync(
        ITelegramBotClient bot, Message message,
        User adminUser, AppDbContext db, CancellationToken token)
    {
        long chatId = message.Chat.Id;
        string text = message.Text!;

        if (text == "👥 Mijozlar")
        {
            int total = await db.Users.CountAsync(token);
            int vip = await db.Users.CountAsync(u => u.IsVip, token);
            int today = await db.Users.CountAsync(
                u => u.CreatedAt.Date == DateTime.UtcNow.Date, token);
            adminUser.Step = UserStep.AdminSearchingUser;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"👥 <b>Mijozlar</b>\n\n" +
                $"📊 Jami: <b>{total}</b>\n" +
                $"⭐️ VIP: <b>{vip}</b>\n" +
                $"🆕 Bugun: <b>{today}</b>\n\n" +
                "Qidirish uchun ID, telefon yoki ism yuboring:",
                parseMode: ParseMode.Html,
                replyMarkup: new ReplyKeyboardMarkup(
                    new[] { new KeyboardButton("⬅️ Bekor qilish") })
                { ResizeKeyboard = true },
                cancellationToken: token);
            return;
        }

        if (text == "💰 To'lovlar")
        {
            var pending = await db.Payments
                .Include(p => p.User)
                .Where(p => p.Status == PaymentStatus.Pending)
                .OrderByDescending(p => p.CreatedAt)
                .Take(10)
                .ToListAsync(token);
            if (!pending.Any())
            {
                await bot.SendMessage(chatId,
                    "✅ Kutilayotgan to'lovlar yo'q.",
                    replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
                return;
            }
            await bot.SendMessage(chatId,
                $"💰 <b>Kutilayotgan: {pending.Count} ta</b>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            foreach (var pay in pending)
            {
                string info =
                    $"💰 <b>To'lov #{pay.Id}</b>\n" +
                    $"👤 {pay.User.FullName}\n" +
                    $"💵 {pay.Amount:N0} UZS\n" +
                    $"📅 {pay.CreatedAt:dd.MM.yyyy HH:mm}";
                if (pay.ScreenshotFileId != null)
                    await bot.SendPhoto(chatId,
                        InputFile.FromFileId(pay.ScreenshotFileId),
                        caption: info, parseMode: ParseMode.Html,
                        replyMarkup: KeyboardHelper.GetPaymentApprovalKeyboard(pay.Id),
                        cancellationToken: token);
                else
                    await bot.SendMessage(chatId, info, parseMode: ParseMode.Html,
                        replyMarkup: KeyboardHelper.GetPaymentApprovalKeyboard(pay.Id),
                        cancellationToken: token);
            }
            return;
        }

        if (text == "⭐️ VIP Kanallar")
        {
            var plans = await db.SubscriptionPlans.OrderBy(p => p.Price).ToListAsync(token);
            string plansText = "⭐️ <b>VIP Rejalar</b>\n\n";
            if (!plans.Any())
                plansText += "Hozircha reja yo'q.\n\n";
            else
                foreach (var p in plans)
                    plansText += $"🔹 ID:{p.Id} | <b>{p.Name}</b> | " +
                                 $"{p.Price:N0} UZS | {p.DurationDays} kun | " +
                                 $"{(p.IsActive ? "✅" : "❌")}\n";
            plansText += "\nYangi reja qo'shish:\n" +
                         "/addplan Ism|Tavsif|Narx|Kunlar\n" +
                         "Masalan: /addplan Premium|VIP kanal|299000|30";
            await bot.SendMessage(chatId, plansText,
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (text == "📊 Statistika")
        {
            int totalUsers = await db.Users.CountAsync(token);
            int vipUsers = await db.Users.CountAsync(u => u.IsVip, token);
            int pendingPay = await db.Payments
                .CountAsync(p => p.Status == PaymentStatus.Pending, token);
            int approvedPay = await db.Payments
                .CountAsync(p => p.Status == PaymentStatus.Approved, token);
            decimal totalRevenue = await db.Payments
                .Where(p => p.Status == PaymentStatus.Approved)
                .SumAsync(p => p.Amount, token);
            decimal todayRevenue = await db.Payments
                .Where(p => p.Status == PaymentStatus.Approved
                            && p.ReviewedAt.HasValue
                            && p.ReviewedAt.Value.Date == DateTime.UtcNow.Date)
                .SumAsync(p => p.Amount, token);
            await bot.SendMessage(chatId,
                $"📊 <b>Statistika</b>\n\n" +
                $"👥 Jami: <b>{totalUsers}</b>\n" +
                $"⭐️ VIP: <b>{vipUsers}</b>\n\n" +
                $"💰 Kutilmoqda: {pendingPay}\n" +
                $"✅ Tasdiqlangan: {approvedPay}\n\n" +
                $"📅 Bugun: <b>{todayRevenue:N0} UZS</b>\n" +
                $"📈 Jami: <b>{totalRevenue:N0} UZS</b>",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }

        if (text == "📢 Broadcast")
        {
            adminUser.Step = UserStep.AdminBroadcasting;
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                "📢 <b>Broadcast</b>\n\nBarcha foydalanuvchilarga yuboriladigan xabarni yozing:",
                parseMode: ParseMode.Html,
                replyMarkup: new ReplyKeyboardMarkup(
                    new[] { new KeyboardButton("⬅️ Bekor qilish") })
                { ResizeKeyboard = true },
                cancellationToken: token);
            return;
        }

        if (text == "⚙️ Sozlamalar")
        {
            var s = await GetSettingsAsync(db, token);
            await bot.SendMessage(chatId,
                $"⚙️ <b>Sozlamalar</b>\n\n" +
                $"💳 Karta: <code>{s?.CardNumber ?? "Belgilanmagan"}</code>\n" +
                $"👤 Egasi: {s?.CardOwner ?? "Belgilanmagan"}\n" +
                $"📞 Support: {s?.SupportUsername ?? "Belgilanmagan"}\n" +
                $"💵 Minimal: {s?.MinTopUpAmount:N0} UZS",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetSettingsKeyboard(),
                cancellationToken: token);
            return;
        }

        if (text.StartsWith("/addplan"))
        {
            var parts = text.Replace("/addplan ", "").Split('|');
            if (parts.Length != 4
                || !decimal.TryParse(parts[2], out decimal planPrice)
                || !int.TryParse(parts[3], out int planDays))
            {
                await bot.SendMessage(chatId,
                    "❗️ Format: /addplan Ism|Tavsif|Narx|Kunlar\n" +
                    "Masalan: /addplan Premium|VIP kanal|299000|30",
                    cancellationToken: token);
                return;
            }
            var newPlan = new SubscriptionPlan
            {
                Name = parts[0].Trim(),
                Description = parts[1].Trim(),
                Price = planPrice,
                DurationDays = planDays,
                IsActive = true
            };
            db.SubscriptionPlans.Add(newPlan);
            await db.SaveChangesAsync(token);
            await bot.SendMessage(chatId,
                $"✅ Yangi reja qo'shildi!\n\n" +
                $"📋 <b>{newPlan.Name}</b>\n" +
                $"💵 {newPlan.Price:N0} UZS | {newPlan.DurationDays} kun",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
            return;
        }
    }

    // =================================================================
    // INLINE TUGMALAR
    // =================================================================
    private static async Task HandleCallbackQueryAsync(
        ITelegramBotClient bot, CallbackQuery query,
        AppDbContext db, CancellationToken token)
    {
        if (query.Message == null || query.Data == null) return;
        long chatId = query.Message.Chat.Id;
        string data = query.Data;

        Console.WriteLine($"[CALLBACK] {chatId}: {data}");

        // VIP REJA TANLASH
        if (data.StartsWith("buy_plan_"))
        {
            int planId = int.Parse(data.Replace("buy_plan_", ""));
            var plan = await db.SubscriptionPlans.FindAsync(planId, token);
            if (plan == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Reja topilmadi!", cancellationToken: token);
                return;
            }
            await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);
            await bot.SendMessage(chatId,
                $"⭐️ <b>{plan.Name}</b>\n\n" +
                $"💵 Narx: <b>{plan.Price:N0} UZS</b>\n" +
                $"⏳ Muddat: <b>{plan.DurationDays} kun</b>\n\n" +
                "To'lov usulini tanlang 👇",
                parseMode: ParseMode.Html,
                replyMarkup: KeyboardHelper.GetPaymentMethodKeyboard(planId),
                cancellationToken: token);
            return;
        }

        // SCREENSHOT TO'LOV — VIP UCHUN
        if (data.StartsWith("pay_screenshot_"))
        {
            int planId = int.Parse(data.Replace("pay_screenshot_", ""));
            var plan = await db.SubscriptionPlans.FindAsync(planId, token);
            var buyer = await db.Users.FindAsync(chatId, token);
            if (plan == null || buyer == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Xatolik!", cancellationToken: token);
                return;
            }
            await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);

            buyer.TempTopUpAmount = plan.Price;
            buyer.TempPlanId = planId;
            buyer.Step = UserStep.WaitingForPaymentScreenshot;
            await db.SaveChangesAsync(token);

            var s = await GetSettingsAsync(db, token);
            string cardNum = s?.CardNumber ?? "8600 XXXX XXXX XXXX";
            string cardOwner = s?.CardOwner ?? "DAYSO FX";
            string support = s?.SupportUsername ?? "@admin";

            var cancelBtn = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };

            await bot.SendMessage(chatId,
                $"💳 <b>VIP Obuna to'lovi</b>\n\n" +
                $"⭐️ Tarif: <b>{plan.Name}</b>\n" +
                $"💵 To'lov miqdori: <b>{plan.Price:N0} UZS</b>\n" +
                $"⏳ Muddat: <b>{plan.DurationDays} kun</b>\n\n" +
                $"━━━━━━━━━━━━━━━━\n" +
                $"Quyidagi karta raqamiga o'tkazing:\n\n" +
                $"💳 <code>{cardNum}</code>\n" +
                $"👤 Egasi: <b>{cardOwner}</b>\n\n" +
                $"✅ To'lovni amalga oshirgach, chekni rasm ko'rinishida yuboring.\n\n" +
                $"📞 Muammo bo'lsa: {support}",
                parseMode: ParseMode.Html,
                replyMarkup: cancelBtn,
                cancellationToken: token);
            return;
        }

        // CLICK TO'LOV
        if (data.StartsWith("pay_click_"))
        {
            int planId = int.Parse(data.Replace("pay_click_", ""));
            var plan = await db.SubscriptionPlans.FindAsync(planId, token);
            if (plan == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Xatolik!", cancellationToken: token);
                return;
            }
            var s = await GetSettingsAsync(db, token);
            string cardNum = s?.CardNumber?.Replace(" ", "") ?? "8600000000000000";
            string clickUrl =
                $"https://my.click.uz/services/p2p?card_number={cardNum}" +
                $"&amount={plan.Price}&return_url=https://t.me/daysovip_bot";

            await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);

            var buyer2 = await db.Users.FindAsync(chatId, token);
            if (buyer2 != null)
            {
                buyer2.TempTopUpAmount = plan.Price;
                buyer2.TempPlanId = planId;
                buyer2.Step = UserStep.WaitingForPaymentScreenshot;
                await db.SaveChangesAsync(token);
            }

            var inlineLink = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithUrl("🔵 Click orqali to'lash", clickUrl) }
            });
            var cancelBtn2 = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };

            await bot.SendMessage(chatId,
                $"🔵 <b>Click orqali to'lov</b>\n\n" +
                $"⭐️ Tarif: <b>{plan.Name}</b>\n" +
                $"💵 Summa: <b>{plan.Price:N0} UZS</b>\n\n" +
                $"1️⃣ Quyidagi tugmani bosing\n" +
                $"2️⃣ Click ilovasida to'lovni tasdiqlang\n" +
                $"3️⃣ To'lov chekini (screenshot) shu botga yuboring",
                parseMode: ParseMode.Html,
                replyMarkup: inlineLink,
                cancellationToken: token);
            await bot.SendMessage(chatId,
                "📸 To'lov chekini yuboring:",
                replyMarkup: cancelBtn2,
                cancellationToken: token);
            return;
        }

        // PAYME TO'LOV
        if (data.StartsWith("pay_payme_"))
        {
            int planId = int.Parse(data.Replace("pay_payme_", ""));
            var plan = await db.SubscriptionPlans.FindAsync(planId, token);
            if (plan == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Xatolik!", cancellationToken: token);
                return;
            }
            var s = await GetSettingsAsync(db, token);
            string cardNum = s?.CardNumber?.Replace(" ", "") ?? "8600000000000000";
            long amountTiyin = (long)(plan.Price * 100);
            string paymeUrl =
                $"https://payme.uz/checkout/{cardNum}?amount={amountTiyin}";

            await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);

            var buyer3 = await db.Users.FindAsync(chatId, token);
            if (buyer3 != null)
            {
                buyer3.TempTopUpAmount = plan.Price;
                buyer3.TempPlanId = planId;
                buyer3.Step = UserStep.WaitingForPaymentScreenshot;
                await db.SaveChangesAsync(token);
            }

            var inlinePayme = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithUrl("🟠 Payme orqali to'lash", paymeUrl) }
            });
            var cancelBtn3 = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };

            await bot.SendMessage(chatId,
                $"🟠 <b>Payme orqali to'lov</b>\n\n" +
                $"⭐️ Tarif: <b>{plan.Name}</b>\n" +
                $"💵 Summa: <b>{plan.Price:N0} UZS</b>\n\n" +
                $"1️⃣ Quyidagi tugmani bosing\n" +
                $"2️⃣ Payme ilovasida to'lovni tasdiqlang\n" +
                $"3️⃣ To'lov chekini (screenshot) shu botga yuboring",
                parseMode: ParseMode.Html,
                replyMarkup: inlinePayme,
                cancellationToken: token);
            await bot.SendMessage(chatId,
                "📸 To'lov chekini yuboring:",
                replyMarkup: cancelBtn3,
                cancellationToken: token);
            return;
        }

        // TO'LOVNI BEKOR QILISH
        if (data == "cancel_payment")
        {
            await bot.AnswerCallbackQuery(query.Id, "❌ Bekor qilindi", cancellationToken: token);
            try
            {
                await bot.EditMessageText(chatId, query.Message.MessageId,
                    "❌ Bekor qilindi.", cancellationToken: token);
            }
            catch { }
            return;
        }

        // TO'LOVNI TASDIQLASH
        if (data.StartsWith("approve_"))
        {
            int paymentId = int.Parse(data.Replace("approve_", ""));
            var payment = await db.Payments
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.Id == paymentId, token);
            if (payment == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Topilmadi!", cancellationToken: token);
                return;
            }
            if (payment.Status != PaymentStatus.Pending)
            {
                await bot.AnswerCallbackQuery(query.Id,
                    "⚠️ Allaqachon ko'rib chiqilgan!", cancellationToken: token);
                return;
            }

            payment.Status = PaymentStatus.Approved;
            payment.ReviewedAt = DateTime.UtcNow;

            // Plan ni topamiz
            int tempPlanId = payment.User.TempPlanId;
            SubscriptionPlan? plan = null;
            if (tempPlanId > 0)
                plan = await db.SubscriptionPlans.FindAsync(tempPlanId, token);
            if (plan == null)
                plan = await db.SubscriptionPlans
                    .FirstOrDefaultAsync(p => p.Price == payment.Amount && p.IsActive, token);

            int durationDays = plan?.DurationDays ?? 30;
            payment.User.IsVip = true;
            payment.User.VipExpiresAt = DateTime.UtcNow.AddDays(durationDays);

            var subscription = new Subscription
            {
                UserId = payment.UserId,
                PlanId = plan?.Id ?? 1,
                Status = SubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(durationDays)
            };
            db.Subscriptions.Add(subscription);
            await db.SaveChangesAsync(token);

            await bot.AnswerCallbackQuery(query.Id, "✅ Tasdiqlandi!", cancellationToken: token);

            try
            {
                await bot.EditMessageCaption(chatId, query.Message.MessageId,
                    $"{query.Message.Caption}\n\n✅ TASDIQLANDI — {DateTime.UtcNow:dd.MM.yyyy HH:mm}",
                    parseMode: ParseMode.Html, cancellationToken: token);
            }
            catch { }

            // VIP kanal linki
            string linkText;
            try
            {
                var inviteLink = await bot.CreateChatInviteLink(
                    chatId: VipChannelId,
                    name: $"DAYSO-{payment.UserId.ToString()[^5..]}",
                    expireDate: DateTime.UtcNow.AddDays(1),
                    memberLimit: 1,
                    cancellationToken: token);
                subscription.InviteLinkUsed = inviteLink.InviteLink;
                await db.SaveChangesAsync(token);
                linkText =
                    $"\n\n🔗 <b>VIP kanalga kirish:</b>\n{inviteLink.InviteLink}\n\n" +
                    $"⚠️ <i>Havola 1 marta va 24 soat amal qiladi!</i>";
                Console.WriteLine($"[Link yaratildi]: {inviteLink.InviteLink}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Link xatosi]: {ex.Message}");
                linkText = "\n\n📞 VIP kanal havolasi uchun adminga murojaat qiling.";
            }

            await bot.SendMessage(payment.UserId,
                $"🎉 <b>VIP Obuna faollashtirildi!</b>\n\n" +
                $"⭐️ Tarif: <b>{plan?.Name ?? "VIP"}</b>\n" +
                $"📅 Boshlanish: {DateTime.UtcNow:dd.MM.yyyy}\n" +
                $"📅 Tugash: {payment.User.VipExpiresAt:dd.MM.yyyy HH:mm}" +
                linkText,
                parseMode: ParseMode.Html, cancellationToken: token);
            return;
        }

        // TO'LOVNI RAD ETISH
        if (data.StartsWith("reject_"))
        {
            int paymentId = int.Parse(data.Replace("reject_", ""));
            var payment = await db.Payments
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.Id == paymentId, token);
            if (payment == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Topilmadi!", cancellationToken: token);
                return;
            }
            if (payment.Status != PaymentStatus.Pending)
            {
                await bot.AnswerCallbackQuery(query.Id,
                    "⚠️ Allaqachon ko'rib chiqilgan!", cancellationToken: token);
                return;
            }
            payment.Status = PaymentStatus.Rejected;
            payment.ReviewedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(token);
            await bot.AnswerCallbackQuery(query.Id, "❌ Rad etildi!", cancellationToken: token);
            try
            {
                await bot.EditMessageCaption(chatId, query.Message.MessageId,
                    $"{query.Message.Caption}\n\n❌ RAD ETILDI — {DateTime.UtcNow:dd.MM.yyyy HH:mm}",
                    parseMode: ParseMode.Html, cancellationToken: token);
            }
            catch { }
            await bot.SendMessage(payment.UserId,
                "❌ <b>To'lovingiz rad etildi.</b>\n\n" +
                "Sabab: Chek noto'g'ri yoki summa mos kelmadi.\n\n" +
                "Qaytadan to'lov qilish uchun '⭐️ VIP Obunalar' bo'limiga o'ting.\n" +
                "Muammo bo'lsa adminga murojaat qiling.",
                parseMode: ParseMode.Html, cancellationToken: token);
            return;
        }

        // SOZLAMALAR
        if (data.StartsWith("settings_") && chatId == AdminId)
        {
            var adminUser = await db.Users.FindAsync(chatId, token);
            if (adminUser == null) return;
            await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);
            var cancelBtn = new ReplyKeyboardMarkup(
                new[] { new KeyboardButton("⬅️ Bekor qilish") })
            { ResizeKeyboard = true };
            switch (data)
            {
                case "settings_card":
                    adminUser.Step = UserStep.AdminEnteringCardNumber;
                    await db.SaveChangesAsync(token);
                    await bot.SendMessage(chatId,
                        "💳 Yangi karta raqamini yuboring:",
                        replyMarkup: cancelBtn, cancellationToken: token);
                    break;
                case "settings_cardowner":
                    adminUser.Step = UserStep.AdminEnteringCardOwner;
                    await db.SaveChangesAsync(token);
                    await bot.SendMessage(chatId,
                        "👤 Karta egasini yuboring:",
                        replyMarkup: cancelBtn, cancellationToken: token);
                    break;
                case "settings_support":
                    adminUser.Step = UserStep.AdminEnteringSupportUsername;
                    await db.SaveChangesAsync(token);
                    await bot.SendMessage(chatId,
                        "📞 Support username yuboring (masalan: @support):",
                        replyMarkup: cancelBtn, cancellationToken: token);
                    break;
                case "settings_welcome":
                    adminUser.Step = UserStep.AdminEnteringWelcomeMessage;
                    await db.SaveChangesAsync(token);
                    await bot.SendMessage(chatId,
                        "📝 Yangi xush kelibsiz xabarini yuboring:",
                        replyMarkup: cancelBtn, cancellationToken: token);
                    break;
                case "settings_minpayment":
                    adminUser.Step = UserStep.AdminEnteringMinPayment;
                    await db.SaveChangesAsync(token);
                    await bot.SendMessage(chatId,
                        "💵 Minimal to'lov miqdorini yuboring (UZS):",
                        replyMarkup: cancelBtn, cancellationToken: token);
                    break;
            }
            return;
        }

        // ADMIN — FOYDALANUVCHI BOSHQARUVI
        if (data.StartsWith("admin_") && chatId == AdminId)
        {
            var parts = data.Split('_');
            if (parts.Length < 3) return;
            string action = parts[1];
            if (!long.TryParse(parts[2], out long targetUserId)) return;
            var targetUser = await db.Users.FindAsync(targetUserId, token);
            if (targetUser == null)
            {
                await bot.AnswerCallbackQuery(query.Id, "❌ Topilmadi!", cancellationToken: token);
                return;
            }
            switch (action)
            {
                case "givevip":
                    targetUser.IsVip = true;
                    targetUser.VipExpiresAt = DateTime.UtcNow.AddDays(30);
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "✅ VIP 30 kunga berildi!", cancellationToken: token);
                    try
                    {
                        await bot.SendMessage(targetUserId,
                            "⭐️ <b>VIP obuna faollashtirildi!</b>\n\n" +
                            "Administrator tomonidan sizga 30 kunlik VIP berildi.",
                            parseMode: ParseMode.Html, cancellationToken: token);
                    }
                    catch { }
                    break;
                case "removevip":
                    targetUser.IsVip = false;
                    targetUser.VipExpiresAt = null;
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "✅ VIP olib tashlandi!", cancellationToken: token);
                    break;
                case "addbalance":
                    targetUser.Balance += 100000;
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "✅ 100,000 UZS qo'shildi!", cancellationToken: token);
                    break;
                case "subbalance":
                    targetUser.Balance = Math.Max(0, targetUser.Balance - 100000);
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "✅ 100,000 UZS ayirildi!", cancellationToken: token);
                    break;
                case "ban":
                    targetUser.Step = UserStep.Banned;
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "🔒 Bloklandi!", cancellationToken: token);
                    break;
                case "unban":
                    targetUser.Step = UserStep.Active;
                    await db.SaveChangesAsync(token);
                    await bot.AnswerCallbackQuery(query.Id,
                        "🔓 Blokdan chiqarildi!", cancellationToken: token);
                    break;
            }
            return;
        }

        await bot.AnswerCallbackQuery(query.Id, cancellationToken: token);
    }

    // =================================================================
    // YORDAMCHI FUNKSIYALAR
    // =================================================================
    private static string BuildCustomId(long telegramId)
        => $"DAYSO-{telegramId.ToString()[^5..]}";

    private static async Task<BotSettings?> GetSettingsAsync(
        AppDbContext db, CancellationToken token)
        => await db.Settings.FirstOrDefaultAsync(token);

    private static async Task<BotSettings> GetOrCreateSettingsAsync(
        AppDbContext db, CancellationToken token)
    {
        var settings = await db.Settings.FirstOrDefaultAsync(token);
        if (settings != null) return settings;
        settings = new BotSettings();
        db.Settings.Add(settings);
        await db.SaveChangesAsync(token);
        return settings;
    }

    private static async Task CancelAndGoMain(
        ITelegramBotClient bot, User user, AppDbContext db,
        long chatId, CancellationToken token)
    {
        user.Step = UserStep.Active;
        user.TempTopUpAmount = 0;
        await db.SaveChangesAsync(token);
        var menu = chatId == AdminId
            ? KeyboardHelper.GetMainAdminMenu()
            : KeyboardHelper.GetMainMenu();
        await bot.SendMessage(chatId, "❌ Bekor qilindi. Bosh menyu:",
            replyMarkup: menu, cancellationToken: token);
    }

    private static async Task BackToAdminPanel(
        ITelegramBotClient bot, User user, AppDbContext db,
        long chatId, CancellationToken token)
    {
        user.Step = UserStep.Active;
        await db.SaveChangesAsync(token);
        await bot.SendMessage(chatId, "⬅️ Admin panelga qaytildi.",
            replyMarkup: KeyboardHelper.GetAdminMenu(), cancellationToken: token);
    }

    private static async Task SendUserProfile(
        ITelegramBotClient bot, User user,
        long chatId, CancellationToken token)
    {
        string vipStatus = user.IsVip
            ? $"✅ Faol (tugash: {user.VipExpiresAt:dd.MM.yyyy})"
            : "❌ Faol emas";
        await bot.SendMessage(chatId,
            $"👤 <b>Shaxsiy Kabinet</b>\n\n" +
            $"🆔 Tizim ID: <code>{BuildCustomId(user.Id)}</code>\n" +
            $"👤 Ism: <b>{user.FullName}</b>\n" +
            $"📱 Raqam: <code>{user.PhoneNumber}</code>\n" +
            $"📅 Ro'yxatdan: {user.CreatedAt:dd.MM.yyyy}\n" +
            $"━━━━━━━━━━━━━━━━\n" +
            $"💰 Balans: <b>{user.Balance:N0} UZS</b>\n" +
            $"⭐️ VIP: {vipStatus}",
            parseMode: ParseMode.Html,
            cancellationToken: token);
    }
}