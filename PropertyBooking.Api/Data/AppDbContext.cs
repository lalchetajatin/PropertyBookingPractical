using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PropertyBooking.Api.Common;
using PropertyBooking.Api.Models;

namespace PropertyBooking.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<ShowingSlot> ShowingSlots => Set<ShowingSlot>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<BookingHistory> BookingHistories => Set<BookingHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ShowingSlot>()
            .HasMany<Booking>()
            .WithOne(b => b.Slot)
            .HasForeignKey(b => b.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Booking>()
            .HasMany<BookingHistory>()
            .WithOne(h => h.Booking)
            .HasForeignKey(h => h.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Booking>()
            .HasIndex(b => b.SlotId);

        modelBuilder.Entity<BookingHistory>()
            .HasIndex(h => h.BookingId);

        modelBuilder.Entity<Booking>()
            .Property(b => b.Status)
            .HasConversion<string>();

        modelBuilder.Entity<BookingHistory>()
            .Property(h => h.FromStatus)
            .HasConversion<string>();

        modelBuilder.Entity<BookingHistory>()
            .Property(h => h.ToStatus)
            .HasConversion<string>();

        // SQLite has no timezone-aware type. All DateTimes are stored as UTC,
        // so mark them as Utc when reading them back (otherwise Kind is
        // Unspecified and JSON output loses the trailing "Z").
        var utcConverter = new ValueConverter<DateTime, DateTime>(
            v => v.ToUtc(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties()
                         .Where(p => p.ClrType == typeof(DateTime)))
            {
                property.SetValueConverter(utcConverter);
            }
        }
    }
}