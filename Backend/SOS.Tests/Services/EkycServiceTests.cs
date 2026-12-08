using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Moq;
using SOS.BLL.BackgroundJobs;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.DAL.Repositories.Implementations;
namespace SOS.Tests.Services;
[TestClass]
public sealed class EkycServiceTests
{
    [TestMethod]
    [TestCategory("UT229-01")]
    public async Task UT229_01_SubmitAsync_ValidSubmission_NotifiesOwnerOnce()
    {
        // Mục đích: xác minh VerifyIdentity_ValidSubmission_NotifiesOwnerOnce khi session hợp lệ và queue nhận job.
        // Arrange: session hợp lệ và queue nhận job. Act: gửi ba ảnh eKYC. Assert: chỉ một thông báo thành công dù gửi lặp.
        var user = Guid.NewGuid(); var id = Guid.NewGuid(); var queue = new EkycJobQueue();
        var realtime = new Mock<SOS.BLL.Services.Interfaces.INotificationRealtimePublisher>();
        repository.Setup(r => r.IsReadyAsync(default)).ReturnsAsync(true);
        repository.Setup(r => r.GetAsync(user, id, It.IsAny<DateTime>(), default)).ReturnsAsync(new EkycVerification { ProviderMode = "Mock" });
        repository.SetupSequence(r => r.ClaimAsync(user, id, It.IsAny<DateTime>(), default)).ReturnsAsync(true).ReturnsAsync(false);
        repository.Setup(r => r.RecordSubmissionNoticeAsync(user, id, It.IsAny<DateTime>(), default)).ReturnsAsync(new Notification {
            NotificationId = Guid.NewGuid(), NotificationType = "identity_submitted", Title = "Identity verification request submitted",
            Content = "You have successfully submitted your identity verification request.", TargetId = id });
        var service = new EkycService(repository.Object, new MockEkycProvider(), queue, Options.Create(new EkycOptions()), TimeProvider.System, realtime: realtime.Object);
        using var images = new EkycImages(new([1], "front.jpg", "image/jpeg"), new([2], "back.jpg", "image/jpeg"), new([3], "selfie.jpg", "image/jpeg"));
        Assert.IsTrue(await service.SubmitAsync(user, id, images, default));
        Assert.IsFalse(await service.SubmitAsync(user, id, images, default));
        repository.Verify(r => r.RecordSubmissionNoticeAsync(user, id, It.IsAny<DateTime>(), default), Times.Once);
        realtime.Verify(r => r.PublishToUserAsync(user, It.Is<SOS.BLL.DTOs.Notifications.NotificationResponse>(n => n.NotificationType == "identity_submitted"), default), Times.Once);
        queue.Clear();
    }

    [TestMethod]
    [TestCategory("UT229-02")]
    public async Task UT229_02_SubmitAsync_FullQueue_DoesNotClaimSuccess()
    {
        // Mục đích: xác minh VerifyIdentity_FullQueue_DoesNotClaimSuccess khi queue đã đầy.
        // Arrange: queue đã đầy. Act: gửi ảnh eKYC. Assert: báo bận và không gửi thông báo thành công.
        var user = Guid.NewGuid(); var id = Guid.NewGuid(); var queue = new EkycJobQueue();
        using var images = new EkycImages(new([1], "front.jpg", "image/jpeg"), new([2], "back.jpg", "image/jpeg"), new([3], "selfie.jpg", "image/jpeg"));
        queue.TryEnqueue(new EkycJob(user, Guid.NewGuid(), images));
        repository.Setup(r => r.IsReadyAsync(default)).ReturnsAsync(true);
        repository.Setup(r => r.GetAsync(user, id, It.IsAny<DateTime>(), default)).ReturnsAsync(new EkycVerification { ProviderMode = "Mock" });
        repository.Setup(r => r.ClaimAsync(user, id, It.IsAny<DateTime>(), default)).ReturnsAsync(true);
        var service = new EkycService(repository.Object, new MockEkycProvider(), queue, Options.Create(new EkycOptions()), TimeProvider.System);
        await Assert.ThrowsExactlyAsync<EkycStateException>(() => service.SubmitAsync(user, id, images, default));
        repository.Verify(r => r.RecordSubmissionNoticeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
        queue.Clear();
    }

    private readonly Mock<IEkycRepository> repository = new();
    private EkycService Service() => new(repository.Object,new MockEkycProvider(),new EkycJobQueue(),Options.Create(new EkycOptions()),TimeProvider.System);
    [TestMethod]
    [TestCategory("UT228-01")]
    public async Task UT228_01_GetAsync_MockSession_DoesNotClaimVerified()
    {
        // Mục đích: xác minh VerifyIdentity_MockSession_DoesNotClaimVerified khi session Mock và bản cũ đã approved.
        // Arrange: session Mock và bản cũ đã approved. Act: xem trạng thái. Assert: session giả lập không xác nhận danh tính.
        var owner=Guid.NewGuid();repository.Setup(r=>r.IsReadyAsync(default)).ReturnsAsync(true);
        repository.Setup(r=>r.GetAsync(owner,null,It.IsAny<DateTime>(),default)).ReturnsAsync(new EkycVerification {
            ProviderMode="Mock",ProcessingState="completed",CheckOutcome="DemoOnly",DecisionState="demo_only",Status="pending" });
        repository.Setup(r=>r.IsVerifiedAsync(owner,default)).ReturnsAsync(true);
        Assert.IsFalse((await Service().GetAsync(owner,null,default))!.IsVerified);
    }
    [TestMethod]
    [TestCategory("UT228-02")]
    public async Task UT228_02_GetAsync_ForeignSession_RejectsLookup()
    {
        // Mục đích: xác minh VerifyIdentity_ForeignSession_RejectsLookup khi ID session của người dùng khác.
        // Arrange: ID session của người dùng khác. Act: xem trạng thái. Assert: không trả session ngoài phạm vi chủ sở hữu.
        repository.Setup(r => r.IsReadyAsync(default)).ReturnsAsync(true);
        var user = Guid.NewGuid(); var foreign = Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(user,foreign,default));
        repository.Verify(r => r.GetAsync(user,foreign,It.IsAny<DateTime>(),default),Times.Once);
    }
    [TestMethod]
    [TestCategory("BR034-01")]
    [TestCategory("UT227-01")]
    public async Task UT227_01_EkycService_ConsentIsRequiredAndDuplicateClaimsDoNotEnqueueAnotherJob_ConsentIsRequiredAndDuplicateClaimsDoNotEnqueueAnotherJob()
    {
        repository.Setup(r => r.IsReadyAsync(default)).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ArgumentException>(()=>Service().CreateAsync(Guid.NewGuid(),new(Guid.NewGuid(),false,EkycService.ConsentVersion),default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(()=>Service().CreateAsync(Guid.NewGuid(),new(Guid.NewGuid(),true,EkycService.ConsentVersion,"VNPT"),default));
        var user = Guid.NewGuid(); var id = Guid.NewGuid();
        repository.Setup(r=>r.GetAsync(user,id,It.IsAny<DateTime>(),default)).ReturnsAsync(new EkycVerification { ProviderMode="Mock" });
        repository.Setup(r=>r.ClaimAsync(user,id,It.IsAny<DateTime>(),default)).ReturnsAsync(false);
        using var images = new EkycImages(new([1],"front.jpg","image/jpeg"),new([2],"back.jpg","image/jpeg"),new([3],"selfie.jpg","image/jpeg"));
        Assert.IsFalse(await Service().SubmitAsync(user,id,images,default));
        repository.Verify(r=>r.CompleteAsync(It.IsAny<Guid>(),It.IsAny<Guid>(),It.IsAny<EkycProviderResult>(),It.IsAny<DateTime>(),It.IsAny<CancellationToken>()),Times.Never);
    }
    [TestMethod]
    [TestCategory("UT227-02")]
    public void UT227_02_EkycService_OnlyCompletedPassedVnptCanVerifyAndOldResultsCannotComplete_OnlyCompletedPassedVnptCanVerifyAndOldResultsCannotComplete()
    {
        var row = new EkycVerification { VerificationId=Guid.NewGuid(),ProviderMode="Mock",ProcessingState="completed",DecisionState="pending",CheckOutcome="Passed",
            StepResults=JsonSerializer.Serialize(EkycVerdicts.StepNames.Select(n=>new EkycStepResult(n,n=="ocr"?"Extracted":"Passed"))) };
        Assert.IsFalse(EkycSessionRules.CanVerify(row)); row.ProviderMode="VNPT"; Assert.IsTrue(EkycSessionRules.CanVerify(row));
        row.CheckOutcome="Inconclusive"; Assert.IsFalse(EkycSessionRules.CanVerify(row)); row.CheckOutcome="Passed"; Assert.IsTrue(EkycSessionRules.CanVerify(row));
        row.SafeErrorCode="PROVIDER_TIMEOUT"; Assert.IsFalse(EkycSessionRules.CanVerify(row)); row.SafeErrorCode=null;
        row.StepResults="[]"; Assert.IsFalse(EkycSessionRules.CanVerify(row));
        row.ProcessingState="processing"; row.LeaseExpiresAt=DateTime.UtcNow.AddMinutes(1);
        Assert.IsFalse(EkycSessionRules.CanComplete(row,Guid.NewGuid(),DateTime.UtcNow));
        row.LeaseExpiresAt=DateTime.UtcNow.AddMinutes(-1); Assert.IsFalse(EkycSessionRules.CanComplete(row,row.VerificationId,DateTime.UtcNow));
    }
    [TestMethod]
    [TestCategory("UT383-01")]
    public void UT383_01_EkycStoredSummary_ModelPersistsFingerprintAndSanitizedSessionMetadata_ModelPersistsFingerprintAndSanitizedSessionMetadata()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>().UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused",o=>o.UseNetTopologySuite()).Options);
        var entity = db.Model.FindEntityType(typeof(EkycVerification))!;
        Assert.IsNull(entity.FindProperty("StepResults"));
        Assert.IsNull(entity.FindProperty("ProviderMode"));
        Assert.IsNotNull(entity.FindProperty("DocumentReference"));
        var fingerprintIndex = entity.GetIndexes().Single(index =>
            index.Properties.Count == 1 && index.Properties[0].Name == nameof(EkycVerification.DocumentFingerprint));
        Assert.IsTrue(fingerprintIndex.IsUnique);
        Assert.IsFalse(entity.GetProperties().Any(p=>p.Name is "FrontImage" or "SelfieImage" or "OcrData"));
        var sql = db.EkycVerifications.Take(1).ToQueryString();
        Assert.IsFalse(sql.Contains("provider_mode")); Assert.IsFalse(sql.Contains("step_results"));

    }

    [TestMethod]
    [TestCategory("UT229-03")]
    public async Task UT229_03_SubmitAsync_VnptDraftWithOldConsentCannotSubmitPhotos_VnptDraftWithOldConsentCannotSubmitPhotos()
    {
        var owner = Guid.NewGuid();
        var id = Guid.NewGuid();
        repository.Setup(r => r.IsReadyAsync(default)).ReturnsAsync(true);
        repository.Setup(r => r.GetAsync(owner, id, It.IsAny<DateTime>(), default)).ReturnsAsync(new EkycVerification
        {
            ProviderMode = "VNPT", ProcessingState = "draft", ConsentVersion = "old-notice"
        });
        var provider = new Mock<IEkycProvider>();
        provider.SetupGet(p => p.Mode).Returns("VNPT");
        var service = new EkycService(repository.Object, provider.Object, new EkycJobQueue(),
            Options.Create(new EkycOptions()), TimeProvider.System);
        using var images = new EkycImages(new([1], "front.jpg", "image/jpeg"),
            new([2], "back.jpg", "image/jpeg"), new([3], "selfie.jpg", "image/jpeg"));

        await Assert.ThrowsExactlyAsync<EkycStateException>(() => service.SubmitAsync(owner, id, images, default));
        repository.Verify(r => r.ClaimAsync(owner, id, It.IsAny<DateTime>(), default), Times.Never);
    }
    [TestMethod]
    [TestCategory("UT383-02")]
    public void UT383_02_EkycStoredSummary_SafeSummaryRoundTripsWithoutChangingSchemaOrLegacyReferences_SafeSummaryRoundTripsWithoutChangingSchemaOrLegacyReferences()
    {
        var row = new EkycVerification { ProviderMode="Mock", ProcessingState="completed", DecisionState="demo_only", CheckOutcome="DemoOnly", ClientRequestId=Guid.NewGuid(), StepResults="[]" };
        EkycStoredSummary.Save(row);
        var restored = new EkycVerification { DocumentReference=row.DocumentReference };
        EkycStoredSummary.Load(restored);
        Assert.AreEqual("Mock",restored.ProviderMode); Assert.AreEqual(row.ClientRequestId,restored.ClientRequestId);
        Assert.IsFalse(EkycSessionRules.CanVerify(restored));
        var old = new EkycVerification { DocumentReference="existing-reference", Status="approved" };
        EkycStoredSummary.Load(old); Assert.AreEqual("existing-reference",old.DocumentReference); Assert.AreEqual("Legacy",old.ProviderMode);
        var broken = new EkycVerification { DocumentReference="sos-ekyc-summary/v1:{", Status="pending" };
        EkycStoredSummary.Load(broken); Assert.AreEqual("Inconclusive",broken.CheckOutcome); Assert.IsFalse(EkycSessionRules.CanVerify(broken));
    }

    [TestMethod]
    [TestCategory("UT227-03")]
    public async Task UT227_03_EkycService_VnptConfigurationAdvertisesAutomaticApprovalAndApprovedRecordIsVerified_VnptConfigurationAdvertisesAutomaticApprovalAndApprovedRecordIsVerified()
    {
        var provider = new Mock<IEkycProvider>(); provider.SetupGet(p=>p.Mode).Returns("VNPT");
        repository.Setup(r=>r.IsReadyAsync(default)).ReturnsAsync(true);
        var service = new EkycService(repository.Object,provider.Object,new EkycJobQueue(),Options.Create(new EkycOptions()),TimeProvider.System);
        Assert.IsTrue((await service.ConfigurationAsync(default)).AutoApprove);
        Assert.IsFalse((await Service().ConfigurationAsync(default)).AutoApprove);
        var owner=Guid.NewGuid();
        repository.Setup(r=>r.GetAsync(owner,null,It.IsAny<DateTime>(),default)).ReturnsAsync(new EkycVerification {
            ProviderMode="VNPT", ProcessingState="completed", CheckOutcome="Passed", DecisionState="approved", Status="approved" });
        repository.Setup(r=>r.IsVerifiedAsync(owner,default)).ReturnsAsync(true);
        var result=await service.GetAsync(owner,null,default);
        Assert.IsTrue(result!.IsVerified); Assert.AreEqual("approved",result.DecisionState);
    }

}
