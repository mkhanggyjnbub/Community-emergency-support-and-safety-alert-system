using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Cloudinary;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AvatarOwnershipTests
{
    [TestMethod]
    [TestCategory("UT359-01")]
    public void UT359_01_CloudinaryAvatarStorage_OnlyExactOwnedCloudinaryImagesCanBeDeleted_OnlyExactOwnedCloudinaryImagesCanBeDeleted()
    {
        var storage = new CloudinaryAvatarStorage(Options.Create(new CloudinaryOptions
        { CloudName = "test-cloud", ApiKey = "test", ApiSecret = "test" }));
        var prefix = $"avatars/user/{Guid.NewGuid():N}/";
        var id = prefix + Guid.NewGuid().ToString("N");
        var root = "https://res.cloudinary.com/test-cloud/image/upload/";
        Assert.AreEqual(id, storage.GetOwnedPublicId(root + "v123/" + id + ".png", prefix));
        Assert.AreEqual(id, storage.GetOwnedPublicId(root + id + ".jpg", prefix));
        foreach (var url in new string?[] {
            null, "https://lh3.googleusercontent.com/avatar.png",
            root.Replace("test-cloud", "other-cloud") + id + ".png",
            root.Replace("res.cloudinary.com", "example.test") + id + ".png",
            root.Replace("https:", "http:") + id + ".png",
            root + "c_fill/" + id + ".png",
            root + "avatars/user/another-owner/" + Guid.NewGuid().ToString("N") + ".png",
            root + id + ".png/extra",
            root + id + ".svg"
        }) Assert.IsNull(storage.GetOwnedPublicId(url, prefix));
    }
}
