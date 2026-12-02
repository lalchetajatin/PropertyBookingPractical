namespace PropertyBooking.Api.Models;

public class ShowingSlot
{
    public int Id { get; set; }

    public int PropertyId { get; set; }

    public DateTime StartsAt { get; set; }

    public int DurationMinutes { get; set; }

    public int Capacity { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}