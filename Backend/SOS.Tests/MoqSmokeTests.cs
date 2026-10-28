
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace SOS.Tests.UnitTests;

public interface IUserLookup
{
    bool Exists(string email);
}

[TestClass]
public class MoqSmokeTests
{
    [TestMethod]
    public void Moq_CanReturnConfiguredResult()
    {
        // Arrange
        var mock = new Mock<IUserLookup>();

        mock.Setup(x => x.Exists("user@example.com"))
            .Returns(true);

        // Act
        bool result = mock.Object.Exists("user@example.com");

        // Assert
        Assert.IsTrue(result);

        mock.Verify(
            x => x.Exists("user@example.com"),
            Times.Once
        );
    }
}
