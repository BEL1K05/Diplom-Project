using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class Device
{
    public Guid Id { get; set; }
    public Guid BuildingId { get; set; }
    public Guid? RoomId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DeviceCategory Category { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public double RatedPowerWatts { get; set; }
    public DeviceStatus Status { get; set; } = DeviceStatus.Active;
    public DevicePriority Priority { get; set; } = DevicePriority.Medium;
    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Building Building { get; set; } = null!;
    public Room? Room { get; set; }
    public VirtualSensor? Sensor { get; set; }
    public ICollection<EnergyReading> EnergyReadings { get; set; } = new List<EnergyReading>();
}