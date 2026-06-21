using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class Alert
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BuildingId { get; set; }
    public Guid? DeviceId { get; set; }
    public Guid? SensorId { get; set; }
    public AlertType Type { get; set; }
    public AlertSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public double? ThresholdValue { get; set; }
    public double? ActualValue { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }

    public User User { get; set; } = null!;
    public Building Building { get; set; } = null!;
}