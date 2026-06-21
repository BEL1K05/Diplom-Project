using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using EnergyMonitoring.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EnergyMonitoring.Tests.UnitTests;

public class BuildingServiceTests
{
    private AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task CreateBuilding_ShouldPersistAndReturnDto()
    {
        var db = CreateInMemoryContext();
        var userId = Guid.NewGuid();
        db.Users.Add(new User { Id = userId, FirstName = "Test", LastName = "User", Email = "t@t.com", PasswordHash = "x", IsActive = true });
        await db.SaveChangesAsync();

        var service = new BuildingService(db);
        var req = new EnergyMonitoring.Application.DTOs.CreateBuildingRequest(
            "Test Building", BuildingType.Office, "Test St 1", "Kyiv", "Ukraine",
            500, 2, TimeSpan.FromHours(8), TimeSpan.FromHours(18), 2.64m);

        var result = await service.CreateAsync(req, userId);

        Assert.NotNull(result);
        Assert.Equal("Test Building", result.Name);
        Assert.Equal(BuildingType.Office, result.Type);
        Assert.Equal("Kyiv", result.City);
    }

    [Fact]
    public async Task GetAll_ShouldReturnOnlyUserBuildings()
    {
        var db = CreateInMemoryContext();
        var userId1 = Guid.NewGuid();
        var userId2 = Guid.NewGuid();
        db.Users.AddRange(
            new User { Id = userId1, FirstName = "U1", LastName = "L", Email = "u1@t.com", PasswordHash = "x", IsActive = true },
            new User { Id = userId2, FirstName = "U2", LastName = "L", Email = "u2@t.com", PasswordHash = "x", IsActive = true }
        );
        db.Buildings.AddRange(
            new Building { Id = Guid.NewGuid(), UserId = userId1, Name = "B1", Type = BuildingType.Office, EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow },
            new Building { Id = Guid.NewGuid(), UserId = userId1, Name = "B2", Type = BuildingType.Retail, EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow },
            new Building { Id = Guid.NewGuid(), UserId = userId2, Name = "B3", Type = BuildingType.Warehouse, EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow }
        );
        await db.SaveChangesAsync();

        var service = new BuildingService(db);
        var results = (await service.GetAllAsync(userId1)).ToList();

        Assert.Equal(2, results.Count);
        Assert.All(results, b => Assert.NotEqual("B3", b.Name));
    }

    [Fact]
    public async Task DeleteBuilding_ShouldRemoveFromDb()
    {
        var db = CreateInMemoryContext();
        var userId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        db.Users.Add(new User { Id = userId, FirstName = "T", LastName = "T", Email = "x@x.com", PasswordHash = "x", IsActive = true });
        db.Buildings.Add(new Building { Id = buildingId, UserId = userId, Name = "ToDelete", Type = BuildingType.Office, EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new BuildingService(db);
        await service.DeleteAsync(buildingId, userId);

        Assert.False(await db.Buildings.AnyAsync(b => b.Id == buildingId));
    }
}

public class AlertServiceTests
{
    private AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetUnreadCount_ShouldCountOnlyUnreadForUser()
    {
        var db = CreateInMemoryContext();
        var userId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        db.Users.Add(new User { Id = userId, FirstName = "T", LastName = "T", Email = "a@a.com", PasswordHash = "x", IsActive = true });
        db.Buildings.Add(new Building { Id = buildingId, UserId = userId, Name = "B", Type = BuildingType.Office, EnergyPricePerKwh = 2.64m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        db.Alerts.AddRange(
            new Alert { Id = Guid.NewGuid(), UserId = userId, BuildingId = buildingId, Type = AlertType.AbnormalSpike, Severity = AlertSeverity.Warning, Title = "A1", Message = "M1", IsRead = false, CreatedAt = DateTime.UtcNow },
            new Alert { Id = Guid.NewGuid(), UserId = userId, BuildingId = buildingId, Type = AlertType.AbnormalSpike, Severity = AlertSeverity.Warning, Title = "A2", Message = "M2", IsRead = true, CreatedAt = DateTime.UtcNow },
            new Alert { Id = Guid.NewGuid(), UserId = userId, BuildingId = buildingId, Type = AlertType.AbnormalSpike, Severity = AlertSeverity.Critical, Title = "A3", Message = "M3", IsRead = false, CreatedAt = DateTime.UtcNow }
        );
        await db.SaveChangesAsync();

        var service = new AlertService(db);
        var count = await service.GetUnreadCountAsync(userId);

        Assert.Equal(2, count);
    }
}
