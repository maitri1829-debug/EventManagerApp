using EventManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.ToTable("Bookings");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        b.Ignore(x => x.IsActive);

        // Database-level guarantee against duplicate registrations: one ACTIVE booking per user per event.
        b.HasIndex(x => new { x.EventId, x.UserId })
            .IsUnique()
            .HasFilter("[Status] <> 'Cancelled'");
        b.HasIndex(x => x.UserId);

        b.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
