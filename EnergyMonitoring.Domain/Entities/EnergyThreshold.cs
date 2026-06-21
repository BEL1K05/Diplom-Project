namespace EnergyMonitoring.Domain.Entities;

public class EnergyThreshold
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BuildingId { get; set; }
    public Guid? DeviceId { get; set; }
    public double? MaxPowerWatts { get; set; }
    public double? MaxDailyEnergyKwh { get; set; }
    public decimal? MaxMonthlyCost { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public Building Building { get; set; } = null!;
}