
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
    [TestCategory("UT386-01")]
    public void UT386_01_MoqPackageContract_MoqCanReturnConfiguredResult_MoqCanReturnConfiguredResult()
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
