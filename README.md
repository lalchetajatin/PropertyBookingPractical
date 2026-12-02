# Property Showing Booking API

A small HTTP API that lets property owners publish showing slots and lets renters book seats on them.

## Technology stack

- **C# / .NET 8**, ASP.NET Core Web API (controllers)
- **Entity Framework Core 8** with **SQLite**
- **Swagger / OpenAPI** for API documentation
- **xUnit** with `WebApplicationFactory` for integration tests

---

## Project structure

```text
PropertyBookingPractical/
├── PropertyBooking.sln
├── README.md
├── PropertyBooking.Api/
│   ├── Controllers/
│   │   ├── SlotsController.cs          POST /slots, GET /slots
│   │   └── BookingsController.cs       bookings, transitions, history
│   ├── Models/                         EF Core entities + BookingStatus enum
│   ├── DTOs/                           Request/response contracts with validation
│   ├── Data/
│   │   ├── AppDbContext.cs             Relationships, indexes, enum→string, UTC converter
│   │   └── AppDbContextFactory.cs      Design-time factory for `dotnet ef`
│   ├── Common/
│   │   └── DateTimeExtensions.cs       Normalises incoming times to UTC
│   ├── Migrations/                     EF Core schema migrations
│   ├── Properties/launchSettings.json
│   ├── appsettings.json
│   ├── PropertyBooking.Api.http        Sample requests for every endpoint
│   └── Program.cs                      Startup: DI, SQLite, JSON options, migrations, Swagger
└── PropertyBooking.Tests/                    xUnit test project
    ├── CustomWebApplicationFactory.cs        Test host with in-memory SQLite
    ├── FileSqliteWebApplicationFactory.cs    Test host with temp-file SQLite (concurrency tests)
    ├── BookingApiTests.cs                    Endpoint, booking and transition rule tests
    └── BookingConcurrencyTests.cs            Parallel booking / overbooking tests
```

---

## How to run

Prerequisite: the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

From the solution root:

```bash
dotnet restore
dotnet build
dotnet run --project PropertyBooking.Api
```

- On startup, the API applies the EF Core migrations automatically and creates the SQLite file `PropertyBooking.Api/propertybooking.db`.
- Swagger UI is available at `http://localhost:<port>/swagger` in the Development environment. Use the port printed by `dotnet run`.
- `PropertyBooking.Api/PropertyBooking.Api.http` contains ready-made sample requests for every endpoint, including the main error cases. They can be run from Visual Studio, or from VS Code with the REST Client extension.
- To reset the data, stop the API and delete `propertybooking.db` along with its `-wal` and `-shm` files.

## How to run the tests

```bash
dotnet test
```

Run this from the repository root; the solution includes both the API and test projects. There are 14 tests, and all pass.

---

## Persistence

**SQLite**, through EF Core (`Microsoft.EntityFrameworkCore.Sqlite`).

- The schema is managed with EF Core migrations (`PropertyBooking.Api/Migrations`).
- Tests use SQLite as well:
  - an **in-memory** SQLite database for the endpoint and rule tests (fast and isolated)
  - a **temporary SQLite file** for the concurrency tests (see below)

---

## Endpoints

| Method | Route | Description | Success |
|---|---|---|---|
| POST | `/slots` | Create a showing slot | 201 |
| GET | `/slots` | List slots with filtering, pagination and seats remaining | 200 |
| POST | `/slots/{id}/bookings` | Book seats on a slot | 201 |
| POST | `/bookings/{id}/transitions` | Change a booking's status | 200 |
| GET | `/bookings/{id}/history` | Get a booking's status history | 200 |

### Create a showing slot: `POST /slots`

```json
{
  "propertyId": 1,
  "startsAt": "2027-01-01T10:00:00Z",
  "durationMinutes": 30,
  "capacity": 5
}
```

Validation:
- `propertyId` must be greater than zero.
- `startsAt` must be in the future. Times with an offset are converted to UTC; times without one are treated as UTC.
- `durationMinutes` must be between 15 and 120.
- `capacity` must be between 1 and 20.
- A second slot for the same property at the same start time is rejected with 409.

### List slots: `GET /slots`

| Parameter | Description |
|---|---|
| `propertyId` | Filter by property (optional) |
| `from` | Only slots starting at or after this time (optional) |
| `to` | Only slots starting at or before this time (optional) |
| `page` | Page number, default 1 |
| `pageSize` | Items per page, default 10, maximum 100 |

Example: `GET /slots?propertyId=1&from=2027-01-01T00:00:00Z&page=1&pageSize=10`

Returns every slot that matches the filters, including fully booked ones, ordered by start time. Each slot includes `availableSeats`, and the response includes `page`, `pageSize`, `totalCount` and `totalPages`.

### Book a slot: `POST /slots/{id}/bookings`

```json
{
  "renterEmail": "renter@example.com",
  "partySize": 2
}
```

Validation:
- `renterEmail` must be a valid email address.
- `partySize` must be between 1 and 6.
- The slot must exist (404) and must not have started (400).
- There must be enough seats left (409).
- The renter must not already have an active booking on this slot (409).

New bookings are created with status `Confirmed`.

### Change a booking's status: `POST /bookings/{id}/transitions`

```json
{
  "to": "Cancelled",
  "reason": "Plans changed",
  "actor": "renter"
}
```

| Current status | New status | Allowed actor | Condition |
|---|---|---|---|
| Confirmed | Cancelled | owner or renter | Before the slot starts |
| Confirmed | Attended | owner | After the slot starts |
| Confirmed | NoShow | owner | After the slot starts |

`Cancelled`, `Attended` and `NoShow` are final. Any other transition is rejected with 409. `to`, `reason` and `actor` are all required.

### Get booking history: `GET /bookings/{id}/history`

Returns every status change in order, including the creation (`fromStatus: null → Confirmed`):

```json
[
  {
    "id": 1,
    "bookingId": 1,
    "fromStatus": null,
    "toStatus": "Confirmed",
    "reason": "Booking created",
    "actor": "renter",
    "changedAt": "2026-12-02T10:00:00Z"
  },
  {
    "id": 2,
    "bookingId": 1,
    "fromStatus": "Confirmed",
    "toStatus": "Cancelled",
    "reason": "Plans changed",
    "actor": "renter",
    "changedAt": "2026-12-02T11:30:00Z"
  }
]
```

### Error responses

| Code | When |
|---|---|
| 400 | Invalid input: validation failures, a start time not in the future, an unknown status or actor, invalid paging, `from` later than `to`, booking a slot that has already started |
| 403 | A renter tries to mark a booking `Attended` or `NoShow` (owner-only action) |
| 404 | The slot or booking does not exist |
| 409 | A business rule blocks the request: not enough seats left, the renter already has an active booking on the slot, a transition the rules don't allow, or a duplicate slot for the same property and start time |

---

## Business rules

- A slot can never have more booked seats than its capacity. Only `Confirmed` bookings use seats.
- A renter can hold only one **active** (`Confirmed`) booking per slot. Emails are compared after trimming and lower-casing.
- Status changes follow the transitions table above. Only `Confirmed` bookings can change, which is what makes the other three states final.
- Cancelling frees the seats, and the renter may book the same slot again.
- Every change, including the initial creation, is written to `BookingHistory`.

---

## Design decisions

### Project structure
- **Controllers** (`SlotsController`, `BookingsController`) handle HTTP and the business rules.
- **Models** are the EF Core entities: `ShowingSlot`, `Booking`, `BookingHistory` and `BookingStatus`.
- **DTOs** are the request and response contracts, kept separate from the entities. Clients can't set server-owned fields such as `Id`, `Status` or `CreatedAt`, and the database can change without breaking the API.
- Input validation uses data annotations on the DTOs. `[ApiController]` returns 400 automatically when they fail.

### Seats remaining is calculated, not stored
`availableSeats = Capacity - SUM(PartySize of Confirmed bookings)`. That gives one source of truth that can't drift out of sync, and cancellations free seats without extra code. In `GET /slots`, the sum runs as a sub-query inside the single SQL query, so there is no separate query per slot (no N+1 problem). `Bookings.SlotId` is indexed.

### Concurrency: preventing overbooking
The booking endpoint does check-then-insert work: check for a duplicate renter, count the seats, then insert. If two requests ran those steps at the same time, both could see the same free seats and the slot would be overbooked.

The whole sequence therefore runs inside an **immediate SQLite transaction** (`BeginTransaction(deferred: false)`, i.e. `BEGIN IMMEDIATE`):

- The database write lock is taken **before** the seat count is read.
- Concurrent booking requests are processed one at a time. Each sees the committed result of the one before it, and a waiting request retries until the command timeout.
- **Trade-off:** SQLite allows a single writer, so all bookings are processed one at a time, not only those for the same slot. That is fine at this scale. On SQL Server or Postgres I would lock just the slot row (`UPDLOCK` / `SELECT ... FOR UPDATE`), or use a conditional atomic update on a `BookedSeats` column.

This is covered by automated tests that release 10–20 requests at the same moment. The tests fail when the transaction is removed: the slot gets overbooked and duplicate bookings appear.

### Time handling
All times are stored and compared in **UTC**.
- Incoming `startsAt`, `from` and `to` are normalised: values with an offset are converted, and values without one are treated as UTC.
- An EF Core value converter marks every `DateTime` read back from SQLite as UTC, so responses always end in `Z`.

### Other decisions
- **Status is stored as a string** in the database (`HasConversion<string>()`) and serialised as a string in JSON. Data stays readable, and reordering the enum can't corrupt it.
- **History is an append-only table,** a separate audit trail rather than just an updated status column.
- **`DeleteBehavior.Restrict`** on the relationships, so deleting a slot can't silently cascade away bookings and history.
- **Migrations are applied at startup** with `Database.Migrate()`, so the app runs with no manual database setup.

---

## Tests

| File | What it covers |
|---|---|
| `BookingApiTests.cs` | Integration tests through the full HTTP pipeline (`WebApplicationFactory`): creating a booking (201), duplicate active booking (409), capacity exceeded (409), cancelling frees seats and allows a re-book, transitions from a final state (409), renter cannot mark Attended (403), history endpoint, paged slot list, rejecting past start times sent with a timezone offset, UTC round-trip, status serialised as a string |
| `BookingConcurrencyTests.cs` | Parallel booking races against a file-based SQLite database: 20 renters for 5 seats (exactly 5 succeed), 10 parties of 3 for 10 seats (exactly 3 succeed), the same renter sending 10 requests at once (exactly 1 succeeds) |

There are two test factories because an in-memory SQLite database exists only while its single connection stays open. That forces every request onto one shared connection, which can't run parallel transactions. The concurrency tests therefore use a temporary database file, so each request gets its own connection, as in production.

---

## What I skipped / known limitations

- **Time-based transitions are not covered by tests:** Attended or NoShow after the start, and cancelling after the start. Slots must be created in the future and the code reads `DateTime.UtcNow` directly, so these paths can't be reached through the API in a test.
- **The `actor` field is trusted as sent.** There is no authentication, so a client could claim to be the owner.
- **Two concurrent transitions on the same booking** (for example, two cancels at once) could both succeed and write two history rows. There is no concurrency token on `Booking`.
- **Error formats are mixed.** Validation errors use `ProblemDetails`, while business-rule errors return `{ "message": "..." }`.
- **The 403 choice.** A renter marking Attended or NoShow returns 403 rather than 409. I treated it as a permission problem rather than a state conflict.

## What I'd do with more time

1. **Inject `TimeProvider`** (built into .NET 8) instead of calling `DateTime.UtcNow`, and use `FakeTimeProvider` in tests to cover every time-based transition rule.
2. **Move the business rules out of the controllers** into a domain method (`booking.TransitionTo(target, actor, now)`) or MediatR command handlers, with fast unit tests for the state machine that don't need HTTP.
3. **Add a filtered unique index** on `(SlotId, RenterEmail) WHERE Status = 'Confirmed'` as a database-level guarantee for the one-active-booking rule.
4. **Use `ProblemDetails` for every error,** plus global exception handling and structured logging.
5. **Move to SQL Server or Postgres** with row-level locking, so bookings for different slots don't block each other.
6. **Add unit tests** for every 400 and 404 case.

---

## AI use

I used an AI coding assistant (Claude Code) to review the finished project against the assignment brief and to test it.

**What it was used for**
- Reviewing the structure, the logic and the tests against each requirement in the brief.
- Running the test suite and sending manual requests to the running API for every endpoint and error case, including 20 simultaneous bookings on a 5-seat slot.

**What it found, and what was changed as a result**
- **A timezone bug.** A `startsAt` sent with an offset (for example `+05:30`) was compared to `DateTime.UtcNow` without converting it, so a slot that started 2 hours earlier was accepted. The fix normalises input to UTC and adds an EF value converter so dates read back as UTC. Two regression tests were added.
- **Inconsistent status format.** The booking endpoint returned `status` as a number (`0`), while the transition endpoint returned a string. The fix adds `JsonStringEnumConverter` and a test.
- **Automated concurrency tests.** The assistant wrote `BookingConcurrencyTests` and a file-based SQLite test factory. To check the tests weren't passing by luck, the booking transaction was temporarily removed: all three tests failed (overbooking and duplicate bookings appeared). The code was then restored.

**What I reviewed or decided myself**
- I kept the 403 response for a renter marking Attended or NoShow and documented the reasoning, although the AI pointed out that the brief suggests 409.
- I reviewed every change and can explain each one, in particular how the immediate transaction prevents overbooking.
