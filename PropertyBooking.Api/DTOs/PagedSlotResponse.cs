namespace PropertyBooking.Api.DTOs;

public class PagedSlotResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }

    public List<SlotResponse> Data { get; set; } = new();
}