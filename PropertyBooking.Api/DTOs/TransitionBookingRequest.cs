
using System.ComponentModel.DataAnnotations;

namespace PropertyBooking.Api.DTOs;

public class TransitionBookingRequest
{
    [Required]
    public string To { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    public string Actor { get; set; } = string.Empty;
}