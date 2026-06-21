using System.Security.Claims;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public class RoomsController : ControllerBase
{
    private readonly IRoomService _svc;

    public RoomsController(IRoomService svc)
    {
        _svc = svc;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("buildings/{buildingId:guid}/rooms")]
    public async Task<IActionResult> GetAll(Guid buildingId)
    {
        return Ok(await _svc.GetByBuildingAsync(buildingId, UserId));
    }

    [HttpGet("rooms/{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _svc.GetByIdAsync(id, UserId);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost("buildings/{buildingId:guid}/rooms")]
    public async Task<IActionResult> Create(Guid buildingId, [FromBody] CreateRoomRequest req)
    {
        return Ok(await _svc.CreateAsync(buildingId, req, UserId));
    }

    [HttpPut("rooms/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CreateRoomRequest req)
    {
        try
        {
            return Ok(await _svc.UpdateAsync(id, req, UserId));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpDelete("rooms/{id:guid}")]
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