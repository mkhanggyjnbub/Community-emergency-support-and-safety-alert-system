using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.ExternalServices.Places;
using SOS.Shared.Exceptions;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class HybridMapPlacesClientTests
{
    [TestMethod]
    public async Task SearchAsync_MergesAndDeduplicatesProviderResults()
    {
        var duplicate = CreateSuggestion("same", "FPT Shop, Hà Nội");
        var client = CreateClient(
            new ProviderStub("Mapbox", false, [duplicate]),
            new ProviderStub(
                "Nominatim",
                true,
                [duplicate, CreateSuggestion("osm:N2", "Đại học FPT, Hà Nội")]));

        var results = await client.SearchAsync("FPT");

        Assert.HasCount(2, results);
    }

    [TestMethod]
    public async Task SearchAsync_RanksExactPoiAboveGenericAdministrativeResults()
    {
        var client = CreateClient(
            new ProviderStub(
                "Mapbox",
                false,
                [CreateSuggestion("city.1", "Cần Thơ, Việt Nam")]),
            new ProviderStub(
                "Nominatim",
                true,
                [CreateSuggestion("osm:W1157134865", "Trường Đại học FPT Cần Thơ, Việt Nam")]));

        var results = await client.SearchAsync("đại học fpt cần thơ");

        Assert.AreEqual("osm:W1157134865", results[0].RefId);
    }

    [TestMethod]
    public async Task SearchAsync_OneProviderFails_ReturnsOtherProviderResults()
    {
        var client = CreateClient(
            new ProviderStub("Mapbox", false, searchException: new HttpRequestException()),
            new ProviderStub(
                "Nominatim",
                true,
                [CreateSuggestion("osm:N1", "FPT Shop, Hà Nội")]));

        var results = await client.SearchAsync("FPT");

        Assert.HasCount(1, results);
        Assert.AreEqual("osm:N1", results[0].RefId);
    }

    [TestMethod]
    public async Task SearchAsync_AllProvidersFail_ThrowsServiceUnavailable()
    {
        var client = CreateClient(
            new ProviderStub("Mapbox", false, searchException: new HttpRequestException()),
            new ProviderStub("Nominatim", true, searchException: new TaskCanceledException()));

        await Assert.ThrowsExactlyAsync<ExternalServiceUnavailableException>(() =>
            client.SearchAsync("FPT"));
    }

    [TestMethod]
    public async Task GetDetailAsync_RoutesReferenceToOwningProvider()
    {
        var mapbox = new ProviderStub("Mapbox", false);
        var nominatim = new ProviderStub("Nominatim", true, detail: CreateDetail());
        var client = CreateClient(mapbox, nominatim);

        var result = await client.GetDetailAsync("osm:N1");

        Assert.IsNotNull(result);
        Assert.IsNull(mapbox.LastDetailReference);
        Assert.AreEqual("osm:N1", nominatim.LastDetailReference);
    }

    [TestMethod]
    public async Task SearchAsync_RequestCancelled_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var client = CreateClient(new ProviderStub(
            "Mapbox",
            false,
            searchException: new OperationCanceledException(cancellation.Token)));

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            client.SearchAsync("FPT", cancellation.Token));
    }

    private static HybridMapPlacesClient CreateClient(params IMapPlacesProvider[] providers) =>
        new(providers, NullLogger<HybridMapPlacesClient>.Instance);

    private static MapPlaceSuggestionData CreateSuggestion(string refId, string display) =>
        new()
        {
            RefId = refId,
            Name = display.Split(',')[0],
            Address = display,
            Display = display
        };

    private static MapPlaceDetailData CreateDetail() =>
        new()
        {
            Display = "FPT Shop, Hà Nội",
            Name = "FPT Shop",
            Address = "Hà Nội",
            Street = string.Empty,
            Ward = string.Empty,
            District = string.Empty,
            City = "Hà Nội",
            Latitude = 21.0285,
            Longitude = 105.8542
        };

    private sealed class ProviderStub : IMapPlacesProvider
    {
        private readonly bool _handlesOsm;
        private readonly IReadOnlyList<MapPlaceSuggestionData> _results;
        private readonly Exception? _searchException;
        private readonly MapPlaceDetailData? _detail;

        public ProviderStub(
            string name,
            bool handlesOsm,
            IReadOnlyList<MapPlaceSuggestionData>? results = null,
            Exception? searchException = null,
            MapPlaceDetailData? detail = null)
        {
            Name = name;
            _handlesOsm = handlesOsm;
            _results = results ?? [];
            _searchException = searchException;
            _detail = detail;
        }

        public string Name { get; }

        public bool IsEnabled => true;

        public string? LastDetailReference { get; private set; }

        public bool CanHandleReference(string placeId) =>
            placeId.StartsWith("osm:", StringComparison.OrdinalIgnoreCase) == _handlesOsm;

        public Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
            string query,
            CancellationToken cancellationToken = default) =>
            _searchException is null
                ? Task.FromResult(_results)
                : Task.FromException<IReadOnlyList<MapPlaceSuggestionData>>(_searchException);

        public Task<MapPlaceDetailData?> GetDetailAsync(
            string placeId,
            CancellationToken cancellationToken = default)
        {
            LastDetailReference = placeId;
            return Task.FromResult(_detail);
        }
    }
}
