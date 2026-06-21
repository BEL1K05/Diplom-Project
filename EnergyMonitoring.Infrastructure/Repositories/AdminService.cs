using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class AdminService : IAdminService
{
    private readonly AppDbContext _db;

    public AdminService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<AdminUserDto>> GetUsersAsync()
    {
        var users = await _db.Users
            .Include(u => u.Buildings)
            .OrderBy(u => u.Email)
            .ToListAsync();

        return users.Select(u => new AdminUserDto(
            u.Id,
            $"{u.FirstName} {u.LastName}",
            u.Email,
            u.Role,
            u.IsActive,
            u.CreatedAt,
            u.LastLoginAt,
            u.Buildings.Count
        ));
    }

    public async Task<SystemSummaryDto> GetSystemSummaryAsync()
    {
        var today = DateTime.UtcNow.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        return new SystemSummaryDto(
            await _db.Users.CountAsync(),
            await _db.Buildings.CountAsync(),
            await _db.Devices.CountAsync(),
            await _db.VirtualSensors.CountAsync(s => s.IsConnected),
            await _db.EnergyReadings
                .Where(r => r.Timestamp >= today)
                .SumAsync(r => r.EnergyKwh),
            await _db.EnergyReadings
                .Where(r => r.Timestamp >= monthStart)
                .SumAsync(r => r.EnergyKwh),
            await _db.Alerts.CountAsync(a => !a.IsRead)
        );
    }

    public async Task<IEnumerable<AggregatedEnergyDto>> GetGlobalConsumptionAsync(DateTime? from, DateTime? to)
    {
        var start = ToUtc(from) ?? DateTime.UtcNow.AddDays(-30);
        var end = ToUtc(to) ?? DateTime.UtcNow;

        var readings = await _db.EnergyReadings
            .Where(r => r.Timestamp >= start && r.Timestamp <= end)
            .ToListAsync();

        return readings
            .GroupBy(r => new DateTime(r.Timestamp.Year, r.Timestamp.Month, r.Timestamp.Day, 0, 0, 0, DateTimeKind.Utc))
            .Select(g => new AggregatedEnergyDto(
                g.Key,
                g.Sum(r => r.EnergyKwh),
                g.Any() ? g.Average(r => r.PowerWatts) : 0,
                g.Any() ? g.Max(r => r.PowerWatts) : 0,
                g.Sum(r => r.Cost)
            ))
            .OrderBy(x => x.Period);
    }

    public async Task SetUserStatusAsync(Guid userId, bool isActive)
    {
        var user = await _db.Users.FindAsync(userId)
            ?? throw new KeyNotFoundException("User not found.");

        user.IsActive = isActive;

        await _db.SaveChangesAsync();
    }

    private static DateTime? ToUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
            _ => value.Value
        };
    }
}