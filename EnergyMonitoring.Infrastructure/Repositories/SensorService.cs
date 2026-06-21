using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class SensorService : ISensorService
{
    private readonly AppDbContext _db;

    public SensorService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<SensorDto> ConnectAsync(Guid deviceId, ConnectSensorRequest req, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Sensor)
            .FirstOrDefaultAsync(d => d.Id == deviceId)
            ?? throw new KeyNotFoundException("Device not found.");

        if (device.Building.UserId != userId)
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        var now = DateTime.UtcNow;

        if (device.Sensor != null)
        {
            device.Sensor.IsConnected = true;
            device.Sensor.ConnectedAt = now;
        }
        else
        {
            var sensor = new VirtualSensor
            {
                Id = Guid.NewGuid(),
                DeviceId = deviceId,
                Name = req.Name,
                SensorType = req.SensorType,
                SensorCode = $"SEN-{Guid.NewGuid().ToString()[..8].ToUpper()}",
                IsConnected = true,
                ConnectedAt = now,
                SamplingIntervalSeconds = req.SamplingIntervalSeconds,
                CreatedAt = now
            };

            await _db.VirtualSensors.AddAsync(sensor);
            device.Sensor = sensor;
        }

        await _db.SaveChangesAsync();

        return MapDto(device.Sensor!, device.Name);
    }

    public async Task DisconnectAsync(Guid deviceId, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Sensor)
            .FirstOrDefaultAsync(d => d.Id == deviceId)
            ?? throw new KeyNotFoundException("Device not found.");

        if (device.Building.UserId != userId)
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        if (device.Sensor == null)
        {
            return;
        }

        device.Sensor.IsConnected = false;
        await _db.SaveChangesAsync();
    }

    public async Task<SensorDto?> GetByDeviceAsync(Guid deviceId, Guid userId)
    {
        var device = await _db.Devices
            .Include(d => d.Building)
            .Include(d => d.Sensor)
            .FirstOrDefaultAsync(d => d.Id == deviceId);

        if (device == null || device.Building.UserId != userId || device.Sensor == null)
        {
            return null;
        }

        return MapDto(device.Sensor, device.Name);
    }

    public async Task<SensorDto?> GetByIdAsync(Guid id)
    {
        var sensor = await _db.VirtualSensors
            .Include(s => s.Device)
            .FirstOrDefaultAsync(s => s.Id == id);

        return sensor == null ? null : MapDto(sensor, sensor.Device.Name);
    }

    private static SensorDto MapDto(VirtualSensor sensor, string deviceName)
    {
        return new SensorDto(
            sensor.Id,
            sensor.DeviceId,
            deviceName,
            sensor.Name,
            sensor.SensorCode,
            sensor.SensorType,
            sensor.IsConnected,
            sensor.ConnectedAt,
            sensor.SamplingIntervalSeconds,
            sensor.LastReadingAt,
            sensor.CreatedAt
        );
    }
}