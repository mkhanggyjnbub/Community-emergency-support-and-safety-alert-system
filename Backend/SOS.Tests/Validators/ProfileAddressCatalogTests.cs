using SOS.API.Configurations;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;
using SOS.BLL.Validators;
using System.Text.Json;

namespace SOS.Tests.Validators;

[TestClass]
public sealed class ProfileAddressCatalogTests
{
    [TestMethod]
    public void PackagedJson_LoadsAllProvinceAndWardEntriesWithoutHardCodedCounts()
    {
        var catalog = ProfileAddressConfiguration.Load(AppContext.BaseDirectory);
        using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "profile-addresses.json")));
        Assert.AreEqual(data.RootElement.GetArrayLength(), catalog.Provinces.Count);
        Assert.AreEqual(data.RootElement.EnumerateArray().Sum(p => p.GetProperty("wards").GetArrayLength()),
            catalog.Provinces.Sum(p => p.Wards.Count));
        foreach (var province in catalog.Provinces)
            Assert.AreEqual($"{province.Name} - {province.Wards[0]}", catalog.Canonicalize($"{province.Name} - {province.Wards[0]}"));
        Assert.IsNull(catalog.Canonicalize("Arbitrary free text"));
    }

    [TestMethod]
    public void Validator_RejectsAnUnknownOrCrossProvinceAddressButAllowsOmission()
    {
        var validator = new UpdateProfileRequestValidator(new ProfileAddressCatalog([
            new("Vĩnh Long", ["Trà Ôn"]), new("Hà Nội", ["Hoàn Kiếm"])]));
        validator.ValidateAndThrow(new UpdateProfileRequest { FullName = "Name" });
        validator.ValidateAndThrow(new UpdateProfileRequest { Address = "Vĩnh Long - Trà Ôn" });
        Assert.ThrowsExactly<RequestValidationException>(() => validator.ValidateAndThrow(new() { Address = "Hà Nội - Trà Ôn" }));
        Assert.ThrowsExactly<RequestValidationException>(() => validator.ValidateAndThrow(new() { Address = "Some street" }));
    }

    [TestMethod]
    public void Catalog_IsDataDrivenAndRejectsAmbiguousNames()
    {
        var catalog = new ProfileAddressCatalog([new("New Province", ["New Ward"])]);
        Assert.AreEqual("New Province - New Ward", catalog.Canonicalize("new province - new ward"));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([new("A", ["B", "b"])]));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([new("A", [])]));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([]));
    }
}
