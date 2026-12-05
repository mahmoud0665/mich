using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using MechanicShop.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MechanicShop.Api.IntegrationTests;

// These capacity/roster scenarios require an isolated database, not other suites' bookings.
public sealed class BookingWorkflowTests(ApiDbFactory factory) : IClassFixture<ApiDbFactory>
{
    private static async Task<string> Login(HttpClient client, string email, string password)
    {
        var result = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, TestContext.Current.CancellationToken);
        result.StatusCode.Should().Be(HttpStatusCode.OK, await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)); return (await result.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("accessToken").GetString()!;
    }
    private static Task<HttpResponseMessage> Send(HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        var req = new HttpRequestMessage(method, path); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) req.Content = JsonContent.Create(body); return client.SendAsync(req, TestContext.Current.CancellationToken);
    }
    [Fact]
    public async Task FullSlot_IsHidden_RejectsWithoutNotice_AndDeclineReleasesCapacity()
    {
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        string manager = await Login(client, "manager@mechanicshop.test", "ManagerP@ss1");
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(55).ToString("yyyy-MM-dd");
        var customers = new List<(Guid CustomerId, Guid VehicleId, string Token)>();
        for (int i = 0; i < 4; i++) customers.Add(await TestCustomerFactory.RegisterWithVehicleAsync(client, manager, "Capacity", "capacity", "Toyota", "Corolla", "CAP", "1HGCR2F59JA5"));
        for (int i = 0; i < 3; i++)
        {
            var sent = await Send(client, customers[i].Token, HttpMethod.Post, "/api/appointment-requests", new { vehicleId = customers[i].VehicleId, preferredDate = day, startsAtMinute = 480 });
            sent.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        int before = await db.Notifications.CountAsync(ct);
        var closed = await Send(client, customers[3].Token, HttpMethod.Post, "/api/appointment-requests", new { vehicleId = customers[3].VehicleId, preferredDate = day, startsAtMinute = 480 });
        closed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await db.Notifications.CountAsync(ct)).Should().Be(before);
        (await db.AppointmentRequests.CountAsync(r => r.VehicleId == customers[3].VehicleId, ct)).Should().Be(0);
        var availability = await Send(client, customers[3].Token, HttpMethod.Get, $"/api/appointment-requests/availability?date={day}");
        var slots = await availability.Content.ReadFromJsonAsync<JsonElement>(ct);
        slots.EnumerateArray().Any(r => r.GetProperty("startsAtMinute").GetInt32() == 480).Should().BeFalse();
        var pending = await db.AppointmentRequests.AsNoTracking().FirstAsync(r => r.VehicleId == customers[0].VehicleId, ct);
        (await Send(client, manager, HttpMethod.Post, $"/api/appointment-requests/{pending.Id}/review", new { approve = false, note = "Please choose another time" })).EnsureSuccessStatusCode();
        var reopened = await Send(client, customers[3].Token, HttpMethod.Get, $"/api/appointment-requests/availability?date={day}");
        (await reopened.Content.ReadFromJsonAsync<JsonElement>(ct)).EnumerateArray().Any(r => r.GetProperty("startsAtMinute").GetInt32() == 480).Should().BeTrue();
        (await db.Notifications.AnyAsync(n => n.CustomerId == customers[0].CustomerId && n.Title == "Appointment declined", ct)).Should().BeTrue();
        (await Send(client, manager, HttpMethod.Post, $"/api/appointment-requests/{pending.Id}/review", new { approve = false })).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task FailedStaffCreation_RollsBackIdentityAccount()
    {
        using var client = factory.CreateClient(); var ct = TestContext.Current.CancellationToken;
        string manager = await Login(client, "manager@mechanicshop.test", "ManagerP@ss1");
        string email = $"invalid-staff-{Guid.NewGuid():N}@test.dev";
        (await Send(client, manager, HttpMethod.Post, "/api/users/staff", new { email, password = "Passw0rd!", fullName = "X", role = "Technician" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Users.AnyAsync(u => u.Email == email, ct)).Should().BeFalse();
    }

    [Fact]
    public async Task CustomerVehicle_Availability_Review_AndRoleBoundaries()
    {
        using var client = factory.CreateClient();
        string manager = await Login(client, "manager@mechanicshop.test", "ManagerP@ss1");
        string suffix = Guid.NewGuid().ToString("N"); string email = $"flow-{suffix}@test.dev";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "Passw0rd!", fullName = "Booking Customer", phoneNumber = "01000000000" }, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        string customer = await Login(client, email, "Passw0rd!");
        var vehicle = await Send(client, customer, HttpMethod.Post, "/api/customers/me/vehicles", new { make = "Toyota", model = "Corolla", year = 2022, licensePlate = "B" + suffix[..6], vin = "1HGCR2F59JA5" + suffix[..5].ToUpperInvariant() });
        vehicle.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid vehicleId = (await vehicle.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("vehicleId").GetGuid();
        (await Send(client, customer, HttpMethod.Post, "/api/users/staff", new { email = "bad@test.dev", password = "Passw0rd!", fullName = "Bad", role = "Technician" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(client, customer, HttpMethod.Post, "/api/employees", new { fullName = "Bad", role = 0 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(45).ToString("yyyy-MM-dd");
        var available = await Send(client, customer, HttpMethod.Get, $"/api/appointment-requests/availability?date={day}"); available.EnsureSuccessStatusCode();
        int minute = (await available.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken))[0].GetProperty("startsAtMinute").GetInt32();
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        int before = await db.Notifications.CountAsync(TestContext.Current.CancellationToken);
        var invalid = await Send(client, customer, HttpMethod.Post, "/api/appointment-requests", new { vehicleId, preferredDate = day, startsAtMinute = 0 });
        invalid.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await db.Notifications.CountAsync(TestContext.Current.CancellationToken)).Should().Be(before);
        var payload = new { vehicleId, preferredDate = day, startsAtMinute = minute };
        var simultaneous = await Task.WhenAll(Send(client, customer, HttpMethod.Post, "/api/appointment-requests", payload), Send(client, customer, HttpMethod.Post, "/api/appointment-requests", payload));
        simultaneous.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        simultaneous.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
        var mine = await Send(client, customer, HttpMethod.Get, "/api/appointment-requests/mine");
        var row = (await mine.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken))[0]; var requestId = row.GetProperty("appointmentRequestId").GetGuid();
        var technicianId = row.GetProperty("technicianId").GetGuid();
        var techEmail = $"tech-{suffix}@test.dev";
        var provision = await Send(client, manager, HttpMethod.Post, "/api/users/staff", new { email = techEmail, password = "Passw0rd!", fullName = "Workflow Technician " + suffix[..6], role = "Technician", employeeId = technicianId }); provision.EnsureSuccessStatusCode();
        string tech = await Login(client, techEmail, "Passw0rd!");
        (await Send(client, tech, HttpMethod.Post, "/api/users/staff", new { email = "other@test.dev", password = "Passw0rd!", fullName = "Other", role = "Technician" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(client, tech, HttpMethod.Delete, $"/api/employees/{technicianId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(client, customer, HttpMethod.Post, $"/api/appointment-requests/{requestId}/review", new { approve = true })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(client, tech, HttpMethod.Put, $"/api/users/technicians/{technicianId}", new { fullName = "Changed" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(client, manager, HttpMethod.Put, $"/api/users/technicians/{technicianId}", new { fullName = "Renamed Tech " + suffix[..6] })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var service = await db.ServiceTasks.FirstAsync(TestContext.Current.CancellationToken);
        var approved = await Send(client, tech, HttpMethod.Post, $"/api/appointment-requests/{requestId}/review", new { approve = true, serviceTaskId = service.Id, note = "See you soon" }); approved.EnsureSuccessStatusCode();
        var repeat = await Send(client, manager, HttpMethod.Post, $"/api/appointment-requests/{requestId}/review", new { approve = true, serviceTaskId = service.Id }); repeat.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var updated = await db.AppointmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId, TestContext.Current.CancellationToken);
        ((int)updated.Status).Should().Be(1); updated.WorkOrderId.Should().NotBeNull();
        (await db.Notifications.AnyAsync(n => n.CustomerId == updated.CustomerId && n.Title == "Appointment confirmed", TestContext.Current.CancellationToken)).Should().BeTrue();
        var unlinked = await Send(client, manager, HttpMethod.Post, "/api/users/staff", new { email = $"other-{suffix}@test.dev", password = "Passw0rd!", fullName = "Other Technician " + suffix[..6], role = "Technician" }); unlinked.EnsureSuccessStatusCode();
        string other = await Login(client, $"other-{suffix}@test.dev", "Passw0rd!");
        (await Send(client, other, HttpMethod.Post, $"/api/appointment-requests/{requestId}/review", new { approve = false })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}

