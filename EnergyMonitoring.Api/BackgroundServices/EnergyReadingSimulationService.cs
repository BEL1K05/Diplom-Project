using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Api.BackgroundServices;

public class EnergyReadingSimulationService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<EnergyReadingSimulationService> _logger;
    private readonly IEnergyRealtimeService _realtime;
    private readonly Random _random = new();

    public EnergyReadingSimulationService(
        IServiceProvider services,
        ILogger<EnergyReadingSimulationService> logger,
        IEnergyRealtimeService realtime)
    {
        _services = services;
        _logger = logger;
        _realtime = realtime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Energy simulation service started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await GenerateReadingsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating energy readings.");
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task GenerateReadingsAsync(CancellationToken ct)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await EnsureSensorsForActiveDevicesAsync(db, ct);

        var sensors = await db.VirtualSensors
            .Where(s => s.IsConnected)
            .Include(s => s.Device)
                .ThenInclude(d => d.Building)
            .ToListAsync(ct);

        if (!sensors.Any())
        {
            _logger.LogInformation("No connected sensors found. Readings were not generated.");
            return;
        }

        var now = DateTime.UtcNow;
        var readings = new List<EnergyReading>();
        var liveEvents = new List<(LiveEnergyReadingDto dto, Guid userId)>();

        foreach (var sensor in sensors)
        {
            var device = sensor.Device;
            var building = device.Building;

            if (device.Status != DeviceStatus.Active) continue;

            var seconds = sensor.LastReadingAt.HasValue
                ? Math.Max((now - sensor.LastReadingAt.Value).TotalSeconds, 1)
                : Math.Max(sensor.SamplingIntervalSeconds, 10);

            var intervalHours = seconds / 3600.0;
            var powerWatts = SimulatePower(device, building, now);
            var energyKwh = powerWatts * intervalHours / 1000.0;
            var voltage = 220 + _random.NextDouble() * 20;
            var current = voltage > 0 ? powerWatts / voltage : 0;
            var powerFactor = 0.75 + _random.NextDouble() * 0.25;
            var cost = (decimal)energyKwh * building.EnergyPricePerKwh;
            var isAnomaly = powerWatts > device.RatedPowerWatts * 1.25;

            _logger.LogInformation("Device {Device}: Power={Power}W, Energy={Energy}kWh",
                device.Name, powerWatts, energyKwh);

            readings.Add(new EnergyReading
            {
                Id = Guid.NewGuid(),
                SensorId = sensor.Id,
                DeviceId = device.Id,
                BuildingId = building.Id,
                Timestamp = now,
                PowerWatts = Math.Round(powerWatts, 2),
                EnergyKwh = Math.Round(energyKwh, 6),
                Voltage = Math.Round(voltage, 2),
                CurrentAmps = Math.Round(current, 3),
                PowerFactor = Math.Round(powerFactor, 3),
                FrequencyHz = Math.Round(50 + _random.NextDouble() * 0.2 - 0.1, 3),
                Cost = Math.Round(cost, 4),
                IsAnomaly = isAnomaly,
                CreatedAt = now
            });

            sensor.LastReadingAt = now;

            if (isAnomaly)
                await TryCreateAlertAsync(db, device, building, powerWatts, now, ct);

            var status = isAnomaly ? "Warning" : "Normal";
            liveEvents.Add((new LiveEnergyReadingDto(
                device.Id.ToString(),
                device.Name,
                building.Id.ToString(),
                building.Name,
                now,
                Math.Round(powerWatts, 2),
                Math.Round(energyKwh, 6),
                Math.Round(cost, 4),
                Math.Round(energyKwh * 0.4, 6),
                status
            ), building.UserId));
        }

        if (!readings.Any()) return;

        await db.EnergyReadings.AddRangeAsync(readings, ct);
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Generated {Count} energy readings.", readings.Count);

        // Push SignalR events (fire-and-forget)
        _ = PushSignalREventsAsync(liveEvents);
    }

    private async Task PushSignalREventsAsync(List<(LiveEnergyReadingDto dto, Guid userId)> events)
    {
        foreach (var (dto, userId) in events)
        {
            try
            {
                await _realtime.PushLiveReadingAsync(dto);
                await _realtime.PushDashboardUpdateAsync(userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to push SignalR event.");
            }
        }
    }

    private async Task EnsureSensorsForActiveDevicesAsync(AppDbContext db, CancellationToken ct)
    {
        var devicesWithoutSensors = await db.Devices
            .Where(d => d.Status == DeviceStatus.Active && d.Sensor == null)
            .ToListAsync(ct);

        if (!devicesWithoutSensors.Any()) return;

        var now = DateTime.UtcNow;
        foreach (var device in devicesWithoutSensors)
        {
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
            await db.VirtualSensors.AddAsync(sensor, ct);
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Auto-connected sensors for {Count} active devices.", devicesWithoutSensors.Count);
    }

    private async Task TryCreateAlertAsync(AppDbContext db, Device device, Building building, double powerWatts, DateTime now, CancellationToken ct)
    {
        var cooldown = await db.AlertCooldowns
            .FirstOrDefaultAsync(c => c.DeviceId == device.Id && c.AlertType == AlertType.AbnormalSpike, ct);

        if (cooldown != null && (now - cooldown.LastTriggeredAt).TotalMinutes < 15) return;

        var alert = new Alert
        {
            Id = Guid.NewGuid(),
            UserId = building.UserId,
            BuildingId = building.Id,
            DeviceId = device.Id,
            Type = AlertType.AbnormalSpike,
            Severity = AlertSeverity.Warning,
            Title = $"High Power Draw: {device.Name}",
            Message = $"Device \"{device.Name}\" is consuming {powerWatts:F0}W, exceeding rated power of {device.RatedPowerWatts:F0}W.",
            ThresholdValue = device.RatedPowerWatts * 1.25,
            ActualValue = powerWatts,
            IsRead = false,
            CreatedAt = now
        };

        await db.Alerts.AddAsync(alert, ct);

        if (cooldown == null)
        {
            await db.AlertCooldowns.AddAsync(new AlertCooldown
            {
                Id = Guid.NewGuid(),
                DeviceId = device.Id,
                BuildingId = building.Id,
                AlertType = AlertType.AbnormalSpike,
                LastTriggeredAt = now
            }, ct);
        }
        else
        {
            cooldown.LastTriggeredAt = now;
        }

        // Push alert via SignalR
        try
        {
            await _realtime.PushAlertAsync(building.UserId, new DashboardAlertDto(
                alert.Id.ToString(),
                alert.Title,
                alert.Message,
                alert.Severity.ToString(),
                building.Name,
                device.Name,
                alert.CreatedAt,
                false
            ));
        }
        catch { /* non-critical */ }
    }

    private double SimulatePower(Device device, Building building, DateTime now)
    {
        var hour = now.Hour;
        var isWorkingTime = hour >= building.WorkingHoursStart.Hours && hour < building.WorkingHoursEnd.Hours;
        var rated = Math.Max(device.RatedPowerWatts, 1);

        var factor = device.Category switch
        {
            DeviceCategory.Lighting => isWorkingTime ? RandomBetween(0.65, 1.00) : RandomBetween(0.03, 0.12),
            DeviceCategory.HVAC => isWorkingTime ? RandomBetween(0.55, 1.10) : RandomBetween(0.15, 0.35),
            DeviceCategory.Heating => isWorkingTime ? RandomBetween(0.60, 1.05) : RandomBetween(0.20, 0.45),
            DeviceCategory.Cooling => isWorkingTime ? RandomBetween(0.55, 1.05) : RandomBetween(0.12, 0.30),
            DeviceCategory.OfficeEquipment => isWorkingTime ? RandomBetween(0.35, 0.85) : RandomBetween(0.02, 0.08),
            DeviceCategory.ServerEquipment => RandomBetween(0.75, 1.00),
            DeviceCategory.KitchenEquipment => hour is >= 7 and <= 10 || hour is >= 12 and <= 14
                ? RandomBetween(0.65, 1.10) : RandomBetween(0.05, 0.20),
            DeviceCategory.ProductionEquipment => isWorkingTime ? RandomBetween(0.65, 1.15) : RandomBetween(0.03, 0.15),
            DeviceCategory.SecuritySystem => RandomBetween(0.70, 0.95),
            _ => isWorkingTime ? RandomBetween(0.35, 0.90) : RandomBetween(0.05, 0.20)
        };

        if (_random.NextDouble() < 0.03)
            factor *= RandomBetween(1.25, 1.60);

        return rated * factor;
    }

    private double RandomBetween(double min, double max) => min + _random.NextDouble() * (max - min);
}
