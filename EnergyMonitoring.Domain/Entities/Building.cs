using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class Building
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public BuildingType Type { get; set; }
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double TotalAreaSquareMeters { get; set; }
    public int NumberOfFloors { get; set; }
    public TimeSpan WorkingHoursStart { get; set; } = TimeSpan.FromHours(8);
    public TimeSpan WorkingHoursEnd { get; set; } = TimeSpan.FromHours(18);
    public decimal EnergyPricePerKwh { get; set; } = 2.50m;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<Device> Devices { get; set; } = new List<Device>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    public ICollection<EnergyReading> EnergyReadings { get; set; } = new List<EnergyReading>();
}