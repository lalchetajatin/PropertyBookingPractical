namespace PropertyBooking.Api.Models;

public class Booking
{
    public int Id { get; set; }

    public int SlotId { get; set; }

    public string RenterEmail { get; set; } = string.Empty;

    public int PartySize { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ShowingSlot? Slot { get; set; }
}