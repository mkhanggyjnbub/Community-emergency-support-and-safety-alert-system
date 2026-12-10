using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Contacts;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ContactServiceTests
{
    // Chức năng UC-4.1 View Contacts. Mục đích: kiểm tra chủ sở hữu có một liên hệ đầy đủ trường; kết quả mong đợi: chỉ truy vấn đúng chủ sở hữu và trả các trường liên hệ đã chuẩn hóa.
    // Arrange: chuẩn bị chủ sở hữu có một liên hệ đầy đủ trường; Act: gọi GetContactsAsync của ContactService; Assert: chỉ truy vấn đúng chủ sở hữu và trả các trường liên hệ đã chuẩn hóa.
    [TestCategory("UT017-01")]
    [TestMethod]
    [TestCategory("UT017-01")]
    public async Task UT017_01_GetContactsAsync_OwnerWithOneContact_ReturnsMappedFields()
    {
        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var contact = new Contact
        {
            ContactId = Guid.NewGuid(),
            OwnerUserId = ownerId,
            ContactName = "Emergency contact",
            PhoneNumber = "+84901234567",
            Email = "contact@example.test",
            NotifyOnSos = true,
            ShareLocation = true,
            CallEnabled = true,
            PriorityOrder = 2,
            UpdatedAt = DateTime.UtcNow
        };
        var repository = new ContactRepositoryStub([contact]);
        var service = new ContactService(repository);

        var result = await service.GetContactsAsync(ownerId);

        Assert.AreEqual(ownerId, repository.RequestedOwnerId);
        Assert.HasCount(1, result);
        Assert.AreEqual(contact.ContactId, result[0].ContactId);
        Assert.AreEqual(contact.ContactName, result[0].ContactName);
        Assert.AreEqual("0901234567", result[0].PhoneNumber);
        Assert.AreEqual(contact.Email, result[0].Email);
        Assert.IsTrue(result[0].NotifyOnSos);
        Assert.IsTrue(result[0].ShareLocation);
        Assert.AreEqual(2, result[0].PriorityOrder);
        Assert.AreNotEqual(otherOwnerId, repository.RequestedOwnerId);
    }

    // Chức năng UC-4.1 View Contacts. Mục đích: kiểm tra chủ sở hữu không có liên hệ; kết quả mong đợi: trả danh sách rỗng.
    // Arrange: chuẩn bị chủ sở hữu không có liên hệ; Act: gọi GetContactsAsync của ContactService; Assert: trả danh sách rỗng.
    [TestCategory("UT017-02")]
    [TestMethod]
    [TestCategory("UT017-02")]
    public async Task UT017_02_GetContactsAsync_OwnerWithoutContacts_ReturnsEmptyList()
    {
        var service = new ContactService(new ContactRepositoryStub([]));

        var result = await service.GetContactsAsync(Guid.NewGuid());

        Assert.HasCount(0, result);
    }

    // Chức năng UC-4.1 View Contacts. Mục đích: kiểm tra kho dữ liệu phát sinh lỗi; kết quả mong đợi: chuyển tiếp lỗi để tầng gọi xử lý.
    // Arrange: chuẩn bị kho dữ liệu phát sinh lỗi; Act: gọi GetContactsAsync của ContactService; Assert: chuyển tiếp lỗi để tầng gọi xử lý.
    [TestCategory("UT017-04")]
    [TestMethod]
    [TestCategory("UT017-04")]
    public async Task UT017_04_GetContactsAsync_RepositoryFailure_PropagatesException()
    {
        var service = new ContactService(new ContactRepositoryStub([], new InvalidOperationException("database unavailable")));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GetContactsAsync(Guid.NewGuid()));
    }

    // Chức năng UC-4.1 View Contacts. Mục đích: kiểm tra mã chủ sở hữu rỗng; kết quả mong đợi: báo lỗi đối số trước khi truy vấn kho dữ liệu.
    // Arrange: chuẩn bị mã chủ sở hữu rỗng; Act: gọi GetContactsAsync của ContactService; Assert: báo lỗi đối số trước khi truy vấn kho dữ liệu.
    [TestCategory("UT017-03")]
    [TestMethod]
    [TestCategory("UT017-03")]
    public async Task UT017_03_GetContactsAsync_EmptyOwnerId_RejectsBeforeLookup()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.GetContactsAsync(Guid.Empty));

        StringAssert.Contains(exception.Message, "A user ID is required.");
        Assert.IsNull(repository.RequestedOwnerId);
    }

    // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra tên và số điện thoại hợp lệ, tên có khoảng trắng; kết quả mong đợi: chuẩn hóa tên, đặt tùy chọn mặc định và lưu liên hệ.
    // Arrange: chuẩn bị tên và số điện thoại hợp lệ, tên có khoảng trắng; Act: gọi CreateContactAsync của ContactService; Assert: chuẩn hóa tên, đặt tùy chọn mặc định và lưu liên hệ.
    [TestCategory("UT018-01")]
    [TestMethod]
    [TestCategory("UT018-01")]
    public async Task UT018_01_CreateContactAsync_ValidNameAndPhone_TrimsAndPersists()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var result = await service.CreateContactAsync(ownerId, new ContactMutationRequest
        {
            ContactName = "  Parent  ",
            PhoneNumber = "0901234567"
        });

        Assert.AreEqual("Parent", result.ContactName);
        Assert.AreEqual("0901234567", result.PhoneNumber);
        Assert.IsFalse(result.SmsEnabled);
        Assert.IsFalse(result.CallEnabled);
        Assert.AreEqual(1, result.PriorityOrder);
        Assert.AreEqual(ownerId, repository.SavedOwnerId);
        Assert.HasCount(1, repository.SavedContacts!);
        Assert.AreEqual(1, repository.SavedContacts![0].PriorityOrder);
    }

    // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra chủ sở hữu không tồn tại; kết quả mong đợi: báo không tìm thấy người dùng và không lưu.
    // Arrange: chuẩn bị chủ sở hữu không tồn tại; Act: gọi CreateContactAsync của ContactService; Assert: báo không tìm thấy người dùng và không lưu.
    [TestCategory("UT018-02")]
    [TestMethod]
    [TestCategory("UT018-02")]
    public async Task UT018_02_CreateContactAsync_UnknownOwner_RejectsWithoutSaving()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.CreateContactAsync(Guid.NewGuid(), new ContactMutationRequest
            {
                ContactName = "Parent",
                PhoneNumber = "0901234567"
            }));

        Assert.AreEqual("User not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra tên dài đúng 150 ký tự; kết quả mong đợi: cho phép lưu ở ranh giới tối đa.
    // Arrange: chuẩn bị tên dài đúng 150 ký tự; Act: gọi CreateContactAsync của ContactService; Assert: cho phép lưu ở ranh giới tối đa.
    [TestCategory("UT018-03")]
    [TestMethod]
    [TestCategory("UT018-03")]
    public async Task UT018_03_CreateContactAsync_NameAtMaximumLength_Persists()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var result = await service.CreateContactAsync(ownerId, new ContactMutationRequest
        {
            ContactName = new string('N', 150),
            PhoneNumber = "0901234567"
        });

        Assert.AreEqual(150, result.ContactName.Length);
        Assert.AreEqual(1, repository.SaveCallCount);
    }

    // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra số điện thoại đã có trong danh bạ; kết quả mong đợi: từ chối trùng số và không lưu.
    // Arrange: chuẩn bị số điện thoại đã có trong danh bạ; Act: gọi CreateContactAsync của ContactService; Assert: từ chối trùng số và không lưu.
    [TestCategory("UT018-04")]
    [TestMethod]
    [TestCategory("UT018-04")]
    public async Task UT018_04_CreateContactAsync_DuplicatePhone_RejectsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var existing = CreateContact(ownerId);
        var repository = ContactRepositoryStub.WithSettings(ownerId, [existing]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateContactAsync(ownerId, new ContactMutationRequest
            {
                ContactName = "Sibling",
                PhoneNumber = "0901234567"
            }));

        Assert.AreEqual("Duplicate phone number.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
        Assert.HasCount(1, repository.SettingsContacts);
    }

    // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra số điện thoại sai định dạng di động Việt Nam; kết quả mong đợi: từ chối dữ liệu và không lưu.
    // Arrange: chuẩn bị số điện thoại sai định dạng di động Việt Nam; Act: gọi CreateContactAsync của ContactService; Assert: từ chối dữ liệu và không lưu.
    [TestCategory("UT018-05")]
    [TestMethod]
    [TestCategory("UT018-05")]
    public async Task UT018_05_CreateContactAsync_InvalidPhone_RejectsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateContactAsync(ownerId, new ContactMutationRequest
            {
                ContactName = "Parent",
                PhoneNumber = "invalid"
            }));

        Assert.AreEqual("Phone number must be a 10-digit Vietnamese mobile number.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.5 Update Contact. Mục đích: kiểm tra liên hệ hiện có với tùy chọn SMS, gọi và chia sẻ vị trí; kết quả mong đợi: đổi tên, số điện thoại nhưng giữ các tùy chọn gửi tin.
    // Arrange: chuẩn bị liên hệ hiện có với tùy chọn SMS, gọi và chia sẻ vị trí; Act: gọi UpdateContactAsync của ContactService; Assert: đổi tên, số điện thoại nhưng giữ các tùy chọn gửi tin.
    [TestCategory("UT019-01")]
    [TestMethod]
    [TestCategory("UT019-01")]
    public async Task UT019_01_UpdateContactAsync_ValidEdit_PreservesDeliveryOptions()
    {
        var ownerId = Guid.NewGuid();
        var contact = CreateContact(ownerId, callEnabled: true, priority: 1);
        contact.SmsEnabled = true;
        contact.ShareLocation = true;
        var repository = ContactRepositoryStub.WithSettings(ownerId, [contact]);
        var service = new ContactService(repository);

        var result = await service.UpdateContactAsync(ownerId, contact.ContactId,
            new ContactMutationRequest { ContactName = "Updated", PhoneNumber = "0912345678" });

        Assert.AreEqual("Updated", result.ContactName);
        Assert.AreEqual("0912345678", result.PhoneNumber);
        Assert.AreEqual(contact.ContactId, result.ContactId);
        Assert.IsTrue(result.SmsEnabled);
        Assert.IsTrue(result.CallEnabled);
        Assert.IsTrue(result.ShareLocation);
        Assert.AreEqual(1, result.PriorityOrder);
        Assert.AreEqual(1, repository.SaveCallCount);
    }

    // Chức năng UC-4.5 Update Contact. Mục đích: kiểm tra mã liên hệ không có trong danh bạ; kết quả mong đợi: báo không tìm thấy liên hệ và không lưu.
    // Arrange: chuẩn bị mã liên hệ không có trong danh bạ; Act: gọi UpdateContactAsync của ContactService; Assert: báo không tìm thấy liên hệ và không lưu.
    [TestCategory("UT019-02")]
    [TestMethod]
    [TestCategory("UT019-02")]
    public async Task UT019_02_UpdateContactAsync_UnknownContact_RejectsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.UpdateContactAsync(ownerId, Guid.NewGuid(),
                new ContactMutationRequest { ContactName = "Updated", PhoneNumber = "0912345678" }));

        Assert.AreEqual("Contact not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.5 Update Contact. Mục đích: kiểm tra tên mới dài 151 ký tự; kết quả mong đợi: từ chối dữ liệu vượt giới hạn và không lưu.
    // Arrange: chuẩn bị tên mới dài 151 ký tự; Act: gọi UpdateContactAsync của ContactService; Assert: từ chối dữ liệu vượt giới hạn và không lưu.
    [TestCategory("UT019-03")]
    [TestMethod]
    [TestCategory("UT019-03")]
    public async Task UT019_03_UpdateContactAsync_NameAboveMaximum_RejectsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var contact = CreateContact(ownerId);
        var repository = ContactRepositoryStub.WithSettings(ownerId, [contact]);
        var service = new ContactService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateContactAsync(ownerId, contact.ContactId,
                new ContactMutationRequest { ContactName = new string('N', 151), PhoneNumber = "0912345678" }));

        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.5 Update Contact. Mục đích: kiểm tra mã liên hệ thuộc người khác; kết quả mong đợi: không sửa liên hệ của chủ khác và không lưu.
    // Arrange: chuẩn bị mã liên hệ thuộc người khác; Act: gọi UpdateContactAsync của ContactService; Assert: không sửa liên hệ của chủ khác và không lưu.
    [TestCategory("UT019-04")]
    [TestMethod]
    [TestCategory("UT019-04")]
    public async Task UT019_04_UpdateContactAsync_ForeignContact_RejectsWithoutSaving()
    {
        var actorId = Guid.NewGuid();
        var foreignOwnerId = Guid.NewGuid();
        var foreignContact = CreateContact(foreignOwnerId);
        var repository = ContactRepositoryStub.WithSettings(actorId, []);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.UpdateContactAsync(actorId, foreignContact.ContactId,
                new ContactMutationRequest { ContactName = "Updated", PhoneNumber = "0912345678" }));

        Assert.AreEqual("Contact not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
        Assert.AreEqual(foreignOwnerId, foreignContact.OwnerUserId);
    }

    // Chức năng UC-4.6 Delete Contact. Mục đích: kiểm tra danh bạ có hai liên hệ; kết quả mong đợi: chỉ xóa mục được chỉ định và đánh lại thứ tự mục còn lại.
    // Arrange: chuẩn bị danh bạ có hai liên hệ; Act: gọi DeleteContactAsync của ContactService; Assert: chỉ xóa mục được chỉ định và đánh lại thứ tự mục còn lại.
    [TestCategory("UT020-01")]
    [TestMethod]
    [TestCategory("UT020-01")]
    public async Task UT020_01_DeleteContactAsync_ExistingTarget_ReordersRemainingContacts()
    {
        var ownerId = Guid.NewGuid();
        var target = CreateContact(ownerId);
        var remaining = CreateContact(ownerId, "Second", "0912345678");
        var repository = ContactRepositoryStub.WithSettings(ownerId, [target, remaining]);
        var service = new ContactService(repository);

        await service.DeleteContactAsync(ownerId, target.ContactId);

        Assert.HasCount(1, repository.SavedContacts!);
        Assert.AreEqual(remaining.ContactId, repository.SavedContacts![0].ContactId);
        Assert.AreEqual(1, repository.SavedContacts[0].PriorityOrder);
    }

    // Chức năng UC-4.6 Delete Contact. Mục đích: kiểm tra mã liên hệ cần xóa không tồn tại; kết quả mong đợi: báo không tìm thấy và không lưu.
    // Arrange: chuẩn bị mã liên hệ cần xóa không tồn tại; Act: gọi DeleteContactAsync của ContactService; Assert: báo không tìm thấy và không lưu.
    [TestCategory("UT020-02")]
    [TestMethod]
    [TestCategory("UT020-02")]
    public async Task UT020_02_DeleteContactAsync_UnknownTarget_RejectsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.DeleteContactAsync(ownerId, Guid.NewGuid()));

        Assert.AreEqual("Contact not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.6 Delete Contact. Mục đích: kiểm tra danh bạ chỉ có một liên hệ; kết quả mong đợi: lưu danh sách rỗng sau khi xóa.
    // Arrange: chuẩn bị danh bạ chỉ có một liên hệ; Act: gọi DeleteContactAsync của ContactService; Assert: lưu danh sách rỗng sau khi xóa.
    [TestCategory("UT020-03")]
    [TestMethod]
    [TestCategory("UT020-03")]
    public async Task UT020_03_DeleteContactAsync_OnlyContact_PersistsEmptyList()
    {
        var ownerId = Guid.NewGuid();
        var target = CreateContact(ownerId);
        var repository = ContactRepositoryStub.WithSettings(ownerId, [target]);
        var service = new ContactService(repository);

        await service.DeleteContactAsync(ownerId, target.ContactId);

        Assert.IsNotNull(repository.SavedContacts);
        Assert.HasCount(0, repository.SavedContacts);
        Assert.AreEqual(1, repository.SaveCallCount);
    }

    // Chức năng UC-4.6 Delete Contact. Mục đích: kiểm tra chủ sở hữu không tồn tại; kết quả mong đợi: báo không tìm thấy người dùng và không lưu.
    // Arrange: chuẩn bị chủ sở hữu không tồn tại; Act: gọi DeleteContactAsync của ContactService; Assert: báo không tìm thấy người dùng và không lưu.
    [TestCategory("UT020-04")]
    [TestMethod]
    [TestCategory("UT020-04")]
    public async Task UT020_04_DeleteContactAsync_UnknownOwner_RejectsWithoutSaving()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.DeleteContactAsync(Guid.NewGuid(), Guid.NewGuid()));

        Assert.AreEqual("User not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra chủ sở hữu có thiết lập SMS, phiên bản và liên hệ; kết quả mong đợi: trả đúng nội dung, phiên bản và danh sách.
    // Arrange: chuẩn bị chủ sở hữu có thiết lập SMS, phiên bản và liên hệ; Act: gọi GetSettingsAsync của ContactService; Assert: trả đúng nội dung, phiên bản và danh sách.
    [TestCategory("UT021-01")]
    [TestMethod]
    [TestCategory("UT021-01")]
    public async Task UT021_01_GetSettingsAsync_ExistingOwner_ReturnsSettingsAndContacts()
    {
        var ownerId = Guid.NewGuid();
        var revision = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var repository = ContactRepositoryStub.WithSettings(ownerId, [CreateContact(ownerId)], revision, "Help me");
        var service = new ContactService(repository);

        var result = await service.GetSettingsAsync(ownerId);

        Assert.AreEqual("Help me", result.SmsContent);
        Assert.AreEqual(revision, result.SettingsUpdatedAt);
        Assert.HasCount(1, result.Contacts);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra chủ sở hữu không tồn tại; kết quả mong đợi: báo không tìm thấy người dùng.
    // Arrange: chuẩn bị chủ sở hữu không tồn tại; Act: gọi GetSettingsAsync của ContactService; Assert: báo không tìm thấy người dùng.
    [TestCategory("UT021-02")]
    [TestMethod]
    [TestCategory("UT021-02")]
    public async Task UT021_02_GetSettingsAsync_UnknownOwner_RejectsLookup()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.GetSettingsAsync(Guid.NewGuid()));

        Assert.AreEqual("User not found.", exception.Message);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra chủ sở hữu có thiết lập nhưng chưa có liên hệ; kết quả mong đợi: trả danh sách rỗng và số mục SMS, gọi bằng không.
    // Arrange: chuẩn bị chủ sở hữu có thiết lập nhưng chưa có liên hệ; Act: gọi GetSettingsAsync của ContactService; Assert: trả danh sách rỗng và số mục SMS, gọi bằng không.
    [TestCategory("UT021-03")]
    [TestMethod]
    [TestCategory("UT021-03")]
    public async Task UT021_03_GetSettingsAsync_NoContacts_ReturnsZeroSelections()
    {
        var ownerId = Guid.NewGuid();
        var service = new ContactService(ContactRepositoryStub.WithSettings(ownerId, []));

        var result = await service.GetSettingsAsync(ownerId);

        Assert.HasCount(0, result.Contacts);
        Assert.AreEqual(0, result.SmsSelectedCount);
        Assert.AreEqual(0, result.CallSelectedCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra kho thiết lập phát sinh lỗi; kết quả mong đợi: chuyển tiếp lỗi và không gọi lưu.
    // Arrange: chuẩn bị kho thiết lập phát sinh lỗi; Act: gọi GetSettingsAsync của ContactService; Assert: chuyển tiếp lỗi và không gọi lưu.
    [TestCategory("UT021-04")]
    [TestMethod]
    [TestCategory("UT021-04")]
    public async Task UT021_04_GetSettingsAsync_RepositoryFailure_PropagatesException()
    {
        var repository = new ContactRepositoryStub([])
        {
            SettingsFailure = new InvalidOperationException("database unavailable")
        };
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GetSettingsAsync(Guid.NewGuid()));

        Assert.AreEqual("database unavailable", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra nội dung SMS và tên liên hệ hợp lệ có khoảng trắng; kết quả mong đợi: chuẩn hóa và lưu các giá trị.
    // Arrange: chuẩn bị nội dung SMS và tên liên hệ hợp lệ có khoảng trắng; Act: gọi SaveSettingsAsync của ContactService; Assert: chuẩn hóa và lưu các giá trị.
    [TestCategory("UT022-01")]
    [TestMethod]
    [TestCategory("UT022-01")]
    public async Task UT022_01_SaveSettingsAsync_ValidChanges_NormalizesAndPersists()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var result = await service.SaveSettingsAsync(ownerId, ValidSettings());

        Assert.AreEqual("Message", repository.SavedSmsContent);
        Assert.AreEqual("Parent", repository.SavedContacts![0].ContactName);
        Assert.AreEqual("0901234567", repository.SavedContacts[0].PhoneNumber);
        Assert.AreEqual("Message", result.SmsContent);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra hai liên hệ dùng cùng số điện thoại; kết quả mong đợi: báo trùng số trước khi lưu.
    // Arrange: chuẩn bị hai liên hệ dùng cùng số điện thoại; Act: gọi SaveSettingsAsync của ContactService; Assert: báo trùng số trước khi lưu.
    [TestCategory("UT022-02")]
    [TestMethod]
    [TestCategory("UT022-02")]
    public async Task UT022_02_SaveSettingsAsync_DuplicatePhones_RejectsBeforeSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = ValidSettings();
        request.Contacts.Add(new ContactSettingItem
        {
            ContactName = "Sibling", PhoneNumber = "0901234567", PriorityOrder = 2
        });

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SaveSettingsAsync(ownerId, request));

        Assert.AreEqual("Duplicate phone number.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra nội dung SMS dài đúng 2000 ký tự; kết quả mong đợi: cho phép lưu ở ranh giới tối đa.
    // Arrange: chuẩn bị nội dung SMS dài đúng 2000 ký tự; Act: gọi SaveSettingsAsync của ContactService; Assert: cho phép lưu ở ranh giới tối đa.
    [TestCategory("UT022-03")]
    [TestMethod]
    [TestCategory("UT022-03")]
    public async Task UT022_03_SaveSettingsAsync_SmsAtMaximumLength_Persists()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SmsContent = new string('M', 2000),
            Contacts = [new ContactSettingItem
            {
                ContactName = "Parent", PhoneNumber = "0901234567", PriorityOrder = 1
            }]
        };

        await service.SaveSettingsAsync(ownerId, request);

        Assert.AreEqual(2000, repository.SavedSmsContent!.Length);
        Assert.AreEqual(1, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra phiên bản thiết lập đã cũ; kết quả mong đợi: chuyển tiếp lỗi xung đột đồng thời.
    // Arrange: chuẩn bị phiên bản thiết lập đã cũ; Act: gọi SaveSettingsAsync của ContactService; Assert: chuyển tiếp lỗi xung đột đồng thời.
    [TestCategory("UT022-04")]
    [TestMethod]
    [TestCategory("UT022-04")]
    public async Task UT022_04_SaveSettingsAsync_StaleRevision_PropagatesConcurrencyFailure()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        repository.SaveFailure = new DBConcurrencyException("Contact settings changed. Reload and try again.");
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<DBConcurrencyException>(
            () => service.SaveSettingsAsync(ownerId, ValidSettings()));

        Assert.AreEqual("Contact settings changed. Reload and try again.", exception.Message);
        Assert.AreEqual(1, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra nội dung SMS dài 2001 ký tự; kết quả mong đợi: báo vượt giới hạn và không lưu.
    // Arrange: chuẩn bị nội dung SMS dài 2001 ký tự; Act: gọi SaveSettingsAsync của ContactService; Assert: báo vượt giới hạn và không lưu.
    [TestCategory("UT022-05")]
    [TestMethod]
    [TestCategory("UT022-05")]
    public async Task UT022_05_SaveSettingsAsync_SmsAboveMaximum_RejectsBeforeSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SmsContent = new string('M', 2001),
            Contacts = [new ContactSettingItem
            {
                ContactName = "Parent", PhoneNumber = "0901234567", PriorityOrder = 1
            }]
        };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SaveSettingsAsync(ownerId, request));

        Assert.AreEqual("SMS content must be at most 2000 characters.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra thứ tự gọi là 1 và 3; kết quả mong đợi: báo thứ tự không liên tiếp và không lưu.
    // Arrange: chuẩn bị thứ tự gọi là 1 và 3; Act: gọi SaveSettingsAsync của ContactService; Assert: báo thứ tự không liên tiếp và không lưu.
    [TestCategory("UT022-06")]
    [TestMethod]
    [TestCategory("UT022-06")]
    public async Task UT022_06_SaveSettingsAsync_NonConsecutivePriorities_RejectsBeforeSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SmsContent = "Message",
            Contacts =
            [
                new ContactSettingItem
                {
                    ContactName = "Parent", PhoneNumber = "0901234567",
                    CallEnabled = true, PriorityOrder = 1
                },
                new ContactSettingItem
                {
                    ContactName = "Sibling", PhoneNumber = "0912345678",
                    CallEnabled = true, PriorityOrder = 3
                }
            ]
        };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SaveSettingsAsync(ownerId, request));

        Assert.AreEqual("Contact priorities must be consecutive and unique.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra không cung cấp phiên bản thiết lập; kết quả mong đợi: báo thiếu phiên bản và không lưu.
    // Arrange: chuẩn bị không cung cấp phiên bản thiết lập; Act: gọi SaveSettingsAsync của ContactService; Assert: báo thiếu phiên bản và không lưu.
    [TestCategory("UT022-07")]
    [TestMethod]
    [TestCategory("UT022-07")]
    public async Task UT022_07_SaveSettingsAsync_MissingRevision_RejectsBeforeSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = default,
            SmsContent = "Message",
            Contacts = [new ContactSettingItem
            {
                ContactName = "Parent", PhoneNumber = "0901234567", PriorityOrder = 1
            }]
        };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SaveSettingsAsync(ownerId, request));

        Assert.AreEqual("A settings revision is required.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra mã liên hệ rỗng; kết quả mong đợi: báo mã không hợp lệ và không lưu.
    // Arrange: chuẩn bị mã liên hệ rỗng; Act: gọi SaveSettingsAsync của ContactService; Assert: báo mã không hợp lệ và không lưu.
    [TestCategory("UT022-08")]
    [TestMethod]
    [TestCategory("UT022-08")]
    public async Task UT022_08_SaveSettingsAsync_EmptyContactId_RejectsBeforeSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);
        var request = new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SmsContent = "Message",
            Contacts = [new ContactSettingItem
            {
                ContactId = Guid.Empty,
                ContactName = "Parent", PhoneNumber = "0901234567", PriorityOrder = 1
            }]
        };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SaveSettingsAsync(ownerId, request));

        Assert.AreEqual("Duplicate or invalid contact ID.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    private static SaveContactSettingsRequest ValidSettings() => new()
    {
        SettingsUpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        SmsContent = " Message ",
        Contacts = [new ContactSettingItem
        {
            ContactName = " Parent ", PhoneNumber = "0901234567", PriorityOrder = 1
        }]
    };

    private static Contact CreateContact(Guid ownerId, string name = "Parent",
        string phone = "+84901234567", bool callEnabled = false, int priority = 1) => new()
    {
        ContactId = Guid.NewGuid(), OwnerUserId = ownerId, ContactName = name,
        PhoneNumber = phone, CallEnabled = callEnabled, PriorityOrder = priority,
        UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private sealed class ContactRepositoryStub(
        IReadOnlyList<Contact> contacts,
        Exception? failure = null) : IContactRepository
    {
        public Guid? RequestedOwnerId { get; private set; }
        public Guid? SavedOwnerId { get; private set; }
        public string? SavedSmsContent { get; private set; }
        public IReadOnlyList<ContactSettingsWrite>? SavedContacts { get; private set; }
        public int SaveCallCount { get; private set; }
        public AppUser? SettingsUser { get; init; }
        public IReadOnlyList<Contact> SettingsContacts { get; init; } = [];
        public Exception? SettingsFailure { get; init; }
        public Exception? SaveFailure { get; set; }

        public static ContactRepositoryStub WithSettings(Guid ownerId, IReadOnlyList<Contact> settingsContacts,
            DateTime? revision = null, string smsContent = "Message") => new(settingsContacts)
        {
            SettingsUser = new AppUser
            {
                AppUserId = ownerId, ConnectionCode = "ABC123", UserType = "USER",
                Email = "owner@example.test", FullName = "Owner", Status = "ACTIVE",
                ContentTemplate = smsContent,
                SosSettingsUpdatedAt = revision ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            SettingsContacts = settingsContacts
        };

        public Task<IReadOnlyList<Contact>> GetByOwnerAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
        {
            RequestedOwnerId = ownerUserId;
            if (failure is not null) throw failure;
            return Task.FromResult(contacts);
        }

        public Task<(AppUser? User, IReadOnlyList<Contact> Contacts)> GetSettingsAsync(
            Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            if (SettingsFailure is not null) throw SettingsFailure;
            return Task.FromResult((SettingsUser, SettingsContacts));
        }

        public Task<(AppUser User, IReadOnlyList<Contact> Contacts)> SaveSettingsAsync(
            Guid ownerUserId, DateTime expectedUpdatedAt, string smsContent,
            IReadOnlyList<ContactSettingsWrite> settings,
            CancellationToken cancellationToken = default)
        {
            SaveCallCount++;
            if (SaveFailure is not null) throw SaveFailure;
            SavedOwnerId = ownerUserId;
            SavedSmsContent = smsContent;
            SavedContacts = settings;
            var user = SettingsUser ?? new AppUser
            {
                AppUserId = ownerUserId, ConnectionCode = "ABC123", UserType = "USER",
                Email = "owner@example.test", FullName = "Owner", Status = "ACTIVE"
            };
            user.ContentTemplate = smsContent;
            user.SosSettingsUpdatedAt = expectedUpdatedAt;
            var saved = settings.Select(item => new Contact
            {
                ContactId = item.ContactId ?? Guid.NewGuid(), OwnerUserId = ownerUserId,
                ContactName = item.ContactName, PhoneNumber = item.PhoneNumber,
                SmsEnabled = item.SmsEnabled, CallEnabled = item.CallEnabled,
                ShareLocation = item.ShareLocation ?? false, PriorityOrder = item.PriorityOrder,
                UpdatedAt = expectedUpdatedAt
            }).ToList();
            return Task.FromResult<(AppUser, IReadOnlyList<Contact>)>((user, saved));
        }
    }
}
