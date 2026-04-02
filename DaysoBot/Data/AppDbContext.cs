using Microsoft.EntityFrameworkCore;
using DaysoBot.Models;

namespace DaysoBot.Data;

// Ma'lumotlar bazasi bilan aloqa qiluvchi asosiy markaz
public class AppDbContext : DbContext
{
    // Baza ichidagi 5 ta asosiy jadvalimiz
    public DbSet<User> Users { get; set; }
    public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<Subscription> Subscriptions { get; set; }
    public DbSet<BotSettings> Settings { get; set; }

    // Dastur ishga tushganda sozlamalarni (PostgreSQL parolini) qabul qilib oluvchi Konstruktor
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}