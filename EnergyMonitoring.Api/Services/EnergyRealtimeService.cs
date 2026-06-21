using EnergyMonitoring.Api.Hubs;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace EnergyMonitoring.Api.Services;

public class EnergyRealtimeService : IEnergyRealtimeService
{
    private readonly IHubContext<EnergyHub> _hub;
    private readonly IServiceProvider _services;
    private readonly ILogger<EnergyRealtimeService> _logger;

    public EnergyRealtimeService(
        IHubContext<EnergyHub> hub,
        IServiceProvider services,
        ILogger<EnergyRealtimeService> logger)
    {
        _hub = hub;
        _services = services;
        _logger = logger;
    }

    public async Task PushLiveReadingAsync(LiveEnergyReadingDto reading)
    {
        await _hub.Clients.Group($"device:{reading.DeviceId}")
            .SendAsync("energyReadingReceived", reading);

        await _hub.Clients.Group($"building:{reading.BuildingId}")
            .SendAsync("energyReadingReceived", reading);

        // Live readings can stay global only if every user is allowed to see them.
        // If not, push them only to user-specific dashboard groups.
        await _hub.Clients.Group("dashboard")
            .SendAsync("energyReadingReceived", reading);
    }

    public async Task PushDashboardUpdateAsync(Guid userId)
    {
        try
        {
            using var scope = _services.CreateScope();

            var dashboardService = scope.ServiceProvider.GetRequiredService<IDashboardService>();
            var summary = await dashboardService.GetDashboardSummaryAsync(userId);

            await _hub.Clients.Group(EnergyHub.DashboardGroup(userId))
                .SendAsync("dashboardSummaryUpdated", summary);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to push dashboard update for user {UserId}", userId);
        }
    }

    public async Task PushAlertAsync(Guid userId, DashboardAlertDto alert)
    {
        await _hub.Clients.Group(EnergyHub.DashboardGroup(userId))
            .SendAsync("alertCreated", alert);
    }

    public async Task PushRecommendationAsync(Guid userId, DashboardRecommendationDto rec)
    {
        await _hub.Clients.Group(EnergyHub.DashboardGroup(userId))
            .SendAsync("recommendationCreated", rec);
    }
}