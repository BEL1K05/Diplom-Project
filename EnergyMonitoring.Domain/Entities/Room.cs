namespace EnergyMonitoring.Domain.Entities;

public class Room
{
    public Guid Id { get; set; }
    public Guid BuildingId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Floor { get; set; }
    public double AreaSquareMeters { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Building Building { get; set; } = null!;
    public ICollection<Device> Devices { get; set; } = new List<Device>();
}