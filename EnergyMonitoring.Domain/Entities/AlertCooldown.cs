using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class AlertCooldown
{
    public Guid Id { get; set; }
    public Guid? DeviceId { get; set; }
    public Guid? BuildingId { get; set; }
    public AlertType AlertType { get; set; }
    public DateTime LastTriggeredAt { get; set; } = DateTime.UtcNow;
}