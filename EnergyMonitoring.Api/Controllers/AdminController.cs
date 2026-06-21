using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _svc;

    public AdminController(IAdminService svc)
    {
        _svc = svc;
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        return Ok(await _svc.GetUsersAsync());
    }

    [HttpGet("system-summary")]
    public async Task<IActionResult> SystemSummary()
    {
        return Ok(await _svc.GetSystemSummaryAsync());
    }

    [HttpGet("global-consumption")]
    public async Task<IActionResult> GlobalConsumption(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        return Ok(await _svc.GetGlobalConsumptionAsync(from, to));
    }

    [HttpPatch("users/{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] bool isActive)
    {
        try
        {
            await _svc.SetUserStatusAsync(id, isActive);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}