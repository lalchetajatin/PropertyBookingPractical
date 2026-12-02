using System.ComponentModel.DataAnnotations;

namespace PropertyBooking.Api.DTOs;

public class GetSlotsRequest
{
    public int? PropertyId { get; set; }

    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
}