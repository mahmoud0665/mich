using MechanicShop.Api.Common;
using MechanicShop.Application.Common.Interfaces;
using MechanicShop.Application.Features.Appointments;
using MechanicShop.Application.Features.Employees;
using MechanicShop.Domain.Appointments;
using MechanicShop.Domain.Common.Results;
using MechanicShop.Domain.Notifications;
using MechanicShop.Domain.Notifications.Enums;
using MechanicShop.Domain.WorkOrders;
using MechanicShop.Domain.WorkOrders.Enums;
using Microsoft.EntityFrameworkCore;

namespace MechanicShop.Api.Features.Appointments;

public static class AppointmentReviewEndpoints
{
    public sealed record Decision(bool Approve, string? Note, Guid? ServiceTaskId = null);
    public static IEndpointRouteBuilder MapAppointmentReviewEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/appointment-requests/availability", async (DateOnly date, Guid? serviceTaskId, Guid? vehicleId, IAppDbContext db, IUser user, HttpContext http, CancellationToken ct) =>
        {
            if (vehicleId is not null && !await db.Vehicles.AnyAsync(v => v.Id == vehicleId && !v.IsArchived && db.Customers.Any(c => c.Id == v.CustomerId && c.UserId == user.UserId), ct))
                return Error.Forbidden("Vehicle_NotOwned", "Choose one of your active vehicles.").ToProblem(http);
            var result = await AppointmentAvailability.GetAsync(db, date, serviceTaskId, ct, vehicleId: vehicleId);
            return result.IsError ? result.TopError.ToProblem(http) : Results.Ok(result.Value.GroupBy(s => s.StartsAtMinute).Select(g => new { startsAtMinute = g.Key, durationMinutes = g.First().DurationMinutes }));
        }).RequireAuthorization(Policies.IsCustomer);
        endpoints.MapPost("/api/appointment-requests/{id:guid}/review", Review).RequireAuthorization(Policies.IsStaff);
        return endpoints;
    }
    private static async Task<IResult> Review(Guid id, Decision decision, IAppDbContext db, IUser user, HttpContext http, CancellationToken ct)
    {
        var request = await db.AppointmentRequests.Include(r => r.Vehicle).FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return Error.NotFound("Appointment_NotFound", "Request not found.").ToProblem(http);
        var scope = await StaffScope.ResolveMineAsync(db, user, ct);
        if (scope.IsError) return scope.TopError.ToProblem(http);
        if (scope.Value.TechnicianId is { } technician && request.TechnicianId != technician)
            return Error.Forbidden("Appointment_NotAssigned", "Only the assigned technician or a manager may review this request.").ToProblem(http);
        if (request.Status != AppointmentRequestStatus.Pending) return Error.Conflict("Appointment_Reviewed", "This request has already been reviewed.").ToProblem(http);
        if (decision.Note?.Length > 500) return Error.Validation("Appointment_Note", "Decision note must be at most 500 characters.").ToProblem(http);
        Guid? workOrderId = null;
        if (decision.Approve)
        {
            if (request.Vehicle is null || request.Vehicle.IsArchived) return Error.Conflict("Appointment_Vehicle", "Vehicle is no longer available.").ToProblem(http);
            var serviceId = request.ServiceTaskId ?? decision.ServiceTaskId;
            if (serviceId is null) return Error.Validation("Appointment_Service", "Select an inspection service before approving.").ToProblem(http);
            var options = await AppointmentAvailability.GetAsync(db, request.PreferredDate, serviceId, ct, request.Id, request.VehicleId);
            if (options.IsError) return options.TopError.ToProblem(http);
            var slot = options.Value.FirstOrDefault(s => (request.StartsAtMinute == null || s.StartsAtMinute == request.StartsAtMinute) && (request.TechnicianId == null || s.TechnicianId == request.TechnicianId) && (request.Spot == null || s.Spot == request.Spot));
            if (slot is null) return Error.Conflict("Appointment_Unavailable", "The requested slot is no longer available. Reject it and ask the customer to choose another time.").ToProblem(http);
            var service = await db.ServiceTasks.FirstAsync(s => s.Id == serviceId, ct);
            var job = WorkOrder.Create(Guid.NewGuid(), request.VehicleId, [service], request.PreferredDate, slot.StartsAtMinute, (Spot)slot.Spot, slot.TechnicianId);
            if (job.IsError) return job.TopError.ToProblem(http);
            request.Reserve(slot.StartsAtMinute, slot.DurationMinutes, slot.TechnicianId, slot.Spot);
            db.WorkOrders.Add(job.Value); workOrderId = job.Value.Id;
            var assignment = Notification.ForStaff(Guid.NewGuid(), "Appointment approved", $"{request.Vehicle.LicensePlate} approved for {request.PreferredDate:yyyy-MM-dd} at {WorkDay.FormatMinute(slot.StartsAtMinute)}.", NotificationCategory.Assignments, workOrderId, DateTimeOffset.UtcNow);
            if (assignment.IsError) return assignment.TopError.ToProblem(http);
            db.Notifications.Add(assignment.Value);
        }
        var reviewed = request.Review(decision.Approve, workOrderId, user.UserId!, decision.Note);
        if (reviewed.IsError) return reviewed.TopError.ToProblem(http);
        var notice = Notification.ForCustomer(Guid.NewGuid(), request.CustomerId, decision.Approve ? "Appointment confirmed" : "Appointment declined", $"Your appointment on {request.PreferredDate:yyyy-MM-dd} {(request.StartsAtMinute is { } minute ? WorkDay.FormatMinute(minute) : "")} was {(decision.Approve ? "confirmed" : "declined")}. {request.DecisionNote}", NotificationCategory.Requests, workOrderId, DateTimeOffset.UtcNow);
        if (notice.IsError) return notice.TopError.ToProblem(http);
        db.Notifications.Add(notice.Value); await db.SaveChangesAsync(ct);
        return Results.Ok(new { request.Id, request.Status, workOrderId });
    }
}
