using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PropertyBooking.Tests;

/// <summary>
/// Fires many booking requests at the same slot simultaneously and checks
/// that the slot is never overbooked.
/// </summary>
public class BookingConcurrencyTests :
    IClassFixture<FileSqliteWebApplicationFactory>
{
    private readonly HttpClient _client;

    public BookingConcurrencyTests(FileSqliteWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<(int SlotId, int PropertyId)> CreateSlotAsync(int capacity)
    {
        var propertyId = Random.Shared.Next(10000, 99999);

        var response = await _client.PostAsJsonAsync("/slots", new
        {
            propertyId,
            startsAt = DateTime.UtcNow.AddDays(2),
            durationMinutes = 30,
            capacity
        });

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (json.GetProperty("id").GetInt32(), propertyId);
    }

    /// <summary>
    /// Sends all requests at once: every task waits on the same gate, then
    /// the gate is opened so they race each other.
    /// </summary>
    private async Task<HttpStatusCode[]> BookInParallelAsync(
        int slotId,
        IEnumerable<(string Email, int PartySize)> bookings)
    {
        var gate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = bookings.Select(async b =>
        {
            await gate.Task;

            var response = await _client.PostAsJsonAsync(
                $"/slots/{slotId}/bookings",
                new { renterEmail = b.Email, partySize = b.PartySize });

            return response.StatusCode;
        }).ToList();

        gate.SetResult();

        return await Task.WhenAll(tasks);
    }

    private async Task<int> GetAvailableSeatsAsync(int propertyId)
    {
        var json = await _client.GetFromJsonAsync<JsonElement>(
            $"/slots?propertyId={propertyId}");

        return json.GetProperty("data")[0]
            .GetProperty("availableSeats").GetInt32();
    }

    [Fact]
    public async Task ParallelBookings_ForLastSeats_ShouldNotOverbook()
    {
        // 20 renters race for 5 seats.
        var (slotId, propertyId) = await CreateSlotAsync(capacity: 5);

        var results = await BookInParallelAsync(
            slotId,
            Enumerable.Range(1, 20).Select(i => ($"racer{i}@example.com", 1)));

        Assert.Equal(5, results.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(15, results.Count(s => s == HttpStatusCode.Conflict));
        Assert.All(results, s =>
            Assert.Contains(s, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));

        Assert.Equal(0, await GetAvailableSeatsAsync(propertyId));
    }

    [Fact]
    public async Task ParallelBookings_WithLargerParties_ShouldNeverExceedCapacity()
    {
        // 10 parties of 3 race for 10 seats: only 3 can fit (9 seats), 1 left over.
        var (slotId, propertyId) = await CreateSlotAsync(capacity: 10);

        var results = await BookInParallelAsync(
            slotId,
            Enumerable.Range(1, 10).Select(i => ($"party{i}@example.com", 3)));

        Assert.Equal(3, results.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(7, results.Count(s => s == HttpStatusCode.Conflict));

        Assert.Equal(1, await GetAvailableSeatsAsync(propertyId));
    }

    [Fact]
    public async Task ParallelBookings_BySameRenter_ShouldCreateOnlyOne()
    {
        // The same renter double-clicks 10 times: only one active booking allowed.
        var (slotId, propertyId) = await CreateSlotAsync(capacity: 20);

        var results = await BookInParallelAsync(
            slotId,
            Enumerable.Range(1, 10).Select(_ => ("same.renter@example.com", 1)));

        Assert.Equal(1, results.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(9, results.Count(s => s == HttpStatusCode.Conflict));

        Assert.Equal(19, await GetAvailableSeatsAsync(propertyId));
    }
}
