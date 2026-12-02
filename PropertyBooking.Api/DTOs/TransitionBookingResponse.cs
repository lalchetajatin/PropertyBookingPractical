using PropertyBooking.Api.Models;

namespace PropertyBooking.Api.DTOs;

public class TransitionBookingResponse
{
    public int Id { get; set; }

    public int SlotId { get; set; }

    public string RenterEmail { get; set; } = string.Empty;

    public int PartySize { get; set; }

    public string Status { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public string Actor { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }
}