using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class RoomService : IRoomService
{
    private readonly AppDbContext _db;

    public RoomService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<RoomDto>> GetByBuildingAsync(Guid buildingId, Guid userId)
    {
        await EnsureBuildingOwnershipAsync(buildingId, userId);

        return await _db.Rooms
            .Where(r => r.BuildingId == buildingId)
            .Include(r => r.Devices)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.Name)
            .Select(r => new RoomDto(
                r.Id,
                r.BuildingId,
                r.Name,
                r.Floor,
                r.AreaSquareMeters,
                r.Description,
                r.Devices.Count,
                r.CreatedAt
            ))
            .ToListAsync();
    }

    public async Task<RoomDto?> GetByIdAsync(Guid id, Guid userId)
    {
        var room = await _db.Rooms
            .Include(r => r.Building)
            .Include(r => r.Devices)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null || room.Building.UserId != userId)
        {
            return null;
        }

        return MapDto(room);
    }

    public async Task<RoomDto> CreateAsync(Guid buildingId, CreateRoomRequest req, Guid userId)
    {
        await EnsureBuildingOwnershipAsync(buildingId, userId);

        var room = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingId,
            Name = req.Name,
            Floor = req.Floor,
            AreaSquareMeters = req.AreaSquareMeters,
            Description = req.Description,
            CreatedAt = DateTime.UtcNow
        };

        await _db.Rooms.AddAsync(room);
        await _db.SaveChangesAsync();

        return new RoomDto(
            room.Id,
            room.BuildingId,
            room.Name,
            room.Floor,
            room.AreaSquareMeters,
            room.Description,
            0,
            room.CreatedAt
        );
    }

    public async Task<RoomDto> UpdateAsync(Guid id, CreateRoomRequest req, Guid userId)
    {
        var room = await _db.Rooms
            .Include(r => r.Building)
            .Include(r => r.Devices)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null || room.Building.UserId != userId)
        {
            throw new KeyNotFoundException("Room not found.");
        }

        room.Name = req.Name;
        room.Floor = req.Floor;
        room.AreaSquareMeters = req.AreaSquareMeters;
        room.Description = req.Description;

        await _db.SaveChangesAsync();

        return MapDto(room);
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var room = await _db.Rooms
            .Include(r => r.Building)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null || room.Building.UserId != userId)
        {
            throw new KeyNotFoundException("Room not found.");
        }

        _db.Rooms.Remove(room);
        await _db.SaveChangesAsync();
    }

    private async Task EnsureBuildingOwnershipAsync(Guid buildingId, Guid userId)
    {
        var hasAccess = await _db.Buildings
            .AnyAsync(b => b.Id == buildingId && b.UserId == userId);

        if (!hasAccess)
        {
            throw new UnauthorizedAccessException("Access denied.");
        }
    }

    private static RoomDto MapDto(Room room)
    {
        return new RoomDto(
            room.Id,
            room.BuildingId,
            room.Name,
            room.Floor,
            room.AreaSquareMeters,
            room.Description,
            room.Devices.Count,
            room.CreatedAt
        );
    }
}