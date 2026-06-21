using System.Security.Claims;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api/readings")]
[Authorize]
public class EnergyReadingsController : ControllerBase
{
    private readonly IEnergyReadingService _svc;

    public EnergyReadingsController(IEnergyReadingService svc)
    {
        _svc = svc;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] ReadingsQueryDto q)
    {
        return Ok(await _svc.GetReadingsAsync(q, UserId));
    }

    [HttpGet("latest")]
    public async Task<IActionResult> Latest()
    {
        return Ok(await _svc.GetLatestAsync(UserId));
    }

    [HttpGet("live/{buildingId:guid}")]
    public async Task<IActionResult> Live(Guid buildingId)
    {
        return Ok(await _svc.GetLiveAsync(buildingId, UserId));
    }

    [HttpGet("aggregated")]
    public async Task<IActionResult> Aggregated([FromQuery] ReadingsQueryDto q)
    {
        return Ok(await _svc.GetAggregatedAsync(q, UserId));
    }
}