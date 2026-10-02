using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.Map;
using SOS.Shared.Exceptions;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class MapController : ControllerBase
{
    private readonly IMapService _mapService;

    public MapController(IMapService mapService)
    {
        _mapService = mapService;
    }

    [HttpGet("configuration")]
    [ProducesResponseType<MapProviderConfigurationResponse>(StatusCodes.Status200OK)]
    public ActionResult<MapProviderConfigurationResponse> GetConfiguration() =>
        Ok(_mapService.GetProviderConfiguration());

    [HttpGet("places/search")]
    [ProducesResponseType<IReadOnlyList<MapPlaceSuggestionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<MapPlaceSuggestionResponse>>> SearchPlaces(
        [FromQuery] string? query,
        CancellationToken cancellationToken)
    {
        try
        {
            var places = await _mapService.SearchPlacesAsync(query, cancellationToken);
            return Ok(places);
        }
        catch (ExternalServiceUnavailableException exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("places/detail")]
    [ProducesResponseType<MapPlaceDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MapPlaceDetailResponse>> GetPlaceDetail(
        [FromQuery] string? refId,
        CancellationToken cancellationToken)
    {
        try
        {
            var place = await _mapService.GetPlaceDetailAsync(refId, cancellationToken);
            return place is null ? NotFound() : Ok(place);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (ExternalServiceUnavailableException exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message));
        }
    }
}
