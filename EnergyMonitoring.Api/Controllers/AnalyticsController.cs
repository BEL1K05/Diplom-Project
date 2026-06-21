using System.Security.Claims;
using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api/analytics")]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _svc;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(
        IAnalyticsService svc,
        ILogger<AnalyticsController> logger)
    {
        _svc = svc;
        _logger = logger;
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new UnauthorizedAccessException("User id claim was not found in token.");
        }

        if (!Guid.TryParse(value, out var userId))
        {
            throw new UnauthorizedAccessException($"Invalid user id claim: {value}");
        }

        return userId;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        try
        {
            var userId = GetUserId();
            var result = await _svc.GetDashboardAsync(userId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load dashboard analytics");
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("buildings/{buildingId:guid}")]
    public async Task<IActionResult> Building(
        Guid buildingId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        try
        {
            var userId = GetUserId();
            var result = await _svc.GetBuildingAnalyticsAsync(buildingId, userId, from, to);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load building analytics");
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("top-devices")]
    public async Task<IActionResult> TopDevices([FromQuery] int count = 10)
    {
        try
        {
            var userId = GetUserId();
            count = Math.Clamp(count, 1, 50);

            var result = await _svc.GetTopDevicesAsync(userId, count);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load top devices analytics");
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("consumption-by-category")]
    public async Task<IActionResult> ByCategory(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        try
        {
            var userId = GetUserId();
            var result = await _svc.GetConsumptionByCategoryAsync(userId, from, to);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load category analytics");
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("peak-hours")]
    public async Task<IActionResult> PeakHours([FromQuery] Guid? buildingId)
    {
        try
        {
            var userId = GetUserId();
            var result = await _svc.GetPeakHoursAsync(userId, buildingId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load peak hours analytics");
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations()
    {
        try
        {
            var userId = GetUserId();
            var result = await _svc.GetRecommendationsAsync(userId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load recommendations");
            return BadRequest(new { message = ex.Message });
        }
    }
}