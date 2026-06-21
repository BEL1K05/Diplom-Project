namespace EnergyMonitoring.Domain.Entities;

public class EnergyReading
{
    public Guid Id { get; set; }
    public Guid SensorId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid BuildingId { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public double PowerWatts { get; set; }
    public double EnergyKwh { get; set; }
    public double Voltage { get; set; }
    public double CurrentAmps { get; set; }
    public double PowerFactor { get; set; }
    public double FrequencyHz { get; set; }
    public decimal Cost { get; set; }
    public bool IsAnomaly { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public VirtualSensor Sensor { get; set; } = null!;
    public Device Device { get; set; } = null!;
    public Building Building { get; set; } = null!;
}