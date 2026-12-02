using System.ComponentModel.DataAnnotations;

namespace PropertyBooking.Api.DTOs;

public class CreateBookingRequest
{
    [Required]
    [EmailAddress]
    public string RenterEmail { get; set; } = string.Empty;

    [Range(1, 6)]
    public int PartySize { get; set; }
}