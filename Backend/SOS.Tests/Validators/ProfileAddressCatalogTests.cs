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
    [TestCategory("UT350-02")]
    public void UT350_02_ProfileAddressCatalog_PackagedJsonLoadsAllProvinceAndWardEntriesWithoutHardCodedCounts_PackagedJsonLoadsAllProvinceAndWardEntriesWithoutHardCodedCounts()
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
    [TestCategory("UT350-03")]
    public void UT350_03_ProfileAddressCatalog_ValidatorRejectsAnUnknownOrCrossProvinceAddressButAllowsOmission_ValidatorRejectsAnUnknownOrCrossProvinceAddressButAllowsOmission()
    {
        var validator = new UpdateProfileRequestValidator(new ProfileAddressCatalog([
            new("Vĩnh Long", ["Trà Ôn"]), new("Hà Nội", ["Hoàn Kiếm"])]));
        validator.ValidateAndThrow(new UpdateProfileRequest { FullName = "Name" });
        validator.ValidateAndThrow(new UpdateProfileRequest { Address = "Vĩnh Long - Trà Ôn" });
        Assert.ThrowsExactly<RequestValidationException>(() => validator.ValidateAndThrow(new() { Address = "Hà Nội - Trà Ôn" }));
        Assert.ThrowsExactly<RequestValidationException>(() => validator.ValidateAndThrow(new() { Address = "Some street" }));
    }

    [TestMethod]
    [TestCategory("UT350-01")]
    public void UT350_01_ProfileAddressCatalog_CatalogIsDataDrivenAndRejectsAmbiguousNames_CatalogIsDataDrivenAndRejectsAmbiguousNames()
    {
        var catalog = new ProfileAddressCatalog([new("New Province", ["New Ward"])]);
        Assert.AreEqual("New Province - New Ward", catalog.Canonicalize("new province - new ward"));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([new("A", ["B", "b"])]));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([new("A", [])]));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ProfileAddressCatalog([]));
    }
}
