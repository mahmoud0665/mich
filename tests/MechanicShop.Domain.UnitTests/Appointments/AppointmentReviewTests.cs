using AwesomeAssertions;
using MechanicShop.Domain.Appointments;
namespace MechanicShop.Domain.UnitTests.Appointments;

public sealed class AppointmentReviewTests
{
    private static AppointmentRequest Request() => AppointmentRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)).Value;
    [Fact]
    public void Approve_StoresDecision_AndCannotBeRepeated()
    {
        var request = Request(); var work = Guid.NewGuid();
        request.Reserve(480, 60, Guid.NewGuid(), 0);
        request.Review(true, work, "manager", "Confirmed").IsSuccess.Should().BeTrue();
        request.Status.Should().Be(AppointmentRequestStatus.Approved);
        request.WorkOrderId.Should().Be(work); request.ReviewedBy.Should().Be("manager");
        request.Review(false, null, "other", "No").IsError.Should().BeTrue();
        request.Status.Should().Be(AppointmentRequestStatus.Approved);
    }
    [Fact]
    public void Reject_ReleasesPendingStatus_AndLongNoteDoesNotMutate()
    {
        var request = Request();
        request.Review(false, null, "manager", new string('x', 501)).IsError.Should().BeTrue();
        request.Status.Should().Be(AppointmentRequestStatus.Pending);
        request.Review(false, null, "manager", "Choose another day").IsSuccess.Should().BeTrue();
        request.Status.Should().Be(AppointmentRequestStatus.Rejected); request.WorkOrderId.Should().BeNull();
    }
}
