using Cashfree.Payments.Entities;
using Microsoft.EntityFrameworkCore;

namespace Cashfree.Payments.Data;

public class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.OrderId).HasMaxLength(45).IsRequired();
            entity.HasIndex(p => p.OrderId).IsUnique();
            entity.Property(p => p.CashfreeOrderId).HasMaxLength(100);
            entity.Property(p => p.CustomerId).HasMaxLength(50).IsRequired();
            entity.Property(p => p.CustomerName).HasMaxLength(100).IsRequired();
            entity.Property(p => p.CustomerEmail).HasMaxLength(254).IsRequired();
            entity.Property(p => p.CustomerPhone).HasMaxLength(10).IsRequired();
            entity.Property(p => p.AddressLine1).HasMaxLength(120).IsRequired();
            entity.Property(p => p.AddressLine2).HasMaxLength(120);
            entity.Property(p => p.City).HasMaxLength(60).IsRequired();
            entity.Property(p => p.State).HasMaxLength(60).IsRequired();
            entity.Property(p => p.Pincode).HasMaxLength(6).IsRequired();
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.Currency).HasMaxLength(3).IsRequired();
            entity.Property(p => p.PaymentStatus).HasMaxLength(20).IsRequired();
            entity.Property(p => p.PaymentMode).HasMaxLength(10).IsRequired();
        });

        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EventHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(e => e.EventHash).IsUnique();
            entity.Property(e => e.EventType).HasMaxLength(100).IsRequired();
            entity.Property(e => e.OrderId).HasMaxLength(45);
        });
    }
}
