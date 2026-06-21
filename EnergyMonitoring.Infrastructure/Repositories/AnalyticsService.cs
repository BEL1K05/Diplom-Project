using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _db;

    public AnalyticsService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> GetDashboardAsync(Guid userId)
    {
        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (!buildingIds.Any())
        {
            return EmptyDashboard();
        }

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .MaxAsync(r => (DateTime?)r.Timestamp);

        var unreadAlerts = await _db.Alerts
            .CountAsync(a => a.UserId == userId && !a.IsRead);

        var deviceCount = await _db.Devices
            .CountAsync(d => buildingIds.Contains(d.BuildingId));

        var sensorCount = await _db.VirtualSensors
            .CountAsync(s => buildingIds.Contains(s.Device.BuildingId) && s.IsConnected);

        if (!lastTimestamp.HasValue)
        {
            return new DashboardSummaryDto(
                0, 0, 0,
                0, 0, 0,
                buildingIds.Count,
                deviceCount,
                sensorCount,
                unreadAlerts,
                0, 0, 0
            );
        }

        var end = lastTimestamp.Value;
        var dayStart = end.AddHours(-24);
        var weekStart = end.AddDays(-7);
        var monthStart = end.AddDays(-30);

        var dayReadings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= dayStart
                        && r.Timestamp <= end)
            .ToListAsync();

        var weekReadings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= weekStart
                        && r.Timestamp <= end)
            .ToListAsync();

        var monthReadings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= monthStart
                        && r.Timestamp <= end)
            .ToListAsync();

        var dayKwh = dayReadings.Sum(r => r.EnergyKwh);

        return new DashboardSummaryDto(
            dayKwh,
            weekReadings.Sum(r => r.EnergyKwh),
            monthReadings.Sum(r => r.EnergyKwh),
            dayReadings.Sum(r => r.Cost),
            weekReadings.Sum(r => r.Cost),
            monthReadings.Sum(r => r.Cost),
            buildingIds.Count,
            deviceCount,
            sensorCount,
            unreadAlerts,
            dayReadings.Any() ? dayReadings.Max(r => r.PowerWatts) : 0,
            dayReadings.Any() ? dayReadings.Average(r => r.PowerWatts) : 0,
            dayKwh * 0.4
        );
    }

    public async Task<BuildingAnalyticsDto> GetBuildingAnalyticsAsync(Guid buildingId, Guid userId, DateTime? from, DateTime? to)
    {
        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (!buildingIds.Contains(buildingId))
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        var building = await _db.Buildings
            .FirstOrDefaultAsync(b => b.Id == buildingId)
            ?? throw new KeyNotFoundException("Building not found.");

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => r.BuildingId == buildingId)
            .MaxAsync(r => (DateTime?)r.Timestamp);

        if (!lastTimestamp.HasValue)
        {
            return new BuildingAnalyticsDto(
                buildingId,
                building.Name,
                0, 0, 0,
                0, 0, 0,
                new List<AggregatedEnergyDto>()
            );
        }

        var end = ToUtc(to) ?? lastTimestamp.Value;
        var start = ToUtc(from) ?? end.AddDays(-30);

        if (start > end)
        {
            start = end.AddDays(-30);
        }

        var periodLengthDays = Math.Max((end - start).TotalDays, 1);
        var previousStart = start.AddDays(-periodLengthDays);

        var currentReadings = await _db.EnergyReadings
            .Where(r => r.BuildingId == buildingId
                        && r.Timestamp >= start
                        && r.Timestamp <= end)
            .ToListAsync();

        var previousReadings = await _db.EnergyReadings
            .Where(r => r.BuildingId == buildingId
                        && r.Timestamp >= previousStart
                        && r.Timestamp < start)
            .ToListAsync();

        var currentKwh = currentReadings.Sum(r => r.EnergyKwh);
        var previousKwh = previousReadings.Sum(r => r.EnergyKwh);

        var change = previousKwh > 0
            ? (currentKwh - previousKwh) / previousKwh * 100
            : 0;

        var timeSeries = currentReadings
            .GroupBy(r => new DateTime(
                r.Timestamp.Year,
                r.Timestamp.Month,
                r.Timestamp.Day,
                0, 0, 0,
                DateTimeKind.Utc))
            .Select(g => CreateAggregated(g.Key, g))
            .OrderBy(x => x.Period)
            .ToList();

        return new BuildingAnalyticsDto(
            buildingId,
            building.Name,
            currentKwh,
            previousKwh,
            Math.Round(change, 1),
            currentReadings.Sum(r => r.Cost),
            previousReadings.Sum(r => r.Cost),
            building.TotalAreaSquareMeters > 0
                ? Math.Round(currentKwh / building.TotalAreaSquareMeters, 3)
                : 0,
            timeSeries
        );
    }

    public async Task<IEnumerable<DeviceAnalyticsDto>> GetTopDevicesAsync(Guid userId, int count = 10)
    {
        count = Math.Clamp(count, 1, 50);

        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (!buildingIds.Any())
        {
            return Enumerable.Empty<DeviceAnalyticsDto>();
        }

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .MaxAsync(r => (DateTime?)r.Timestamp);

        if (!lastTimestamp.HasValue)
        {
            return Enumerable.Empty<DeviceAnalyticsDto>();
        }

        var start = lastTimestamp.Value.AddDays(-30);

        var readings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= start
                        && r.Timestamp <= lastTimestamp.Value)
            .Include(r => r.Device)
            .ToListAsync();

        return readings
            .GroupBy(r => r.DeviceId)
            .Select(g =>
            {
                var list = g.ToList();
                var device = list.First().Device;

                return new DeviceAnalyticsDto(
                    g.Key,
                    device.Name,
                    device.Category,
                    list.Sum(r => r.EnergyKwh),
                    list.Sum(r => r.Cost),
                    list.Any() ? list.Average(r => r.PowerWatts) : 0,
                    list.Any() ? list.Max(r => r.PowerWatts) : 0,
                    list.Count(r => r.IsAnomaly)
                );
            })
            .OrderByDescending(d => d.TotalKwh)
            .Take(count);
    }

    public async Task<IEnumerable<CategoryConsumptionDto>> GetConsumptionByCategoryAsync(Guid userId, DateTime? from, DateTime? to)
    {
        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (!buildingIds.Any())
        {
            return Enumerable.Empty<CategoryConsumptionDto>();
        }

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .MaxAsync(r => (DateTime?)r.Timestamp);

        if (!lastTimestamp.HasValue)
        {
            return Enumerable.Empty<CategoryConsumptionDto>();
        }

        var end = ToUtc(to) ?? lastTimestamp.Value;
        var start = ToUtc(from) ?? end.AddDays(-30);

        if (start > end)
        {
            start = end.AddDays(-30);
        }

        var readings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= start
                        && r.Timestamp <= end)
            .Include(r => r.Device)
            .ToListAsync();

        var total = readings.Sum(r => r.EnergyKwh);

        return readings
            .GroupBy(r => r.Device.Category)
            .Select(g =>
            {
                var totalKwh = g.Sum(r => r.EnergyKwh);

                return new CategoryConsumptionDto(
                    g.Key.ToString(),
                    totalKwh,
                    g.Sum(r => r.Cost),
                    total > 0 ? Math.Round(totalKwh / total * 100, 1) : 0
                );
            })
            .OrderByDescending(c => c.TotalKwh);
    }

    public async Task<IEnumerable<PeakHourDto>> GetPeakHoursAsync(Guid userId, Guid? buildingId = null)
    {
        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (buildingId.HasValue && !buildingIds.Contains(buildingId.Value))
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        if (!buildingIds.Any())
        {
            return Enumerable.Empty<PeakHourDto>();
        }

        var targetBuildingIds = buildingId.HasValue
            ? new List<Guid> { buildingId.Value }
            : buildingIds;

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => targetBuildingIds.Contains(r.BuildingId))
            .MaxAsync(r => (DateTime?)r.Timestamp);

        if (!lastTimestamp.HasValue)
        {
            return Enumerable.Empty<PeakHourDto>();
        }

        var since = lastTimestamp.Value.AddDays(-7);

        var readings = await _db.EnergyReadings
            .Where(r => targetBuildingIds.Contains(r.BuildingId)
                        && r.Timestamp >= since
                        && r.Timestamp <= lastTimestamp.Value)
            .ToListAsync();

        return readings
            .GroupBy(r => r.Timestamp.Hour)
            .Select(g => new PeakHourDto(
                g.Key,
                g.Any() ? g.Average(r => r.PowerWatts) : 0,
                g.Sum(r => r.EnergyKwh)
            ))
            .OrderBy(h => h.Hour);
    }

    public async Task<IEnumerable<RecommendationDto>> GetRecommendationsAsync(Guid userId)
    {
        var buildingIds = await GetAccessibleBuildingIdsAsync(userId);

        if (!buildingIds.Any())
        {
            return new List<RecommendationDto>
            {
                new RecommendationDto(
                    "System",
                    "General",
                    "No buildings found for analytics.",
                    "Info"
                )
            };
        }

        var lastTimestamp = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .MaxAsync(r => (DateTime?)r.Timestamp);

        var weekStart = lastTimestamp?.AddDays(-7) ?? DateTime.UtcNow.AddDays(-7);

        var recommendations = new List<RecommendationDto>();

        var devices = await _db.Devices
            .Where(d => buildingIds.Contains(d.BuildingId) && d.Status == DeviceStatus.Active)
            .Include(d => d.EnergyReadings.Where(r => r.Timestamp >= weekStart))
            .ToListAsync();

        foreach (var device in devices)
        {
            if (!device.EnergyReadings.Any())
            {
                continue;
            }

            var offHours = device.EnergyReadings
                .Where(r => r.Timestamp.Hour < 6 || r.Timestamp.Hour > 22)
                .ToList();

            if (offHours.Any() && offHours.Average(r => r.PowerWatts) > device.RatedPowerWatts * 0.3)
            {
                recommendations.Add(new RecommendationDto(
                    device.Name,
                    device.Category.ToString(),
                    $"{device.Name} consumes significant power during off-hours. Consider scheduling or automating shutdown.",
                    "Warning"
                ));
            }

            var anomalyRate = device.EnergyReadings.Count(r => r.IsAnomaly) / (double)device.EnergyReadings.Count;

            if (anomalyRate > 0.1)
            {
                recommendations.Add(new RecommendationDto(
                    device.Name,
                    device.Category.ToString(),
                    $"{device.Name} has frequent anomalous readings ({anomalyRate:P0} of readings). Consider inspection.",
                    "Critical"
                ));
            }
        }

        if (recommendations.Count == 0)
        {
            recommendations.Add(new RecommendationDto(
                "System",
                "General",
                "Your energy usage patterns look normal. Keep monitoring for efficiency opportunities.",
                "Info"
            ));
        }

        return recommendations.Take(10);
    }

    private async Task<List<Guid>> GetAccessibleBuildingIdsAsync(Guid userId)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return new List<Guid>();
        }

        if (user.Role == UserRole.Admin)
        {
            return await _db.Buildings
                .AsNoTracking()
                .Select(b => b.Id)
                .ToListAsync();
        }

        return await _db.Buildings
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .Select(b => b.Id)
            .ToListAsync();
    }

    private static AggregatedEnergyDto CreateAggregated(DateTime period, IEnumerable<EnergyReading> readings)
    {
        var list = readings.ToList();

        return new AggregatedEnergyDto(
            period,
            list.Sum(r => r.EnergyKwh),
            list.Any() ? list.Average(r => r.PowerWatts) : 0,
            list.Any() ? list.Max(r => r.PowerWatts) : 0,
            list.Sum(r => r.Cost)
        );
    }

    private static DashboardSummaryDto EmptyDashboard(int buildingCount = 0)
    {
        return new DashboardSummaryDto(
            0, 0, 0,
            0, 0, 0,
            buildingCount,
            0,
            0,
            0,
            0,
            0,
            0
        );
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