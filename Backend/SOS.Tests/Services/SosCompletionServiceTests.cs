using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosCompletionServiceTests
{
    [TestMethod]
    [DataRow("unrecognized", 0, "Select a valid reason for continuing the SOS.",
        DisplayName = "UT183_02_ContinueAssistance_UnknownReason_SkipsDependencies")]
    [DataRow("other", 1001, "The description cannot exceed 1000 characters.",
        DisplayName = "UT183_03_ContinueAssistance_DescriptionAboveLimit_SkipsDependencies")]
    public async Task ContinueAssistance_InvalidInput_SkipsDependencies(string reason, int length, string message)
    {
        // Arrange: Dùng các mock nghiêm ngặt để phát hiện mọi lời gọi trước khi xác thực đầu vào.
        var repository = new Mock<ISosCompletionRepository>(MockBehavior.Strict);
        var images = new Mock<IRescueCompletionImageStorage>(MockBehavior.Strict);
        var service = MakeService(repository, images);
        var request = new ContinueSosSupportRequest { Reason = reason, Description = new string('x', length) };

        // Act: Gửi yêu cầu tiếp tục hỗ trợ với lý do hoặc độ dài không hợp lệ.
        var error = await Assert.ThrowsExactlyAsync<RequestValidationException>(
            () => service.ContinueAsync(Guid.NewGuid(), Guid.NewGuid(), request));

        // Assert: Trả đúng lỗi xác thực và không đụng tới kho yêu cầu hay kho ảnh.
        Assert.AreEqual(message, error.Message);
        repository.VerifyNoOtherCalls();
        images.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT183-04")]
    public async Task UT183_04_ContinueAssistance_DescriptionAtLimit_ReachesDecisionRepository()
    {
        // Arrange: Tạo mô tả đúng 1.000 ký tự và mô phỏng một xung đột tại kho yêu cầu.
        var sosId = Guid.NewGuid();
        var requesterId = Guid.NewGuid();
        var description = new string('x', 1000);
        var repository = new Mock<ISosCompletionRepository>(MockBehavior.Strict);
        var images = new Mock<IRescueCompletionImageStorage>(MockBehavior.Strict);
        repository.Setup(item => item.DecideAsync(sosId, requesterId, true, "other", description, null,
                It.IsAny<DateTime>(), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("Confirmation has already been decided."));
        var service = MakeService(repository, images);

        // Act: Gửi lý do và mô tả có khoảng trắng ở hai đầu.
        var error = await Assert.ThrowsExactlyAsync<ConflictException>(() => service.ContinueAsync(sosId, requesterId,
            new ContinueSosSupportRequest { Reason = " other ", Description = $" {description} " }));

        // Assert: Nội dung sau khi cắt khoảng trắng đến kho đúng một lần và xung đột được chuyển đúng loại.
        Assert.AreEqual("Confirmation has already been decided.", error.Message);
        repository.Verify(item => item.DecideAsync(sosId, requesterId, true, "other", description, null,
            It.IsAny<DateTime>(), CancellationToken.None), Times.Once);
        images.VerifyNoOtherCalls();
    }

    private static SosCompletionService MakeService(Mock<ISosCompletionRepository> repository,
        Mock<IRescueCompletionImageStorage> images) => new(repository.Object,
        new Mock<INotificationRepository>(MockBehavior.Strict).Object,
        new Mock<IStaffRepository>(MockBehavior.Strict).Object,
        new Mock<INotificationRealtimePublisher>(MockBehavior.Strict).Object,
        images.Object, null, TimeProvider.System, NullLogger<SosCompletionService>.Instance);
}
