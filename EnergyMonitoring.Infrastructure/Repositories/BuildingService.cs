using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class BuildingService : IBuildingService
{
    private readonly AppDbContext _db;

    public BuildingService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<BuildingDto>> GetAllAsync(Guid userId)
    {
        var buildings = await _db.Buildings
            .Where(b => b.UserId == userId)
            .Include(b => b.Devices)
                .ThenInclude(d => d.Sensor)
            .OrderBy(b => b.Name)
            .ToListAsync();

        return buildings.Select(MapDto);
    }

    public async Task<BuildingDto?> GetByIdAsync(Guid id, Guid userId)
    {
        var building = await _db.Buildings
            .Include(b => b.Devices)
                .ThenInclude(d => d.Sensor)
            .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId);

        return building == null ? null : MapDto(building);
    }

    public async Task<BuildingDto> CreateAsync(CreateBuildingRequest req, Guid userId)
    {
        var now = DateTime.UtcNow;

        var building = new Building
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = req.Name,
            Type = req.Type,
            Address = req.Address,
            City = req.City,
            Country = req.Country,
            TotalAreaSquareMeters = req.TotalAreaSquareMeters,
            NumberOfFloors = req.NumberOfFloors,
            WorkingHoursStart = req.WorkingHoursStart,
            WorkingHoursEnd = req.WorkingHoursEnd,
            EnergyPricePerKwh = req.EnergyPricePerKwh,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _db.Buildings.AddAsync(building);
        await _db.SaveChangesAsync();

        return MapDto(building);
    }

    public async Task<BuildingDto> UpdateAsync(Guid id, UpdateBuildingRequest req, Guid userId)
    {
        var building = await _db.Buildings
            .Include(b => b.Devices)
                .ThenInclude(d => d.Sensor)
            .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId)
            ?? throw new KeyNotFoundException("Building not found.");

        building.Name = req.Name;
        building.Type = req.Type;
        building.Address = req.Address;
        building.City = req.City;
        building.Country = req.Country;
        building.TotalAreaSquareMeters = req.TotalAreaSquareMeters;
        building.NumberOfFloors = req.NumberOfFloors;
        building.WorkingHoursStart = req.WorkingHoursStart;
        building.WorkingHoursEnd = req.WorkingHoursEnd;
        building.EnergyPricePerKwh = req.EnergyPricePerKwh;
        building.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapDto(building);
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var building = await _db.Buildings
            .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId)
            ?? throw new KeyNotFoundException("Building not found.");

        _db.Buildings.Remove(building);
        await _db.SaveChangesAsync();
    }

    public async Task<BuildingSummaryDto> GetSummaryAsync(Guid id, Guid userId)
    {
        var building = await _db.Buildings
            .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId)
            ?? throw new KeyNotFoundException("Building not found.");

        var today = DateTime.UtcNow.Date;
        var monthStart = new DateTime(
            today.Year,
            today.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Utc
        );

        var readings = await _db.EnergyReadings
            .Where(r => r.BuildingId == id && r.Timestamp >= monthStart)
            .ToListAsync();

        var todayReadings = readings
            .Where(r => r.Timestamp.Date == today)
            .ToList();

        var unreadAlerts = await _db.Alerts
            .CountAsync(a => a.BuildingId == id && !a.IsRead);

        var totalEnergy = readings.Sum(r => r.EnergyKwh);
        var todayEnergy = todayReadings.Sum(r => r.EnergyKwh);

        return new BuildingSummaryDto(
            building.Id,
            building.Name,
            todayEnergy,
            totalEnergy,
            todayReadings.Sum(r => r.Cost),
            readings.Sum(r => r.Cost),
            readings.Any() ? readings.Max(r => r.PowerWatts) : 0,
            unreadAlerts,
            building.TotalAreaSquareMeters > 0
                ? Math.Round(totalEnergy / building.TotalAreaSquareMeters, 3)
                : 0
        );
    }

    private static BuildingDto MapDto(Building building)
    {
        return new BuildingDto(
            building.Id,
            building.Name,
            building.Type,
            building.Address,
            building.City,
            building.Country,
            building.TotalAreaSquareMeters,
            building.NumberOfFloors,
            building.WorkingHoursStart,
            building.WorkingHoursEnd,
            building.EnergyPricePerKwh,
            building.Devices.Count,
            building.Devices.Count(d => d.Sensor?.IsConnected == true),
            building.CreatedAt
        );
    }
}