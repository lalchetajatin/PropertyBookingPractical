
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace PropertyBooking.Tests;

public class BookingApiTests :
    IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public BookingApiTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<int> CreateSlotAsync(int capacity)
    {
        var request = new
        {
            propertyId = Random.Shared.Next(10000, 99999),
            startsAt = DateTime.UtcNow.AddDays(2),
            durationMinutes = 30,
            capacity = capacity
        };

        var response = await _client.PostAsJsonAsync(
            "/slots", request);

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        return json.GetProperty("id").GetInt32();
    }

    private async Task<HttpResponseMessage> CreateBookingAsync(
        int slotId,
        string email,
        int partySize)
    {
        var request = new
        {
            renterEmail = email,
            partySize = partySize
        };

        return await _client.PostAsJsonAsync(
            $"/slots/{slotId}/bookings", request);
    }

    [Fact]
    public async Task CreateBooking_ShouldReturn201()
    {
        var slotId = await CreateSlotAsync(10);

        var response = await CreateBookingAsync(
            slotId, "renter1@example.com", 2);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DuplicateActiveBooking_ShouldReturn409()
    {
        var slotId = await CreateSlotAsync(10);

        var firstResponse = await CreateBookingAsync(
            slotId, "renter@example.com", 2);

        var secondResponse = await CreateBookingAsync(
            slotId, "renter@example.com", 2);

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task BookingExceedingCapacity_ShouldReturn409()
    {
        var slotId = await CreateSlotAsync(2);

        var firstResponse = await CreateBookingAsync(
            slotId, "first@example.com", 2);

        var secondResponse = await CreateBookingAsync(
            slotId, "second@example.com", 1);

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task CancelledBooking_ShouldAllowNewBooking()
    {
        var slotId = await CreateSlotAsync(10);

        var bookingResponse = await CreateBookingAsync(
            slotId, "renter@example.com", 2);

        var bookingJson = await bookingResponse.Content
            .ReadFromJsonAsync<JsonElement>();

        var bookingId = bookingJson.GetProperty("id").GetInt32();

        var transitionRequest = new
        {
            to = "Cancelled",
            reason = "Renter requested cancellation",
            actor = "renter"
        };

        var transitionResponse = await _client.PostAsJsonAsync(
            $"/bookings/{bookingId}/transitions",
            transitionRequest);

        Assert.Equal(HttpStatusCode.OK, transitionResponse.StatusCode);

        var newBookingResponse = await CreateBookingAsync(
            slotId, "renter@example.com", 2);

        Assert.Equal(
            HttpStatusCode.Created,
            newBookingResponse.StatusCode);
    }

    [Fact]
    public async Task GetSlots_ShouldReturnPagedResponse()
    {
        var propertyId = Random.Shared.Next(10000, 99999);

        var slotRequest = new
        {
            propertyId,
            startsAt = DateTime.UtcNow.AddDays(3),
            durationMinutes = 30,
            capacity = 10
        };

        var createResponse = await _client.PostAsJsonAsync(
            "/slots", slotRequest);

        createResponse.EnsureSuccessStatusCode();

        var response = await _client.GetAsync(
            $"/slots?propertyId={propertyId}&page=1&pageSize=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("page", out _));
        Assert.True(json.TryGetProperty("pageSize", out _));
        Assert.True(json.TryGetProperty("totalCount", out _));
        Assert.True(json.TryGetProperty("totalPages", out _));
        Assert.True(json.TryGetProperty("data", out _));
    }

    [Fact]
    public async Task AlreadyCancelledBooking_ShouldReturn409()
    {
        var slotId = await CreateSlotAsync(10);

        var bookingResponse = await CreateBookingAsync(
            slotId, "canceltest@example.com", 2);

        var bookingJson = await bookingResponse.Content
            .ReadFromJsonAsync<JsonElement>();

        var bookingId = bookingJson.GetProperty("id").GetInt32();

        var transitionRequest = new
        {
            to = "Cancelled",
            reason = "Cancellation test",
            actor = "renter"
        };

        // First cancellation should succeed
        var firstTransition = await _client.PostAsJsonAsync(
            $"/bookings/{bookingId}/transitions", transitionRequest);

        Assert.Equal(HttpStatusCode.OK, firstTransition.StatusCode);

        // Second cancellation should fail
        var secondTransition = await _client.PostAsJsonAsync(
            $"/bookings/{bookingId}/transitions", transitionRequest);

        Assert.Equal(HttpStatusCode.Conflict, secondTransition.StatusCode);
    }
    [Fact]
    public async Task RenterCannotMarkBookingAsAttended_ShouldReturn403()
    {
        var slotId = await CreateSlotAsync(10);

        var bookingResponse = await CreateBookingAsync(
            slotId, "ownercheck@example.com", 2);

        var bookingJson = await bookingResponse.Content
            .ReadFromJsonAsync<JsonElement>();

        var bookingId = bookingJson.GetProperty("id").GetInt32();

        var transitionRequest = new
        {
            to = "Attended",
            reason = "Attendance check",
            actor = "renter"
        };

        var response = await _client.PostAsJsonAsync(
            $"/bookings/{bookingId}/transitions",
            transitionRequest);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
    [Fact]
    public async Task BookingHistory_ShouldReturnHistory()
    {
        var slotId = await CreateSlotAsync(10);

        var bookingResponse = await CreateBookingAsync(
            slotId, "historytest@example.com", 2);

        var bookingJson = await bookingResponse.Content
            .ReadFromJsonAsync<JsonElement>();

        var bookingId = bookingJson.GetProperty("id").GetInt32();

        var response = await _client.GetAsync(
            $"/bookings/{bookingId}/history");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var historyJson = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.True(historyJson.GetArrayLength() >= 1);
    }

    [Fact]
    public async Task CreateSlot_PastTimeWithOffset_ShouldReturn400()
    {
        // 2 hours in the past, expressed in +05:30 so the offset must be honoured.
        var pastWithOffset = DateTimeOffset.UtcNow.AddHours(-2)
            .ToOffset(TimeSpan.FromHours(5.5));

        var response = await _client.PostAsJsonAsync("/slots", new
        {
            propertyId = Random.Shared.Next(10000, 99999),
            startsAt = pastWithOffset,
            durationMinutes = 30,
            capacity = 5
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateSlot_WithOffset_ShouldStoreAndReturnUtc()
    {
        var propertyId = Random.Shared.Next(10000, 99999);
        var startsAt = new DateTimeOffset(
            DateTime.UtcNow.Year + 1, 1, 1, 10, 0, 0, TimeSpan.FromHours(5.5));

        var createResponse = await _client.PostAsJsonAsync("/slots", new
        {
            propertyId,
            startsAt,
            durationMinutes = 30,
            capacity = 5
        });
        createResponse.EnsureSuccessStatusCode();

        var json = await _client.GetFromJsonAsync<JsonElement>(
            $"/slots?propertyId={propertyId}");

        var returned = json.GetProperty("data")[0]
            .GetProperty("startsAt").GetString()!;

        Assert.EndsWith("Z", returned);
        Assert.Equal(startsAt.UtcDateTime, DateTimeOffset.Parse(returned).UtcDateTime);
    }

    [Fact]
    public async Task CreateBooking_ShouldReturnStatusAsString()
    {
        var slotId = await CreateSlotAsync(10);

        var response = await CreateBookingAsync(
            slotId, "enumtest@example.com", 1);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Confirmed", json.GetProperty("status").GetString());
    }
}
