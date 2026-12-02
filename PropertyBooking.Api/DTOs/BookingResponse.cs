using PropertyBooking.Api.Models;

namespace PropertyBooking.Api.DTOs;

public class BookingResponse
{
    public int Id { get; set; }
    public int SlotId { get; set; }
    public string RenterEmail { get; set; } = string.Empty;
    public int PartySize { get; set; }
    public BookingStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}