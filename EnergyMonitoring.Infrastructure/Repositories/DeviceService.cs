using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class DeviceService : IDeviceService
{
    private readonly AppDbContext _db;

    public DeviceService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PaginatedResponse<DeviceDto>> GetByBuildingAsync(
        Guid buildingId,
        Guid userId,
        int page,
        int pageSize,
        DeviceCategory? category = null,
        DeviceStatus? status = null)
    {
        await EnsureBuildingOwnershipAsync(buildingId, userId);

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Devices
            .Where(d => d.BuildingId == buildingId)
            .Include(d => d.Room)
            .Include(d => d.Sensor)
            .Include(d => d.EnergyReadings.OrderByDescending(r => r.Timestamp).Take(1))
            .AsQueryable();

        if (category.HasValue)
        {
            query = query.Where(d => d.Category == category.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(d => d.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PaginatedResponse<DeviceDto>(
            items.Select(MapDto),
            total,
            page,
            pageSize,
            (int)Math.Ceiling((double)total / pageSize)
        );
    }

    public async Task<DeviceDto?> GetByIdAsync(Guid id, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Room)
            .Include(d => d.Sensor)
            .Include(d => d.EnergyReadings.OrderByDescending(r => r.Timestamp).Take(1))
            .FirstOrDefaultAsync(d => d.Id == id);

        if (device == null || device.Building.UserId != userId)
        {
            return null;
        }

        return MapDto(device);
    }

    public async Task<DeviceDto> CreateAsync(Guid buildingId, CreateDeviceRequest req, Guid userId)
    {
        var building = await _db.Buildings
            .FirstOrDefaultAsync(b => b.Id == buildingId && b.UserId == userId)
            ?? throw new UnauthorizedAccessException("Access denied.");

        if (req.RatedPowerWatts <= 0)
        {
            throw new ArgumentException("Rated power must be greater than 0.");
        }

        if (req.RoomId.HasValue)
        {
            var roomExists = await _db.Rooms
                .AnyAsync(r => r.Id == req.RoomId.Value && r.BuildingId == buildingId);

            if (!roomExists)
            {
                throw new ArgumentException("Room does not belong to selected building.");
            }
        }

        var now = DateTime.UtcNow;

        var installedAt = req.InstalledAt.HasValue
            ? EnsureUtc(req.InstalledAt.Value)
            : now;

        var device = new Device
        {
            Id = Guid.NewGuid(),
            BuildingId = building.Id,
            RoomId = req.RoomId,
            Name = req.Name.Trim(),
            Category = req.Category,
            Manufacturer = NormalizeOptional(req.Manufacturer),
            Model = NormalizeOptional(req.Model),
            RatedPowerWatts = req.RatedPowerWatts,
            Status = DeviceStatus.Active,
            Priority = req.Priority,
            InstalledAt = installedAt,
            CreatedAt = now,
            UpdatedAt = now
        };

        var sensor = new VirtualSensor
        {
            Id = Guid.NewGuid(),
            DeviceId = device.Id,
            Name = $"{device.Name} Virtual Meter",
            SensorCode = $"SEN-{Guid.NewGuid().ToString()[..8].ToUpper()}",
            SensorType = SensorType.VirtualMeter,
            IsConnected = true,
            ConnectedAt = now,
            SamplingIntervalSeconds = 10,
            CreatedAt = now
        };

        device.Sensor = sensor;

        await _db.Devices.AddAsync(device);
        await _db.VirtualSensors.AddAsync(sensor);
        await _db.SaveChangesAsync();

        return await GetByIdAsync(device.Id, userId)
            ?? MapDto(device);
    }

    public async Task<DeviceDto> UpdateAsync(Guid id, UpdateDeviceRequest req, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Room)
            .Include(d => d.Sensor)
            .Include(d => d.EnergyReadings.OrderByDescending(r => r.Timestamp).Take(1))
            .FirstOrDefaultAsync(d => d.Id == id);

        if (device == null || device.Building.UserId != userId)
        {
            throw new KeyNotFoundException("Device not found.");
        }

        if (req.RatedPowerWatts <= 0)
        {
            throw new ArgumentException("Rated power must be greater than 0.");
        }

        if (req.RoomId.HasValue)
        {
            var roomExists = await _db.Rooms
                .AnyAsync(r => r.Id == req.RoomId.Value && r.BuildingId == device.BuildingId);

            if (!roomExists)
            {
                throw new ArgumentException("Room does not belong to selected building.");
            }
        }

        device.RoomId = req.RoomId;
        device.Name = req.Name.Trim();
        device.Category = req.Category;
        device.Manufacturer = NormalizeOptional(req.Manufacturer);
        device.Model = NormalizeOptional(req.Model);
        device.RatedPowerWatts = req.RatedPowerWatts;
        device.Status = req.Status;
        device.Priority = req.Priority;
        device.UpdatedAt = DateTime.UtcNow;

        if (device.Sensor == null)
        {
            var now = DateTime.UtcNow;

            device.Sensor = new VirtualSensor
            {
                Id = Guid.NewGuid(),
                DeviceId = device.Id,
                Name = $"{device.Name} Virtual Meter",
                SensorCode = $"SEN-{Guid.NewGuid().ToString()[..8].ToUpper()}",
                SensorType = SensorType.VirtualMeter,
                IsConnected = device.Status == DeviceStatus.Active,
                ConnectedAt = device.Status == DeviceStatus.Active ? now : null,
                SamplingIntervalSeconds = 10,
                CreatedAt = now
            };

            await _db.VirtualSensors.AddAsync(device.Sensor);
        }
        else
        {
            device.Sensor.Name = $"{device.Name} Virtual Meter";
            device.Sensor.IsConnected = device.Status == DeviceStatus.Active;

            if (device.Sensor.IsConnected && device.Sensor.ConnectedAt == null)
            {
                device.Sensor.ConnectedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync();

        return MapDto(device);
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Sensor)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (device == null || device.Building.UserId != userId)
        {
            throw new KeyNotFoundException("Device not found.");
        }

        _db.Devices.Remove(device);
        await _db.SaveChangesAsync();
    }

    public async Task<DeviceDto> UpdateStatusAsync(Guid id, DeviceStatus status, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Room)
            .Include(d => d.Sensor)
            .Include(d => d.EnergyReadings.OrderByDescending(r => r.Timestamp).Take(1))
            .FirstOrDefaultAsync(d => d.Id == id);

        if (device == null || device.Building.UserId != userId)
        {
            throw new KeyNotFoundException("Device not found.");
        }

        device.Status = status;
        device.UpdatedAt = DateTime.UtcNow;

        if (device.Sensor != null)
        {
            device.Sensor.IsConnected = status == DeviceStatus.Active;

            if (device.Sensor.IsConnected && device.Sensor.ConnectedAt == null)
            {
                device.Sensor.ConnectedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync();

        return MapDto(device);
    }

    private async Task EnsureBuildingOwnershipAsync(Guid buildingId, Guid userId)
    {
        var hasAccess = await _db.Buildings
            .AnyAsync(b => b.Id == buildingId && b.UserId == userId);

        if (!hasAccess)
        {
            throw new UnauthorizedAccessException("Access denied.");
        }
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => value
        };
    }

    private static DeviceDto MapDto(Device device)
    {
        var latest = device.EnergyReadings
            .OrderByDescending(r => r.Timestamp)
            .FirstOrDefault();

        return new DeviceDto(
            device.Id,
            device.BuildingId,
            device.RoomId,
            device.Room?.Name,
            device.Name,
            device.Category,
            device.Manufacturer,
            device.Model,
            device.RatedPowerWatts,
            device.Status,
            device.Priority,
            device.Sensor != null,
            device.Sensor?.IsConnected ?? false,
            latest?.PowerWatts,
            device.InstalledAt,
            device.CreatedAt
        );
    }
}