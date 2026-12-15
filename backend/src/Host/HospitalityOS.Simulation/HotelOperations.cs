using System.Globalization;
using System.Text;
using System.Text.Json;
using HospitalityOS.Simulation.DemoTemplate;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Simulation;

/// <summary>How far a cleaning task is taken.</summary>
public enum CleaningTarget
{
    Leave,
    Started,
    Completed,
    Inspected,
}

/// <summary>A reservation the operations created: its id and the id of its (single) line.</summary>
public sealed record CreatedReservation(Guid Id, Guid LineId);

/// <summary>
/// Hotel operations as staff would do them, each one a real API call by the role that does it in a hotel.
/// Scenario-independent: the demo seed uses it today, the Hotel Day Simulator (task 3.11) builds its timed steps on it.
/// Operations whose effect other modules must have applied before the next step (out-of-order periods, the night audit)
/// wait for the outbox; otherwise call <see cref="SettleAsync"/> where a step reads what consumers write (cleaning tasks
/// after check-outs, the board at the end).
/// </summary>
public sealed partial class HotelOperations(SimulationApi api, OutboxQuiescence quiet, ILogger logger, HotelProfile hotel)
{
    private readonly SimulationActor _reception = hotel.Receptionist;

    public SimulationApi Api => api;

    /// <summary>The hotel these operations act in.</summary>
    public HotelProfile Hotel => hotel;

    /// <summary>Waits until every integration event so far has been handled by its consumers.</summary>
    public Task SettleAsync(CancellationToken cancellationToken) => quiet.WaitAsync(cancellationToken);

    /// <summary>Moves virtual time to a local date and time of the property (never backwards).</summary>
    public void At(DateOnly date, TimeOnly time) => api.Clock.AdvanceTo(hotel.At(date, time));

    public async Task<DateOnly> BusinessDateAsync(CancellationToken cancellationToken)
    {
        var day = await SimulationApi.RequireAsync(api.GetAsync(_reception, "/api/business-day", cancellationToken), "Reading the business date");
        return DateOnly.Parse(day.GetProperty("date").GetString()!, CultureInfo.InvariantCulture);
    }

    /// <summary>Books one room; <see langword="null"/> when the room type is sold out (logged, the run goes on).</summary>
    public async Task<CreatedReservation?> BookAsync(PlannedReservation booking, string stepKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(booking);
        var body = new
        {
            arrival = booking.Arrival,
            departure = booking.Departure,
            source = booking.Source,
            booker = new
            {
                firstName = booking.FirstName,
                lastName = booking.LastName,
                email = $"{Ascii(booking.FirstName)}.{Ascii(booking.LastName)}@example.com",
                phone = (string?)null,
                language = booking.Language,
                vipLevel = booking.VipLevel,
            },
            notes = (string?)null,
            lines = new[] { new { roomTypeId = hotel.RoomTypes[booking.RoomType], ratePlanId = booking.RatePlanId, adults = booking.Adults, children = booking.Children } },
            expectedArrivalTime = booking.ExpectedArrivalTime,
        };
        var response = await api.PostAsync(_reception, "/api/reservations", body, stepKey, cancellationToken);
        if (response.ErrorCode == "reservations.no_availability")
        {
            LogSoldOut(logger, booking.RoomType, booking.Arrival);
            return null;
        }

        var created = await SimulationApi.RequireAsync(Task.FromResult(response), $"Booking {booking.LastName} ({booking.Arrival})");
        return new CreatedReservation(created.GetProperty("id").GetGuid(), created.GetProperty("lines")[0].GetProperty("id").GetGuid());
    }

    public async Task CancelAsync(Guid reservationId, string stepKey, CancellationToken cancellationToken)
    {
        await SimulationApi.RequireAsync(api.PostAsync(_reception, $"/api/reservations/{reservationId}/cancellation", null, stepKey, cancellationToken), "Cancellation");
    }

    public async Task<SimulationResponse> AssignRoomAsync(Guid reservationId, Guid lineId, Guid roomId, CancellationToken cancellationToken)
    {
        var response = await api.PutAsync(_reception, $"/api/reservations/{reservationId}/lines/{lineId}/room", new { roomId, allowTypeChange = false }, cancellationToken);
        return response;
    }

    /// <summary>Assigns the first suggested room; <see langword="false"/> when no room of the type is free.</summary>
    public async Task<bool> AssignSuggestedRoomAsync(Guid reservationId, Guid lineId, CancellationToken cancellationToken)
    {
        var suggestions = await api.GetAsync(_reception, $"/api/reservations/{reservationId}/lines/{lineId}/room-suggestions", cancellationToken);
        if (!suggestions.IsSuccess || suggestions.Body.GetArrayLength() == 0)
        {
            return false;
        }

        return (await AssignRoomAsync(reservationId, lineId, suggestions.Body[0].GetProperty("roomId").GetGuid(), cancellationToken)).IsSuccess;
    }

    public async Task<SimulationResponse> CheckInAsync(Guid reservationId, Guid lineId, string stepKey, CancellationToken cancellationToken)
    {
        var response = await api.PostAsync(_reception, "/api/stays", new { reservationId, lineId, overrideReason = (string?)null }, stepKey, cancellationToken);
        return response;
    }

    /// <summary>
    /// Checks the arrival in; if its room cannot take the guest (out of order, taken), the front desk gives it the first
    /// suggested room instead and tries once more. <see langword="false"/> when the guest could not be checked in.
    /// </summary>
    public async Task<bool> ArriveAsync(Guid reservationId, Guid lineId, bool hasRoom, string stepKey, CancellationToken cancellationToken)
    {
        if (!hasRoom && !await AssignSuggestedRoomAsync(reservationId, lineId, cancellationToken))
        {
            return false;
        }

        var checkedIn = await CheckInAsync(reservationId, lineId, stepKey, cancellationToken);
        if (checkedIn.IsSuccess)
        {
            return true;
        }

        await api.DeleteAsync(_reception, $"/api/reservations/{reservationId}/lines/{lineId}/room", cancellationToken);
        if (!await AssignSuggestedRoomAsync(reservationId, lineId, cancellationToken))
        {
            LogNotCheckedIn(logger, reservationId, checkedIn.ErrorCode);
            return false;
        }

        var retried = await CheckInAsync(reservationId, lineId, stepKey + "/moved", cancellationToken);
        if (!retried.IsSuccess)
        {
            LogNotCheckedIn(logger, reservationId, retried.ErrorCode);
        }

        return retried.IsSuccess;
    }

    /// <summary>Settles the folio by card and checks the guest out (F6: the balance must be zero).</summary>
    public async Task CheckOutAsync(Guid stayId, string stepKey, CancellationToken cancellationToken)
    {
        var folio = await SimulationApi.RequireAsync(api.GetAsync(_reception, $"/api/folios?stayId={stayId}", cancellationToken), "Reading the folio");
        var balance = folio.GetProperty("balance");
        // Amounts travel as strings (decimal(19,4), no binary floating point on the way).
        var amount = balance.GetProperty("amount");
        if (decimal.Parse(amount.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture) > 0)
        {
            await SimulationApi.RequireAsync(
                api.PostAsync(
                    _reception,
                    $"/api/folios/{folio.GetProperty("id").GetGuid()}/payments",
                    new { amount = new { amount, currency = balance.GetProperty("currency").GetString() }, method = "Card", reference = (string?)null },
                    stepKey + "/payment",
                    cancellationToken),
                "Payment at check-out");
        }

        await SimulationApi.RequireAsync(api.PostAsync(_reception, $"/api/stays/{stayId}/check-out", null, stepKey, cancellationToken), "Check-out");
    }

    /// <summary>Stays in house now (optionally only those due out on <paramref name="departure"/>).</summary>
    public async Task<IReadOnlyList<JsonElement>> InHouseAsync(DateOnly? departure, CancellationToken cancellationToken)
    {
        var path = departure is { } date ? $"/api/stays?departure={date:yyyy-MM-dd}" : "/api/stays";
        return [.. (await SimulationApi.RequireAsync(api.GetAsync(_reception, path, cancellationToken), "Listing in-house stays")).EnumerateArray()];
    }

    /// <summary>Confirmed reservations arriving on <paramref name="date"/>.</summary>
    public async Task<IReadOnlyList<JsonElement>> ArrivalsAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var path = $"/api/reservations?arrivalFrom={date:yyyy-MM-dd}&arrivalTo={date:yyyy-MM-dd}&status=Confirmed";
        return [.. (await SimulationApi.RequireAsync(api.GetAsync(_reception, path, cancellationToken), "Listing arrivals")).EnumerateArray()];
    }

    /// <summary>Room types with at least <paramref name="minimum"/> rooms left for the stay (codes).</summary>
    public async Task<IReadOnlyList<string>> AvailableTypesAsync(DateOnly arrival, DateOnly departure, int minimum, CancellationToken cancellationToken)
    {
        var response = await api.GetAsync(_reception, $"/api/availability?arrival={arrival:yyyy-MM-dd}&departure={departure:yyyy-MM-dd}&adults=1&children=0", cancellationToken);
        return response.IsSuccess
            ? [.. response.Body.GetProperty("roomTypes").EnumerateArray().Where(type => type.GetProperty("available").GetInt32() >= minimum).Select(type => type.GetProperty("code").GetString()!)]
            : [];
    }

    /// <summary>
    /// Takes every open cleaning task as far as <paramref name="target"/> decides: the housekeeper claims, starts and
    /// completes, the supervisor inspects.
    /// </summary>
    public async Task HousekeepingAsync(Func<JsonElement, CleaningTarget> target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        var tasks = await SimulationApi.RequireAsync(api.GetAsync(hotel.HousekeepingSupervisor, "/api/housekeeping/tasks", cancellationToken), "Listing cleaning tasks");
        foreach (var task in tasks.EnumerateArray().ToList())
        {
            await AdvanceTaskAsync(task, target(task), cancellationToken);
        }
    }

    public async Task AdvanceTaskAsync(JsonElement task, CleaningTarget target, CancellationToken cancellationToken)
    {
        var id = task.GetProperty("id").GetGuid();
        var status = task.GetProperty("status").GetString();
        var awaiting = task.GetProperty("awaitingInspection").GetBoolean();
        if (target == CleaningTarget.Leave)
        {
            return;
        }

        if (status == "Open")
        {
            status = await StepAsync(hotel.Housekeeper, $"/api/housekeeping/tasks/{id}/claim", null, "Claiming a cleaning task", cancellationToken);
        }

        if (status == "Assigned")
        {
            status = await StepAsync(hotel.Housekeeper, $"/api/housekeeping/tasks/{id}/start", null, "Starting a cleaning task", cancellationToken);
        }

        if (target >= CleaningTarget.Completed && status == "InProgress")
        {
            var completed = await SimulationApi.RequireAsync(
                api.PostAsync(hotel.Housekeeper, $"/api/housekeeping/tasks/{id}/completion", null, null, cancellationToken), "Completing a cleaning task");
            status = completed.GetProperty("status").GetString();
            awaiting = completed.GetProperty("awaitingInspection").GetBoolean();
        }

        if (target == CleaningTarget.Inspected && status == "Completed" && awaiting)
        {
            await StepAsync(hotel.HousekeepingSupervisor, $"/api/housekeeping/tasks/{id}/inspection", new { result = "Passed", notes = (string?)null }, "Inspecting a room", cancellationToken);
        }
    }

    /// <summary>The maintenance supervisor reports a work order and takes the room out of order or out of service.</summary>
    public async Task StartPeriodAsync(PlannedPeriod period, string stepKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(period);
        var roomId = hotel.RoomId(period.Room);
        var order = await SimulationApi.RequireAsync(
            api.PostAsync(
                hotel.MaintenanceSupervisor,
                "/api/work-orders",
                new { roomId, location = (string?)null, category = period.Category, priority = "High", description = period.Reason },
                stepKey + "/work-order",
                cancellationToken),
            "Reporting a work order");
        await SimulationApi.RequireAsync(
            api.PostAsync(
                hotel.MaintenanceSupervisor,
                "/api/maintenance/periods",
                new { roomId, state = period.State, from = period.StartOn, to = period.Until, reason = period.Reason, workOrderId = order.GetProperty("id").GetGuid() },
                stepKey,
                cancellationToken),
            $"Taking room {period.Room} out ({period.State})");
        await quiet.WaitAsync(cancellationToken);
    }

    /// <summary>The front office manager runs the night audit of the current business date (F8–F10).</summary>
    public async Task NightAuditAsync(string stepKey, CancellationToken cancellationToken)
    {
        var run = await SimulationApi.RequireAsync(api.PostAsync(hotel.FrontOfficeManager, "/api/night-audits", null, stepKey, cancellationToken), "Night audit");
        await quiet.WaitAsync(cancellationToken);
        if (run.GetProperty("status").GetString() != "Completed")
        {
            throw new SimulationStepException($"Night audit of {run.GetProperty("businessDate").GetString()} did not complete: {run.GetProperty("lastError")}");
        }
    }

    private async Task<string?> StepAsync(SimulationActor actor, string path, object? body, string what, CancellationToken cancellationToken)
    {
        var result = await SimulationApi.RequireAsync(api.PostAsync(actor, path, body, null, cancellationToken), what);
        return result.GetProperty("status").GetString();
    }

    private static string Ascii(string name)
    {
        var folded = name.Replace('ı', 'i').Replace('İ', 'I').Normalize(NormalizationForm.FormD);
        return new string([.. folded.Where(char.IsAsciiLetter)]).ToLowerInvariant();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "No {RoomType} left for arrival {Arrival}; booking skipped")]
    private static partial void LogSoldOut(ILogger logger, string roomType, DateOnly arrival);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reservation {ReservationId} could not be checked in ({Error})")]
    private static partial void LogNotCheckedIn(ILogger logger, Guid reservationId, string? error);
}
