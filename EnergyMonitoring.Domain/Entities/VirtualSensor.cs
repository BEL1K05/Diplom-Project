using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class VirtualSensor
{
    public Guid Id { get; set; }
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SensorCode { get; set; } = string.Empty;
    public SensorType SensorType { get; set; } = SensorType.VirtualMeter;
    public bool IsConnected { get; set; }
    public DateTime? ConnectedAt { get; set; }
    public int SamplingIntervalSeconds { get; set; } = 30;
    public DateTime? LastReadingAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Device Device { get; set; } = null!;
    public ICollection<EnergyReading> EnergyReadings { get; set; } = new List<EnergyReading>();
}