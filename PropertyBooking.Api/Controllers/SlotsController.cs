
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PropertyBooking.Api.Common;
using PropertyBooking.Api.Data;
using PropertyBooking.Api.DTOs;
using PropertyBooking.Api.Models;

namespace PropertyBooking.Api.Controllers;

[ApiController]
[Route("slots")]
public class SlotsController : ControllerBase
{
    private readonly AppDbContext _context;

    public SlotsController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<ActionResult<SlotResponse>> CreateSlot(
        [FromBody] CreateSlotRequest request)
    {
        var startsAtUtc = request.StartsAt.ToUtc();

        if (startsAtUtc <= DateTime.UtcNow)
        {
            return BadRequest(new
            {
                message = "Showing slot start time must be in the future."
            });
        }

        var duplicateExists = await _context.ShowingSlots
            .AnyAsync(s =>
                s.PropertyId == request.PropertyId &&
                s.StartsAt == startsAtUtc);

        if (duplicateExists)
        {
            return Conflict(new
            {
                message = "A showing slot already exists for this property at the same time."
            });
        }

        var slot = new ShowingSlot
        {
            PropertyId = request.PropertyId,
            StartsAt = startsAtUtc,
            DurationMinutes = request.DurationMinutes,
            Capacity = request.Capacity
        };

        _context.ShowingSlots.Add(slot);
        await _context.SaveChangesAsync();

        var response = new SlotResponse
        {
            Id = slot.Id,
            PropertyId = slot.PropertyId,
            StartsAt = slot.StartsAt,
            DurationMinutes = slot.DurationMinutes,
            Capacity = slot.Capacity,
            AvailableSeats = slot.Capacity,
            CreatedAt = slot.CreatedAt
        };

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet]
    public async Task<ActionResult<PagedSlotResponse>> GetSlots(
        [FromQuery] GetSlotsRequest request)
    {
        if (request.Page < 1)
            return BadRequest(new { message = "Page must be at least 1." });

        if (request.PageSize < 1 || request.PageSize > 100)
            return BadRequest(new { message = "Page size must be between 1 and 100." });

        var fromUtc = request.From?.ToUtc();
        var toUtc = request.To?.ToUtc();

        if (fromUtc.HasValue &&
            toUtc.HasValue &&
            fromUtc.Value > toUtc.Value)
        {
            return BadRequest(new
            {
                message = "'from' cannot be later than 'to'."
            });
        }

        var query = _context.ShowingSlots.AsQueryable();

        if (request.PropertyId.HasValue)
        {
            query = query.Where(s =>
                s.PropertyId == request.PropertyId.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(s =>
                s.StartsAt >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(s =>
                s.StartsAt <= toUtc.Value);
        }

        var totalCount = await query.CountAsync();

        var slots = await query
            .OrderBy(s => s.StartsAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(slot => new SlotResponse
            {
                Id = slot.Id,
                PropertyId = slot.PropertyId,
                StartsAt = slot.StartsAt,
                DurationMinutes = slot.DurationMinutes,
                Capacity = slot.Capacity,

                AvailableSeats = slot.Capacity -
                    (_context.Bookings
                        .Where(b =>
                            b.SlotId == slot.Id &&
                            b.Status == BookingStatus.Confirmed)
                        .Sum(b => (int?)b.PartySize) ?? 0),

                CreatedAt = slot.CreatedAt
            })
            .ToListAsync();

        var response = new PagedSlotResponse
        {
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(
                totalCount / (double)request.PageSize),
            Data = slots
        };

        return Ok(response);
    }
}
