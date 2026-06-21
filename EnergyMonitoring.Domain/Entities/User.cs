using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Domain.Entities;

public class User
{
    public Guid Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Building> Buildings { get; set; } = new List<Building>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    public ICollection<Report> Reports { get; set; } = new List<Report>();
    public ICollection<EnergyThreshold> Thresholds { get; set; } = new List<EnergyThreshold>();
}