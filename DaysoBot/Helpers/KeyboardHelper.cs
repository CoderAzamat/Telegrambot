using Telegram.Bot.Types.ReplyMarkups;

namespace DaysoBot.Helpers;

public static class KeyboardHelper
{
    // =============================================
    // ODDIY MIJOZLAR UCHUN ASOSIY MENYU
    // =============================================
    public static ReplyKeyboardMarkup GetMainMenu()
    {
        return new ReplyKeyboardMarkup(new[]
        {
            new[] { new KeyboardButton("💼 Mening Hisobim"), new KeyboardButton("💳 Balans to'ldirish") },
            new[] { new KeyboardButton("⭐️ VIP Obunalar"), new KeyboardButton("📢 Bepul Kanallar") },
            new[] { new KeyboardButton("📞 Qo'llab-quvvatlash") }
        })
        {
            ResizeKeyboard = true
        };
    }

    // =============================================
    // XO'JAYIN (OWNER) UCHUN ARALASH MENYU
    // Oddiy menyu + pastda Admin Panel tugmasi
    // =============================================
    public static ReplyKeyboardMarkup GetMainAdminMenu()
    {
        return new ReplyKeyboardMarkup(new[]
        {
            new[] { new KeyboardButton("💼 Mening Hisobim"), new KeyboardButton("💳 Balans to'ldirish") },
            new[] { new KeyboardButton("⭐️ VIP Obunalar"), new KeyboardButton("📢 Bepul Kanallar") },
            new[] { new KeyboardButton("📞 Qo'llab-quvvatlash") },
            new[] { new KeyboardButton("🛠 Admin Panel") }
        })
        {
            ResizeKeyboard = true
        };
    }

    // =============================================
    // ADMIN PANEL — ICHKI BOSHQARUV MENYUSI
    // =============================================
    public static ReplyKeyboardMarkup GetAdminMenu()
    {
        return new ReplyKeyboardMarkup(new[]
        {
            new[] { new KeyboardButton("👥 Mijozlar"), new KeyboardButton("💰 To'lovlar") },
            new[] { new KeyboardButton("⭐️ VIP Kanallar"), new KeyboardButton("📊 Statistika") },
            new[] { new KeyboardButton("📢 Broadcast"), new KeyboardButton("⚙️ Sozlamalar") },
            new[] { new KeyboardButton("⬅️ Asosiy menyuga qaytish") }
        })
        {
            ResizeKeyboard = true
        };
    }

    // =============================================
    // VIP OBUNALAR RO'YXATI (Inline)
    // =============================================
    public static InlineKeyboardMarkup GetVipPlansKeyboard(
        List<(int id, string name, decimal price, int days)> plans)
    {
        var buttons = plans.Select(p =>
            new[] { InlineKeyboardButton.WithCallbackData(
                $"⭐️ {p.name} — {p.price:N0} UZS ({p.days} kun)",
                $"buy_plan_{p.id}") }
        ).ToList();

        return new InlineKeyboardMarkup(buttons);
    }

    // =============================================
    // TO'LOV USULINI TANLASH (Inline)
    // =============================================
    public static InlineKeyboardMarkup GetPaymentMethodKeyboard(int planId)
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("💳 Karta orqali (Screenshot)", $"pay_screenshot_{planId}"),
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("🔵 Click orqali", $"pay_click_{planId}"),
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("🟠 Payme orqali", $"pay_payme_{planId}"),
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("❌ Bekor qilish", "cancel_payment")
            }
        });
    }

    // =============================================
    // ADMIN — TO'LOVNI TASDIQLASH TUGMALARI (Inline)
    // =============================================
    public static InlineKeyboardMarkup GetPaymentApprovalKeyboard(int paymentId)
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("✅ Tasdiqlash", $"approve_{paymentId}"),
                InlineKeyboardButton.WithCallbackData("❌ Rad etish", $"reject_{paymentId}")
            }
        });
    }

    // =============================================
    // ADMIN — MIJOZ BOSHQARUVI (Inline)
    // =============================================
    public static InlineKeyboardMarkup GetUserManagementKeyboard(long userId)
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("💰 Balans qo'shish", $"admin_addbalance_{userId}"),
                InlineKeyboardButton.WithCallbackData("💸 Balans ayirish", $"admin_subbalance_{userId}")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⭐️ VIP berish", $"admin_givevip_{userId}"),
                InlineKeyboardButton.WithCallbackData("🚫 VIP olish", $"admin_removevip_{userId}")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("🔒 Bloklash", $"admin_ban_{userId}"),
                InlineKeyboardButton.WithCallbackData("🔓 Blokdan chiqarish", $"admin_unban_{userId}")
            }
        });
    }

    // =============================================
    // SOZLAMALAR MENYUSI (Inline)
    // =============================================
    public static InlineKeyboardMarkup GetSettingsKeyboard()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("💳 Karta raqamini o'zgartirish", "settings_card") },
            new[] { InlineKeyboardButton.WithCallbackData("👤 Karta egasini o'zgartirish", "settings_cardowner") },
            new[] { InlineKeyboardButton.WithCallbackData("📞 Support username o'zgartirish", "settings_support") },
            new[] { InlineKeyboardButton.WithCallbackData("📝 Xush kelibsiz xabarini o'zgartirish", "settings_welcome") },
            new[] { InlineKeyboardButton.WithCallbackData("💵 Minimal to'lov miqdorini o'zgartirish", "settings_minpayment") },
        });
    }
}