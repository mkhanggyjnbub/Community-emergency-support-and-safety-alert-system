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
    [TestCategory("UT017-01")]
    [TestMethod]
    public async Task GetContactsAsync_PassesOwnerAndMapsContactFields()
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

    [TestCategory("UT017-02")]
    [TestMethod]
    public async Task GetContactsAsync_WhenOwnerHasNoContacts_ReturnsEmptyList()
    {
        var service = new ContactService(new ContactRepositoryStub([]));

        var result = await service.GetContactsAsync(Guid.NewGuid());

        Assert.HasCount(0, result);
    }

    [TestCategory("UT017-04")]
    [TestMethod]
    public async Task GetContactsAsync_WhenRepositoryFails_PropagatesFailure()
    {
        var service = new ContactService(new ContactRepositoryStub([], new InvalidOperationException("database unavailable")));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GetContactsAsync(Guid.NewGuid()));
    }

    [TestCategory("UT017-03")]
    [TestMethod]
    public async Task GetContactsAsync_WithEmptyUserId_RejectsBeforeRepositoryLookup()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.GetContactsAsync(Guid.Empty));

        StringAssert.Contains(exception.Message, "A user ID is required.");
        Assert.IsNull(repository.RequestedOwnerId);
    }

    [TestCategory("UT018-01")]
    [TestMethod]
    public async Task CreateContactAsync_WithValidContact_AppendsAndReturnsCreatedContact()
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

    [TestCategory("UT018-02")]
    [TestMethod]
    public async Task CreateContactAsync_WhenUserDoesNotExist_ThrowsWithoutSaving()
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

    [TestCategory("UT018-03")]
    [TestMethod]
    public async Task CreateContactAsync_WithContactNameAtMaximumLength_SavesSuccessfully()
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

    [TestCategory("UT018-04")]
    [TestMethod]
    public async Task CreateContactAsync_WithDuplicatePhoneNumber_RejectsBeforeSaving()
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

    [TestCategory("UT018-05")]
    [TestMethod]
    public async Task CreateContactAsync_WithInvalidPhoneNumber_RejectsBeforeSaving()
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

    [TestCategory("UT019-01")]
    [TestMethod]
    public async Task UpdateContactAsync_WithValidContact_PreservesDeliverySettings()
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

    [TestCategory("UT019-02")]
    [TestMethod]
    public async Task UpdateContactAsync_WhenContactDoesNotExist_ThrowsWithoutSaving()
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

    [TestCategory("UT019-03")]
    [TestMethod]
    public async Task UpdateContactAsync_WithContactNameAboveMaximumLength_RejectsWithoutSaving()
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

    [TestCategory("UT019-04")]
    [TestMethod]
    public async Task UpdateContactAsync_WithForeignContactId_ThrowsWithoutSaving()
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

    [TestCategory("UT020-01")]
    [TestMethod]
    public async Task DeleteContactAsync_WithExistingContact_RemovesOnlyTargetAndReordersRemainingContacts()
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

    [TestCategory("UT020-02")]
    [TestMethod]
    public async Task DeleteContactAsync_WhenContactDoesNotExist_ThrowsWithoutSaving()
    {
        var ownerId = Guid.NewGuid();
        var repository = ContactRepositoryStub.WithSettings(ownerId, []);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.DeleteContactAsync(ownerId, Guid.NewGuid()));

        Assert.AreEqual("Contact not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    [TestCategory("UT020-03")]
    [TestMethod]
    public async Task DeleteContactAsync_WhenDeletingOnlyContact_SavesEmptySettings()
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

    [TestCategory("UT020-04")]
    [TestMethod]
    public async Task DeleteContactAsync_WhenUserDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.DeleteContactAsync(Guid.NewGuid(), Guid.NewGuid()));

        Assert.AreEqual("User not found.", exception.Message);
        Assert.AreEqual(0, repository.SaveCallCount);
    }

    [TestCategory("UT021-01")]
    [TestMethod]
    public async Task GetSettingsAsync_WithExistingUser_MapsSettingsAndContacts()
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

    [TestCategory("UT021-02")]
    [TestMethod]
    public async Task GetSettingsAsync_WhenUserDoesNotExist_ThrowsKeyNotFound()
    {
        var repository = new ContactRepositoryStub([]);
        var service = new ContactService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
            () => service.GetSettingsAsync(Guid.NewGuid()));

        Assert.AreEqual("User not found.", exception.Message);
    }

    [TestCategory("UT021-03")]
    [TestMethod]
    public async Task GetSettingsAsync_WithNoContacts_ReturnsEmptyCollection()
    {
        var ownerId = Guid.NewGuid();
        var service = new ContactService(ContactRepositoryStub.WithSettings(ownerId, []));

        var result = await service.GetSettingsAsync(ownerId);

        Assert.HasCount(0, result.Contacts);
        Assert.AreEqual(0, result.SmsSelectedCount);
        Assert.AreEqual(0, result.CallSelectedCount);
    }

    [TestCategory("UT021-04")]
    [TestMethod]
    public async Task GetSettingsAsync_WhenRepositoryFails_PropagatesFailure()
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

    [TestCategory("UT022-01")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithValidSettings_NormalizesAndPersistsValues()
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

    [TestCategory("UT022-02")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithDuplicatePhoneNumbers_RejectsBeforeRepositorySave()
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

    [TestCategory("UT022-03")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithSmsContentAtMaximumLength_SavesSuccessfully()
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

    [TestCategory("UT022-04")]
    [TestMethod]
    public async Task SaveSettingsAsync_WhenRevisionIsStale_PropagatesConcurrencyFailure()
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

    [TestCategory("UT022-05")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithSmsContentAboveMaximum_RejectsBeforeSaving()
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

    [TestCategory("UT022-06")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithNonConsecutiveCallPriorities_RejectsBeforeSaving()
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

    [TestCategory("UT022-07")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithDefaultRevision_RejectsBeforeSaving()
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

    [TestCategory("UT022-08")]
    [TestMethod]
    public async Task SaveSettingsAsync_WithEmptyContactId_RejectsBeforeSaving()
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
