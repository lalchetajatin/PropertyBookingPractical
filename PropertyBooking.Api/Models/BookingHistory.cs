namespace PropertyBooking.Api.Models;

public class BookingHistory
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public BookingStatus? FromStatus { get; set; }

    public BookingStatus ToStatus { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Actor { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public Booking? Booking { get; set; }
}