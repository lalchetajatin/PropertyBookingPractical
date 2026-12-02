using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PropertyBooking.Api.Data;
using PropertyBooking.Api.DTOs;
using PropertyBooking.Api.Models;

namespace PropertyBooking.Api.Controllers;

[ApiController]
[Route("slots/{slotId:int}/bookings")]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _context;

    public BookingsController(AppDbContext context)
    {
        _context = context;
    }




    [HttpPost("/slots/{slotId:int}/bookings")]
    public async Task<ActionResult<BookingResponse>> CreateBooking(
        int slotId,
        [FromBody] CreateBookingRequest request)
    {
        await _context.Database.OpenConnectionAsync();

        try
        {
            var connection = (SqliteConnection)
                _context.Database.GetDbConnection();

            // Acquire SQLite write lock before checking capacity.
            await using var sqliteTransaction =
                connection.BeginTransaction(deferred: false);

            using var efTransaction =
                _context.Database.UseTransaction(sqliteTransaction);

            var slot = await _context.ShowingSlots
                .FirstOrDefaultAsync(s => s.Id == slotId);

            if (slot == null)
            {
                return NotFound(new
                {
                    message = "Showing slot not found."
                });
            }

            if (slot.StartsAt <= DateTime.UtcNow)
            {
                return BadRequest(new
                {
                    message = "Cannot book a showing slot that has already started."
                });
            }

            var renterEmail = request.RenterEmail.Trim().ToLowerInvariant();

            var existingBooking = await _context.Bookings
                .AnyAsync(b =>
                    b.SlotId == slotId &&
                    b.RenterEmail.ToLower() == renterEmail &&
                    b.Status == BookingStatus.Confirmed);

            if (existingBooking)
            {
                return Conflict(new
                {
                    message = "This renter already has an active booking for this showing slot."
                });
            }

            var bookedSeats = await _context.Bookings
                .Where(b =>
                    b.SlotId == slotId &&
                    b.Status == BookingStatus.Confirmed)
                .SumAsync(b => (int?)b.PartySize) ?? 0;

            if (bookedSeats + request.PartySize > slot.Capacity)
            {
                return Conflict(new
                {
                    message = "Not enough available seats for this booking."
                });
            }

            var now = DateTime.UtcNow;

            var booking = new Booking
            {
                SlotId = slotId,
                RenterEmail = renterEmail,
                PartySize = request.PartySize,
                Status = BookingStatus.Confirmed,
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var history = new BookingHistory
            {
                BookingId = booking.Id,
                FromStatus = null,
                ToStatus = BookingStatus.Confirmed,
                Reason = "Booking created",
                Actor = "renter",
                ChangedAt = now
            };

            _context.BookingHistories.Add(history);
            await _context.SaveChangesAsync();

            var response = new BookingResponse
            {
                Id = booking.Id,
                SlotId = booking.SlotId,
                RenterEmail = booking.RenterEmail,
                PartySize = booking.PartySize,
                Status = booking.Status,
                CreatedAt = booking.CreatedAt
            };

            await efTransaction!.CommitAsync();

            return StatusCode(StatusCodes.Status201Created, response);
        }
        finally
        {
            _context.Database.CloseConnection();
        }
    }


    [HttpPost("/bookings/{id:int}/transitions")]
    public async Task<ActionResult<TransitionBookingResponse>> TransitionBooking(
        int id,
        [FromBody] TransitionBookingRequest request)
    {
        var booking = await _context.Bookings
            .Include(b => b.Slot)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (booking == null)
        {
            return NotFound(new
            {
                message = "Booking not found."
            });
        }

        // Validate input.
        if (string.IsNullOrWhiteSpace(request.Actor))
        {
            return BadRequest(new
            {
                message = "Actor is required."
            });
        }

        if (string.IsNullOrWhiteSpace(request.To))
        {
            return BadRequest(new
            {
                message = "Target status is required."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "Reason is required."
            });
        }

        var actor = request.Actor.Trim().ToLowerInvariant();
        var targetStatusText = request.To.Trim();

        if (actor != "owner" && actor != "renter")
        {
            return BadRequest(new
            {
                message = "Actor must be owner or renter."
            });
        }

        if (!Enum.TryParse<BookingStatus>(
            targetStatusText,
            true,
            out var newStatus))
        {
            return BadRequest(new
            {
                message = "Invalid booking status."
            });
        }

        // Only Confirmed bookings can transition.
        if (booking.Status != BookingStatus.Confirmed)
        {
            return Conflict(new
            {
                message = "Only Confirmed bookings can be transitioned."
            });
        }

        var slotStartTime = booking.Slot!.StartsAt;
        var now = DateTime.UtcNow;

        if (newStatus == BookingStatus.Cancelled)
        {
            if (slotStartTime <= now)
            {
                return Conflict(new
                {
                    message = "Cancellation is allowed only before the slot starts."
                });
            }
        }
        else if (newStatus == BookingStatus.Attended ||
                 newStatus == BookingStatus.NoShow)
        {
            if (actor != "owner")
            {
                return StatusCode(403, new
                {
                    message = "Only the owner can mark a booking as Attended or NoShow."
                });
            }

            if (slotStartTime > now)
            {
                return Conflict(new
                {
                    message = "Attended or NoShow can only be marked after the slot starts."
                });
            }
        }
        else
        {
            return Conflict(new
            {
                message = "Unsupported status transition."
            });
        }

        var oldStatus = booking.Status;

        booking.Status = newStatus;
        booking.UpdatedAt = now;

        var history = new BookingHistory
        {
            BookingId = booking.Id,
            FromStatus = oldStatus,
            ToStatus = newStatus,
            Reason = request.Reason.Trim(),
            Actor = actor,
            ChangedAt = now
        };

        _context.BookingHistories.Add(history);

        await _context.SaveChangesAsync();

        var response = new TransitionBookingResponse
        {
            Id = booking.Id,
            SlotId = booking.SlotId,
            RenterEmail = booking.RenterEmail,
            PartySize = booking.PartySize,
            Status = booking.Status.ToString(),
            Reason = history.Reason,
            Actor = actor,
            UpdatedAt = booking.UpdatedAt
        };

        return Ok(response);
    }

    [HttpGet("/bookings/{id:int}/history")]
    public async Task<IActionResult> GetBookingHistory(int id)
    {
        // Check whether booking exists
        var bookingExists = await _context.Bookings
            .AnyAsync(b => b.Id == id);

        if (!bookingExists)
        {
            return NotFound(new
            {
                message = "Booking not found."
            });
        }

        // Get booking history
        var history = await _context.BookingHistories
            .Where(h => h.BookingId == id)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .Select(h => new
            {
                h.Id,
                h.BookingId,
                FromStatus = h.FromStatus.HasValue
                    ? h.FromStatus.Value.ToString()
                    : null,
                ToStatus = h.ToStatus.ToString(),
                h.Reason,
                h.Actor,
                h.ChangedAt
            })
            .ToListAsync();

        return Ok(history);
    }
}
