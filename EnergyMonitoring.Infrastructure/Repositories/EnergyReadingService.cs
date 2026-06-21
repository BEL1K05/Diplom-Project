using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class EnergyReadingService : IEnergyReadingService
{
    private readonly AppDbContext _db;

    public EnergyReadingService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PaginatedResponse<EnergyReadingDto>> GetReadingsAsync(ReadingsQueryDto q, Guid userId)
    {
        var buildingIds = await GetUserBuildingIdsAsync(userId);

        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var from = ToUtc(q.From);
        var to = ToUtc(q.To);

        var query = _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .Include(r => r.Device)
            .AsQueryable();

        if (q.BuildingId.HasValue)
        {
            query = query.Where(r => r.BuildingId == q.BuildingId.Value);
        }

        if (q.DeviceId.HasValue)
        {
            query = query.Where(r => r.DeviceId == q.DeviceId.Value);
        }

        if (q.SensorId.HasValue)
        {
            query = query.Where(r => r.SensorId == q.SensorId.Value);
        }

        if (from.HasValue)
        {
            query = query.Where(r => r.Timestamp >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(r => r.Timestamp <= to.Value);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(r => r.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PaginatedResponse<EnergyReadingDto>(
            items.Select(MapDto),
            total,
            page,
            pageSize,
            (int)Math.Ceiling((double)total / pageSize)
        );
    }

    public async Task<IEnumerable<EnergyReadingDto>> GetLatestAsync(Guid userId)
    {
        var buildingIds = await GetUserBuildingIdsAsync(userId);

        var readings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .Include(r => r.Device)
            .GroupBy(r => r.DeviceId)
            .Select(g => g.OrderByDescending(r => r.Timestamp).First())
            .ToListAsync();

        return readings.Select(MapDto);
    }

    public async Task<IEnumerable<EnergyReadingDto>> GetLiveAsync(Guid buildingId, Guid userId)
    {
        var hasAccess = await _db.Buildings
            .AnyAsync(b => b.Id == buildingId && b.UserId == userId);

        if (!hasAccess)
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        var since = DateTime.UtcNow.AddMinutes(-5);

        var readings = await _db.EnergyReadings
            .Where(r => r.BuildingId == buildingId && r.Timestamp >= since)
            .Include(r => r.Device)
            .OrderByDescending(r => r.Timestamp)
            .Take(200)
            .ToListAsync();

        return readings.Select(MapDto);
    }

    public async Task<IEnumerable<AggregatedEnergyDto>> GetAggregatedAsync(ReadingsQueryDto q, Guid userId)
    {
        var buildingIds = await GetUserBuildingIdsAsync(userId);

        var from = ToUtc(q.From);
        var to = ToUtc(q.To);

        var query = _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId))
            .AsQueryable();

        if (q.BuildingId.HasValue)
        {
            query = query.Where(r => r.BuildingId == q.BuildingId.Value);
        }

        if (q.DeviceId.HasValue)
        {
            query = query.Where(r => r.DeviceId == q.DeviceId.Value);
        }

        if (from.HasValue)
        {
            query = query.Where(r => r.Timestamp >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(r => r.Timestamp <= to.Value);
        }

        var readings = await query.ToListAsync();

        return q.Granularity switch
        {
            "hourly" => readings
                .GroupBy(r => new DateTime(r.Timestamp.Year, r.Timestamp.Month, r.Timestamp.Day, r.Timestamp.Hour, 0, 0, DateTimeKind.Utc))
                .Select(g => CreateAggregated(g.Key, g))
                .OrderBy(x => x.Period),

            "daily" => readings
                .GroupBy(r => new DateTime(r.Timestamp.Year, r.Timestamp.Month, r.Timestamp.Day, 0, 0, 0, DateTimeKind.Utc))
                .Select(g => CreateAggregated(g.Key, g))
                .OrderBy(x => x.Period),

            "monthly" => readings
                .GroupBy(r => new DateTime(r.Timestamp.Year, r.Timestamp.Month, 1, 0, 0, 0, DateTimeKind.Utc))
                .Select(g => CreateAggregated(g.Key, g))
                .OrderBy(x => x.Period),

            _ => readings
                .OrderByDescending(r => r.Timestamp)
                .Take(200)
                .Select(r => new AggregatedEnergyDto(r.Timestamp, r.EnergyKwh, r.PowerWatts, r.PowerWatts, r.Cost))
        };
    }

    private async Task<List<Guid>> GetUserBuildingIdsAsync(Guid userId)
    {
        return await _db.Buildings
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

    private static EnergyReadingDto MapDto(EnergyReading reading)
    {
        return new EnergyReadingDto(
            reading.Id,
            reading.SensorId,
            reading.DeviceId,
            reading.Device.Name,
            reading.BuildingId,
            reading.Timestamp,
            reading.PowerWatts,
            reading.EnergyKwh,
            reading.Voltage,
            reading.CurrentAmps,
            reading.PowerFactor,
            reading.FrequencyHz,
            reading.Cost,
            reading.IsAnomaly
        );
    }
}