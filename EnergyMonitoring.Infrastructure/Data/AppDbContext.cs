using EnergyMonitoring.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<VirtualSensor> VirtualSensors => Set<VirtualSensor>();
    public DbSet<EnergyReading> EnergyReadings => Set<EnergyReading>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<EnergyThreshold> EnergyThresholds => Set<EnergyThreshold>();
    public DbSet<AlertCooldown> AlertCooldowns => Set<AlertCooldown>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e => {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).IsRequired().HasMaxLength(256);
            e.Property(u => u.FirstName).IsRequired().HasMaxLength(100);
            e.Property(u => u.LastName).IsRequired().HasMaxLength(100);
        });

        modelBuilder.Entity<Building>(e => {
            e.HasKey(b => b.Id);
            e.HasIndex(b => b.UserId);
            e.Property(b => b.Name).IsRequired().HasMaxLength(200);
            e.Property(b => b.EnergyPricePerKwh).HasPrecision(18, 4);
            e.HasOne(b => b.User).WithMany(u => u.Buildings).HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Room>(e => {
            e.HasKey(r => r.Id);
            e.Property(r => r.Name).IsRequired().HasMaxLength(200);
            e.HasOne(r => r.Building).WithMany(b => b.Rooms).HasForeignKey(r => r.BuildingId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Device>(e => {
            e.HasKey(d => d.Id);
            e.HasIndex(d => d.BuildingId);
            e.Property(d => d.Name).IsRequired().HasMaxLength(200);
            e.HasOne(d => d.Building).WithMany(b => b.Devices).HasForeignKey(d => d.BuildingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(d => d.Room).WithMany(r => r.Devices).HasForeignKey(d => d.RoomId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<VirtualSensor>(e => {
            e.HasKey(s => s.Id);
            e.HasIndex(s => s.DeviceId).IsUnique();
            e.HasIndex(s => s.SensorCode).IsUnique();
            e.HasOne(s => s.Device).WithOne(d => d.Sensor).HasForeignKey<VirtualSensor>(s => s.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EnergyReading>(e => {
            e.HasKey(r => r.Id);
            e.HasIndex(r => r.Timestamp);
            e.HasIndex(r => r.BuildingId);
            e.HasIndex(r => r.DeviceId);
            e.HasIndex(r => r.SensorId);
            e.Property(r => r.Cost).HasPrecision(18, 6);
            e.HasOne(r => r.Sensor).WithMany(s => s.EnergyReadings).HasForeignKey(r => r.SensorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Device).WithMany(d => d.EnergyReadings).HasForeignKey(r => r.DeviceId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(r => r.Building).WithMany(b => b.EnergyReadings).HasForeignKey(r => r.BuildingId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Alert>(e => {
            e.HasKey(a => a.Id);
            e.HasIndex(a => a.UserId);
            e.HasOne(a => a.User).WithMany(u => u.Alerts).HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Building).WithMany(b => b.Alerts).HasForeignKey(a => a.BuildingId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Report>(e => {
            e.HasKey(r => r.Id);
            e.Property(r => r.TotalCost).HasPrecision(18, 4);
            e.HasOne(r => r.User).WithMany(u => u.Reports).HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EnergyThreshold>(e => {
            e.HasKey(t => t.Id);
            e.Property(t => t.MaxMonthlyCost).HasPrecision(18, 4);
            e.HasOne(t => t.User).WithMany(u => u.Thresholds).HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.Building).WithMany().HasForeignKey(t => t.BuildingId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
