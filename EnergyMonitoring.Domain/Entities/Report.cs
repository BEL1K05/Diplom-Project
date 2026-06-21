using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class Report
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? BuildingId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ReportType ReportType { get; set; }
    public DateTime PeriodStart { get; set; } = DateTime.UtcNow;
    public DateTime PeriodEnd { get; set; } = DateTime.UtcNow;
    public double TotalEnergyKwh { get; set; }
    public decimal TotalCost { get; set; }
    public double PeakPowerWatts { get; set; }
    public double AveragePowerWatts { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public ReportFormat FileFormat { get; set; }
    public string? FileContent { get; set; }

    public User User { get; set; } = null!;
}