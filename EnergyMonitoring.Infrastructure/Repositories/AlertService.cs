using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class AlertService : IAlertService
{
    private readonly AppDbContext _db;

    public AlertService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PaginatedResponse<AlertDto>> GetAlertsAsync(
        Guid userId,
        int page,
        int pageSize,
        AlertSeverity? severity = null,
        bool? isRead = null)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Alerts
            .Where(a => a.UserId == userId)
            .Include(a => a.Building)
            .AsQueryable();

        if (severity.HasValue)
        {
            query = query.Where(a => a.Severity == severity.Value);
        }

        if (isRead.HasValue)
        {
            query = query.Where(a => a.IsRead == isRead.Value);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var dtos = items.Select(a => new AlertDto(
            a.Id,
            a.BuildingId,
            a.Building.Name,
            a.DeviceId,
            null,
            a.Type,
            a.Severity,
            a.Title,
            a.Message,
            a.ThresholdValue,
            a.ActualValue,
            a.IsRead,
            a.CreatedAt,
            a.ResolvedAt
        ));

        return new PaginatedResponse<AlertDto>(
            dtos,
            total,
            page,
            pageSize,
            (int)Math.Ceiling((double)total / pageSize)
        );
    }

    public async Task<int> GetUnreadCountAsync(Guid userId)
    {
        return await _db.Alerts
            .CountAsync(a => a.UserId == userId && !a.IsRead);
    }

    public async Task MarkAsReadAsync(Guid id, Guid userId)
    {
        var alert = await _db.Alerts
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId)
            ?? throw new KeyNotFoundException("Alert not found.");

        alert.IsRead = true;

        await _db.SaveChangesAsync();
    }

    public async Task ResolveAsync(Guid id, Guid userId)
    {
        var alert = await _db.Alerts
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId)
            ?? throw new KeyNotFoundException("Alert not found.");

        alert.IsRead = true;
        alert.ResolvedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var alert = await _db.Alerts
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId)
            ?? throw new KeyNotFoundException("Alert not found.");

        _db.Alerts.Remove(alert);

        await _db.SaveChangesAsync();
    }
}