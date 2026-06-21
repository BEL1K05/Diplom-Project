using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnergyMonitoring.Infrastructure.Seed;

public class DataSeeder
{
    private readonly AppDbContext _db;
    private readonly ILogger<DataSeeder> _logger;
    private readonly Random _rnd = new(42);

    public DataSeeder(AppDbContext db, ILogger<DataSeeder> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        if (await _db.Users.AnyAsync()) return;

        _logger.LogInformation("Seeding database...");

        var admin = new User
        {
            Id = Guid.NewGuid(), FirstName = "Admin", LastName = "System",
            Email = "admin@energymonitor.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            Role = UserRole.Admin, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-60)
        };
        var user = new User
        {
            Id = Guid.NewGuid(), FirstName = "Ivan", LastName = "Petrenko",
            Email = "user@energymonitor.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("User123!"),
            Role = UserRole.User, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-30)
        };
        await _db.Users.AddRangeAsync(admin, user);
        await _db.SaveChangesAsync();

        var buildings = new List<Building>
        {
            new() { Id = Guid.NewGuid(), UserId = user.Id, Name = "Office Center Lviv",
                Type = BuildingType.Office, Address = "вул. Степана Бандери 1", City = "Lviv",
                Country = "Ukraine", TotalAreaSquareMeters = 2400, NumberOfFloors = 5,
                WorkingHoursStart = TimeSpan.FromHours(8), WorkingHoursEnd = TimeSpan.FromHours(19),
                EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow.AddDays(-28) },
            new() { Id = Guid.NewGuid(), UserId = user.Id, Name = "Retail Store Kyiv",
                Type = BuildingType.Retail, Address = "вул. Хрещатик 22", City = "Kyiv",
                Country = "Ukraine", TotalAreaSquareMeters = 800, NumberOfFloors = 2,
                WorkingHoursStart = TimeSpan.FromHours(9), WorkingHoursEnd = TimeSpan.FromHours(21),
                EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow.AddDays(-20) },
            new() { Id = Guid.NewGuid(), UserId = user.Id, Name = "Warehouse Zone A",
                Type = BuildingType.Warehouse, Address = "вул. Промислова 15", City = "Lviv",
                Country = "Ukraine", TotalAreaSquareMeters = 5000, NumberOfFloors = 1,
                WorkingHoursStart = TimeSpan.FromHours(7), WorkingHoursEnd = TimeSpan.FromHours(20),
                EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow.AddDays(-15) }
        };
        await _db.Buildings.AddRangeAsync(buildings);
        await _db.SaveChangesAsync();

        foreach (var building in buildings)
        {
            await SeedBuildingDevicesAsync(building, user);
        }

        _logger.LogInformation("Database seeding completed.");
    }

    private async Task SeedBuildingDevicesAsync(Building building, User user)
    {
        var roomsData = building.Type switch
        {
            BuildingType.Office => new[] { ("Server Room", 1, 80.0), ("Open Office Floor 1", 1, 400.0), ("Conference Room A", 2, 60.0), ("Kitchen", 2, 40.0) },
            BuildingType.Retail => new[] { ("Sales Floor", 1, 500.0), ("Storage Room", 1, 150.0) },
            _ => new[] { ("Main Hall", 1, 2000.0), ("Loading Zone", 1, 500.0) }
        };

        var rooms = roomsData.Select(r => new Room
        {
            Id = Guid.NewGuid(), BuildingId = building.Id,
            Name = r.Item1, Floor = r.Item2, AreaSquareMeters = r.Item3,
            CreatedAt = building.CreatedAt
        }).ToList();
        await _db.Rooms.AddRangeAsync(rooms);
        await _db.SaveChangesAsync();

        var deviceTemplates = building.Type switch
        {
            BuildingType.Office => new[]
            {
                ("HVAC Unit 1", DeviceCategory.HVAC, rooms[1].Id, 3500.0),
                ("HVAC Unit 2", DeviceCategory.HVAC, rooms[2].Id, 2000.0),
                ("Main Lighting Office", DeviceCategory.Lighting, rooms[1].Id, 1200.0),
                ("Server Rack Primary", DeviceCategory.ServerEquipment, rooms[0].Id, 4000.0),
                ("Server Rack Secondary", DeviceCategory.ServerEquipment, rooms[0].Id, 2500.0),
                ("Kitchen Refrigerator", DeviceCategory.KitchenEquipment, rooms[3].Id, 150.0),
                ("Kitchen Microwave", DeviceCategory.KitchenEquipment, rooms[3].Id, 900.0),
                ("Security System", DeviceCategory.SecuritySystem, rooms[0].Id, 200.0),
                ("Workstations Cluster A", DeviceCategory.OfficeEquipment, rooms[1].Id, 3000.0),
            },
            BuildingType.Retail => new[]
            {
                ("Display Lighting", DeviceCategory.Lighting, rooms[0].Id, 2000.0),
                ("HVAC Retail", DeviceCategory.HVAC, rooms[0].Id, 5000.0),
                ("POS Terminals", DeviceCategory.OfficeEquipment, rooms[0].Id, 500.0),
                ("Refrigerators Row A", DeviceCategory.KitchenEquipment, rooms[1].Id, 3000.0),
            },
            _ => new[]
            {
                ("Overhead Lighting", DeviceCategory.Lighting, rooms[0].Id, 3000.0),
                ("Industrial HVAC", DeviceCategory.HVAC, rooms[0].Id, 8000.0),
                ("Production Line 1", DeviceCategory.ProductionEquipment, rooms[0].Id, 12000.0),
                ("Security Cameras", DeviceCategory.SecuritySystem, rooms[1].Id, 300.0),
            }
        };

        var devices = deviceTemplates.Select(t => new Device
        {
            Id = Guid.NewGuid(), BuildingId = building.Id, RoomId = t.Item3,
            Name = t.Item1, Category = t.Item2, RatedPowerWatts = t.Item4,
            Status = DeviceStatus.Active, Priority = DevicePriority.Medium,
            Manufacturer = "Generic", Model = "GM-" + _rnd.Next(100, 999),
            InstalledAt = building.CreatedAt, CreatedAt = building.CreatedAt
        }).ToList();
        await _db.Devices.AddRangeAsync(devices);
        await _db.SaveChangesAsync();

        var sensors = devices.Select(d => new VirtualSensor
        {
            Id = Guid.NewGuid(), DeviceId = d.Id,
            Name = $"Sensor-{d.Name}", SensorCode = $"SEN-{Guid.NewGuid().ToString()[..8].ToUpper()}",
            SensorType = SensorType.VirtualMeter, IsConnected = true,
            ConnectedAt = d.CreatedAt, SamplingIntervalSeconds = 30,
            LastReadingAt = DateTime.UtcNow.AddMinutes(-1), CreatedAt = d.CreatedAt
        }).ToList();
        await _db.VirtualSensors.AddRangeAsync(sensors);
        await _db.SaveChangesAsync();

        await GenerateHistoricalReadingsAsync(devices, sensors, building);
    }

    private async Task GenerateHistoricalReadingsAsync(List<Device> devices, List<VirtualSensor> sensors, Building building)
    {
        var readings = new List<EnergyReading>();
        var sensorMap = sensors.ToDictionary(s => s.DeviceId);
        var start = DateTime.UtcNow.AddDays(-30);
        var intervalMinutes = 30;

        for (var t = start; t < DateTime.UtcNow.AddMinutes(-5); t = t.AddMinutes(intervalMinutes))
        {
            foreach (var device in devices)
            {
                if (!sensorMap.TryGetValue(device.Id, out var sensor)) continue;
                var power = SimulatePower(device, t, building);
                var intervalHours = intervalMinutes / 60.0;
                var kwh = power * intervalHours / 1000.0;
                var voltage = 220 + _rnd.NextDouble() * 20;
                var pf = 0.75 + _rnd.NextDouble() * 0.25;
                var cost = (decimal)(kwh * (double)building.EnergyPricePerKwh);
                var isAnomaly = power > device.RatedPowerWatts * 1.3;

                readings.Add(new EnergyReading
                {
                    Id = Guid.NewGuid(), SensorId = sensor.Id, DeviceId = device.Id,
                    BuildingId = building.Id, Timestamp = t, PowerWatts = power,
                    EnergyKwh = kwh, Voltage = voltage, CurrentAmps = power / voltage,
                    PowerFactor = pf, FrequencyHz = 50 + _rnd.NextDouble() * 0.2 - 0.1,
                    Cost = cost, IsAnomaly = isAnomaly, CreatedAt = t
                });
            }

            if (readings.Count >= 2000)
            {
                await _db.EnergyReadings.AddRangeAsync(readings);
                await _db.SaveChangesAsync();
                readings.Clear();
            }
        }

        if (readings.Any())
        {
            await _db.EnergyReadings.AddRangeAsync(readings);
            await _db.SaveChangesAsync();
        }
    }

    private double SimulatePower(Device device, DateTime t, Building building)
    {
        var hour = t.Hour;
        var workStart = building.WorkingHoursStart.Hours;
        var workEnd = building.WorkingHoursEnd.Hours;
        var isWorking = hour >= workStart && hour < workEnd;
        var rated = device.RatedPowerWatts;
        double factor;

        factor = device.Category switch
        {
            DeviceCategory.ServerEquipment => 0.85 + _rnd.NextDouble() * 0.15,
            DeviceCategory.HVAC => isWorking ? (0.6 + _rnd.NextDouble() * 0.4) : (0.1 + _rnd.NextDouble() * 0.15),
            DeviceCategory.Lighting => isWorking ? (0.8 + _rnd.NextDouble() * 0.2) : (0.02 + _rnd.NextDouble() * 0.05),
            DeviceCategory.OfficeEquipment => isWorking ? (0.5 + _rnd.NextDouble() * 0.5) : (0.02 + _rnd.NextDouble() * 0.03),
            DeviceCategory.KitchenEquipment => (hour >= 7 && hour <= 9) || (hour >= 12 && hour <= 13) ? (0.7 + _rnd.NextDouble() * 0.3) : (0.05 + _rnd.NextDouble() * 0.1),
            DeviceCategory.SecuritySystem => 0.9 + _rnd.NextDouble() * 0.1,
            DeviceCategory.ProductionEquipment => isWorking ? (0.7 + _rnd.NextDouble() * 0.3) : (0.0 + _rnd.NextDouble() * 0.05),
            _ => isWorking ? (0.4 + _rnd.NextDouble() * 0.6) : (0.1 + _rnd.NextDouble() * 0.2)
        };

        // Occasional spike
        if (_rnd.NextDouble() < 0.005) factor *= 1.35;
        return Math.Round(rated * factor, 2);
    }
}
