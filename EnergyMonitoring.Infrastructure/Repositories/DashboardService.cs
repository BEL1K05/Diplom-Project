using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private const double CO2_FACTOR = 0.4; // kg CO2 per kWh

    public DashboardService(AppDbContext db, IAnalyticsService analytics)
    {
        _db = db;
        _analytics = analytics;
    }

    public async Task<DashboardResponseDto> GetDashboardSummaryAsync(Guid userId)
    {
        var buildingIds = await _db.Buildings
            .Where(b => b.UserId == userId)
            .Select(b => b.Id)
            .ToListAsync();

        var buildingCount = buildingIds.Count;
        var deviceCount = await _db.Devices.CountAsync(d => buildingIds.Contains(d.BuildingId));
        var activeSensorCount = await _db.VirtualSensors
            .CountAsync(s => buildingIds.Contains(s.Device.BuildingId) && s.IsConnected);
        var unreadAlertCount = await _db.Alerts.CountAsync(a => a.UserId == userId && !a.IsRead);

        if (!buildingIds.Any())
        {
            return new DashboardResponseDto(
                new DashboardSummaryFullDto(0, 0, 0, 0, 0, unreadAlertCount, 0, deviceCount, activeSensorCount, 0, 100),
                new List<EnergySeriesPointDto>(),
                new List<TopConsumerDto>(),
                new List<DashboardRecommendationDto>(),
                await GetRecentAlertsAsync(userId));
        }

        var now = DateTime.UtcNow;
        var dayStart = now.AddHours(-24);
        var monthStart = now.AddDays(-30);

        var dayReadings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId) && r.Timestamp >= dayStart && r.Timestamp <= now)
            .ToListAsync();

        var monthReadings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId) && r.Timestamp >= monthStart && r.Timestamp <= now)
            .ToListAsync();

        var todayKwh = dayReadings.Sum(r => r.EnergyKwh);
        var todayCost = dayReadings.Sum(r => r.Cost);
        var avgPower = dayReadings.Any() ? dayReadings.Average(r => r.PowerWatts) : 0;
        var peakPower = dayReadings.Any() ? dayReadings.Max(r => r.PowerWatts) : 0;
        var co2Today = todayKwh * CO2_FACTOR;
        var monthKwh = monthReadings.Sum(r => r.EnergyKwh);

        // Efficiency score: rule-based
        var efficiencyScore = ComputeEfficiencyScore(todayKwh, peakPower, avgPower, monthKwh);

        // Energy series (hourly buckets for last 24h)
        var energySeries = dayReadings
            .GroupBy(r => new DateTime(r.Timestamp.Year, r.Timestamp.Month, r.Timestamp.Day, r.Timestamp.Hour, 0, 0, DateTimeKind.Utc))
            .OrderBy(g => g.Key)
            .Select(g => new EnergySeriesPointDto(
                g.Key,
                g.Sum(r => r.EnergyKwh),
                g.Average(r => r.PowerWatts),
                g.Sum(r => r.Cost),
                g.Sum(r => r.EnergyKwh) * CO2_FACTOR
            ))
            .ToList();

        // Top consumers
        var topConsumers = await GetTopConsumersAsync(buildingIds, monthReadings);

        // Recommendations
        var recommendations = await GetRecommendationsAsync(userId, buildingIds, topConsumers, peakPower);

        // Recent alerts
        var recentAlerts = await GetRecentAlertsAsync(userId);

        var summary = new DashboardSummaryFullDto(
            Math.Round(todayKwh, 4),
            Math.Round(todayCost, 2),
            Math.Round(avgPower, 2),
            Math.Round(co2Today, 4),
            Math.Round(monthKwh, 4),
            unreadAlertCount,
            buildingCount,
            deviceCount,
            activeSensorCount,
            Math.Round(peakPower, 2),
            efficiencyScore
        );

        return new DashboardResponseDto(summary, energySeries, topConsumers, recommendations, recentAlerts);
    }

    private async Task<List<TopConsumerDto>> GetTopConsumersAsync(List<Guid> buildingIds, List<Domain.Entities.EnergyReading> monthReadings)
    {
        if (!monthReadings.Any()) return new List<TopConsumerDto>();

        var deviceIds = monthReadings.Select(r => r.DeviceId).Distinct().ToList();
        var devices = await _db.Devices
            .Where(d => deviceIds.Contains(d.Id))
            .Include(d => d.Building)
            .ToDictionaryAsync(d => d.Id);

        var totalKwh = monthReadings.Sum(r => r.EnergyKwh);

        return monthReadings
            .GroupBy(r => r.DeviceId)
            .Select(g =>
            {
                var list = g.ToList();
                if (!devices.TryGetValue(g.Key, out var device)) return null;
                var devKwh = list.Sum(r => r.EnergyKwh);
                return new TopConsumerDto(
                    g.Key.ToString(),
                    device.Name,
                    device.Category.ToString(),
                    device.Building.Name,
                    Math.Round(devKwh, 4),
                    Math.Round(list.Sum(r => r.Cost), 2),
                    Math.Round(list.Average(r => r.PowerWatts), 2),
                    Math.Round(list.Max(r => r.PowerWatts), 2),
                    totalKwh > 0 ? Math.Round(devKwh / totalKwh * 100, 1) : 0
                );
            })
            .Where(x => x != null)
            .OrderByDescending(x => x!.TotalKwh)
            .Take(5)
            .Select(x => x!)
            .ToList();
    }

    private async Task<List<DashboardRecommendationDto>> GetRecommendationsAsync(
        Guid userId, List<Guid> buildingIds, List<TopConsumerDto> topConsumers, double peakPower)
    {
        var recs = new List<DashboardRecommendationDto>();

        // Existing recommendations from analytics
        try
        {
            var existing = await _analytics.GetRecommendationsAsync(userId);
            foreach (var r in existing.Take(3))
            {
                recs.Add(new DashboardRecommendationDto(
                    Guid.NewGuid().ToString(),
                    "",
                    r.DeviceName,
                    r.Category,
                    r.Severity,
                    r.Message,
                    0,
                    0
                ));
            }
        }
        catch { /* fallback */ }

        // Peak shaving recommendation
        if (peakPower > 5000 && recs.Count < 5)
        {
            recs.Add(new DashboardRecommendationDto(
                Guid.NewGuid().ToString(),
                "",
                "System",
                "Energy",
                "Warning",
                $"Peak power of {peakPower:F0}W detected today. Consider shifting heavy loads to off-peak hours.",
                peakPower * 0.0001,
                (decimal)(peakPower * 0.0001 * 0.15)
            ));
        }

        // Top HVAC consumer recommendation
        var hvacTop = topConsumers.FirstOrDefault(c => c.Category == "HVAC");
        if (hvacTop != null && hvacTop.Percentage > 30 && recs.Count < 5)
        {
            recs.Add(new DashboardRecommendationDto(
                Guid.NewGuid().ToString(),
                hvacTop.DeviceId,
                hvacTop.DeviceName,
                "HVAC",
                "Info",
                $"{hvacTop.DeviceName} accounts for {hvacTop.Percentage:F1}% of total consumption. Consider optimizing HVAC scheduling.",
                hvacTop.TotalKwh * 0.1,
                hvacTop.TotalCost * 0.1m
            ));
        }

        return recs.Take(5).ToList();
    }

    private async Task<List<DashboardAlertDto>> GetRecentAlertsAsync(Guid userId)
    {
        var alerts = await _db.Alerts
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(5)
            .Include(a => a.Building)
            .ToListAsync();

        return alerts.Select(a => new DashboardAlertDto(
            a.Id.ToString(),
            a.Title,
            a.Message,
            a.Severity.ToString(),
            a.Building?.Name ?? "",
            null,
            a.CreatedAt,
            a.IsRead
        )).ToList();
    }

    private static int ComputeEfficiencyScore(double todayKwh, double peakPower, double avgPower, double monthKwh)
    {
        var score = 100;

        // Penalize high peak-to-average ratio
        if (avgPower > 0 && peakPower / avgPower > 3) score -= 10;
        if (avgPower > 0 && peakPower / avgPower > 5) score -= 10;

        // Penalize very high daily consumption
        if (todayKwh > 500) score -= 10;
        if (todayKwh > 1000) score -= 10;

        return Math.Max(0, Math.Min(100, score));
    }
}
