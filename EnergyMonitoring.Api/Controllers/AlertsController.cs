using System.Security.Claims;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api/alerts")]
[Authorize]
public class AlertsController : ControllerBase
{
    private readonly IAlertService _svc;

    public AlertsController(IAlertService svc)
    {
        _svc = svc;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] AlertSeverity? severity = null,
        [FromQuery] bool? isRead = null)
    {
        return Ok(await _svc.GetAlertsAsync(UserId, page, pageSize, severity, isRead));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount()
    {
        return Ok(new { count = await _svc.GetUnreadCountAsync(UserId) });
    }

    [HttpPatch("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        try
        {
            await _svc.MarkAsReadAsync(id, UserId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPatch("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id)
    {
        try
        {
            await _svc.ResolveAsync(id, UserId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            await _svc.DeleteAsync(id, UserId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}