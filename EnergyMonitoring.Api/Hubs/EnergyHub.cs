using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EnergyMonitoring.Api.Hubs;

[Authorize]
public class EnergyHub : Hub
{
    private Guid UserId =>
        Guid.Parse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task JoinDashboard()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, DashboardGroup(UserId));
    }

    public async Task LeaveDashboard()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, DashboardGroup(UserId));
    }

    public async Task JoinBuilding(string buildingId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"building:{buildingId}");
    }

    public async Task LeaveBuilding(string buildingId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"building:{buildingId}");
    }

    public async Task JoinDevice(string deviceId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"device:{deviceId}");
    }

    public async Task LeaveDevice(string deviceId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"device:{deviceId}");
    }

    public static string DashboardGroup(Guid userId)
    {
        return $"dashboard:{userId}";
    }
}