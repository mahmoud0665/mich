using MechanicShop.Application.Common.Interfaces;
using MechanicShop.Domain.Appointments;
using MechanicShop.Domain.Common.Results;
using MechanicShop.Domain.Employees.Enums;
using MechanicShop.Domain.WorkOrders;
using MechanicShop.Domain.WorkOrders.Enums;
using Microsoft.EntityFrameworkCore;

namespace MechanicShop.Application.Features.Appointments;

public sealed record AvailableAppointment(int StartsAtMinute, int DurationMinutes, Guid TechnicianId, int Spot);
public static class AppointmentAvailability
{
    public static DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"));
    public static async Task<Result<List<AvailableAppointment>>> GetAsync(IAppDbContext db, DateOnly date, Guid? serviceId, CancellationToken ct, Guid? exclude = null, Guid? vehicleId = null)
    {
        var now = LocalNow;
        if (date < DateOnly.FromDateTime(now)) return Error.Validation("Appointment_Past", "Choose a current or future date.");
        int duration = 60;
        if (serviceId is not null)
        {
            var service = await db.ServiceTasks.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId, ct);
            if (service is null) return Error.NotFound("Service_NotFound", "Service does not exist.");
            duration = Math.Max(15, (int)service.EstimatedDurationInMins);
        }
        var technicians = await db.Employees.AsNoTracking().Where(e => e.Role == EmployeeRole.Technician).OrderBy(e => e.Id).Select(e => e.Id).ToListAsync(ct);
        var jobs = await db.WorkOrders.AsNoTracking().Include(w => w.ServiceTasks).Where(w => w.ScheduledDate == date && (w.State == WorkOrderState.Scheduled || w.State == WorkOrderState.InProgress)).ToListAsync(ct);
        var pending = await db.AppointmentRequests.AsNoTracking().Where(r => r.PreferredDate == date && r.Status == AppointmentRequestStatus.Pending && r.Id != exclude && r.StartsAtMinute != null).ToListAsync(ct);
        var slots = new List<AvailableAppointment>();
        for (int minute = WorkDay.OpensAtMinute; minute + duration <= WorkDay.ClosesAtMinute; minute += WorkDay.GridStepMinutes)
        {
            if (date == DateOnly.FromDateTime(now) && minute <= now.Hour * 60 + now.Minute) continue;
            foreach (var tech in technicians) for (int bay = 0; bay < 3; bay++)
            {
                bool occupied = jobs.Any(j => (j.TechnicianId == tech || (int)j.Spot == bay || (vehicleId != null && j.VehicleId == vehicleId)) && Overlap(minute, duration, j.StartsAtMinute, j.EndsAtMinute - j.StartsAtMinute))
                    || pending.Any(r => (r.TechnicianId == tech || r.Spot == bay || (vehicleId != null && r.VehicleId == vehicleId)) && Overlap(minute, duration, r.StartsAtMinute!.Value, r.DurationMinutes));
                if (!occupied) slots.Add(new(minute, duration, tech, bay));
            }
        }
        return slots;
    }
    public static bool Overlap(int start, int duration, int other, int otherDuration) => start < other + otherDuration && other < start + duration;
    public static async Task<bool> ConflictsPending(IAppDbContext db, WorkOrder order, CancellationToken ct)
    {
        var requests = await db.AppointmentRequests.AsNoTracking().Where(r => r.PreferredDate == order.ScheduledDate && r.Status == AppointmentRequestStatus.Pending && r.StartsAtMinute != null).ToListAsync(ct);
        return requests.Any(r => (r.TechnicianId == order.TechnicianId || r.Spot == (int)order.Spot || r.VehicleId == order.VehicleId) && Overlap(order.StartsAtMinute, order.EndsAtMinute - order.StartsAtMinute, r.StartsAtMinute!.Value, r.DurationMinutes));
    }
}

