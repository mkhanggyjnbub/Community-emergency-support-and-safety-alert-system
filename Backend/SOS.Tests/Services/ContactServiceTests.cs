using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ContactServiceTests
{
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

    [TestMethod]
    public async Task GetContactsAsync_WhenOwnerHasNoContacts_ReturnsEmptyList()
    {
        var service = new ContactService(new ContactRepositoryStub([]));

        var result = await service.GetContactsAsync(Guid.NewGuid());

        Assert.HasCount(0, result);
    }

    [TestMethod]
    public async Task GetContactsAsync_WhenRepositoryFails_PropagatesFailure()
    {
        var service = new ContactService(new ContactRepositoryStub([], new InvalidOperationException("database unavailable")));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GetContactsAsync(Guid.NewGuid()));
    }

    private sealed class ContactRepositoryStub(
        IReadOnlyList<Contact> contacts,
        Exception? failure = null) : IContactRepository
    {
        public Guid? RequestedOwnerId { get; private set; }

        public Task<IReadOnlyList<Contact>> GetByOwnerAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
        {
            RequestedOwnerId = ownerUserId;
            if (failure is not null) throw failure;
            return Task.FromResult(contacts);
        }
    }
}
