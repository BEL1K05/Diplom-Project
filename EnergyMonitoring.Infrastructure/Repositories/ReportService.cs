using System.Text;
using System.Text.Json;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class ReportService : IReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReportDto> GenerateAsync(ReportRequestDto req, Guid userId)
    {
        var periodStart = ToUtc(req.PeriodStart);
        var periodEnd = ToUtc(req.PeriodEnd);

        var buildingIds = await _db.Buildings
            .Where(b => b.UserId == userId)
            .Select(b => b.Id)
            .ToListAsync();

        if (req.BuildingId.HasValue && !buildingIds.Contains(req.BuildingId.Value))
            throw new UnauthorizedAccessException("Access denied.");

        var query = _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId) && r.Timestamp >= periodStart && r.Timestamp <= periodEnd)
            .Include(r => r.Device)
            .AsQueryable();

        if (req.BuildingId.HasValue)
            query = query.Where(r => r.BuildingId == req.BuildingId.Value);

        var readings = await query.ToListAsync();

        string? content = req.FileFormat == ReportFormat.PDF
            ? null
            : (req.FileFormat == ReportFormat.CSV ? GenerateCsv(readings) : GenerateJson(req, readings));

        var report = new Report
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            BuildingId = req.BuildingId,
            Name = req.Name,
            ReportType = req.ReportType,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            TotalEnergyKwh = readings.Sum(r => r.EnergyKwh),
            TotalCost = readings.Sum(r => r.Cost),
            PeakPowerWatts = readings.Any() ? readings.Max(r => r.PowerWatts) : 0,
            AveragePowerWatts = readings.Any() ? readings.Average(r => r.PowerWatts) : 0,
            GeneratedAt = DateTime.UtcNow,
            FileFormat = req.FileFormat,
            FileContent = content
        };

        await _db.Reports.AddAsync(report);
        await _db.SaveChangesAsync();
        return MapDto(report);
    }

    public async Task<IEnumerable<ReportDto>> GetAllAsync(Guid userId)
    {
        var reports = await _db.Reports
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.GeneratedAt)
            .ToListAsync();
        return reports.Select(MapDto);
    }

    public async Task<ReportDto?> GetByIdAsync(Guid id, Guid userId)
    {
        var report = await _db.Reports.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
        return report == null ? null : MapDto(report);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)> DownloadAsync(Guid id, Guid userId)
    {
        var report = await _db.Reports.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId)
            ?? throw new KeyNotFoundException("Report not found.");

        if (report.FileFormat == ReportFormat.PDF)
        {
            var pdfSvc = new PdfReportService(_db);
            var pdfBytes = await pdfSvc.GeneratePdfAsync(report.Id, userId);
            return (pdfBytes, "application/pdf", $"{report.Name.Replace(" ", "_")}.pdf");
        }

        var bytes = Encoding.UTF8.GetBytes(report.FileContent ?? string.Empty);
        var contentType = report.FileFormat == ReportFormat.CSV ? "text/csv" : "application/json";
        var extension = report.FileFormat == ReportFormat.CSV ? "csv" : "json";
        return (bytes, contentType, $"{report.Name.Replace(" ", "_")}.{extension}");
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var report = await _db.Reports.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId)
            ?? throw new KeyNotFoundException("Report not found.");
        _db.Reports.Remove(report);
        await _db.SaveChangesAsync();
    }

    private static string GenerateCsv(IEnumerable<EnergyReading> readings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Timestamp,Device,Category,PowerWatts,EnergyKwh,Cost,IsAnomaly");
        foreach (var r in readings)
            sb.AppendLine($"{r.Timestamp:O},{r.Device.Name},{r.Device.Category},{r.PowerWatts},{r.EnergyKwh},{r.Cost},{r.IsAnomaly}");
        return sb.ToString();
    }

    private static string GenerateJson(ReportRequestDto req, IEnumerable<EnergyReading> readings)
    {
        var list = readings.ToList();
        return JsonSerializer.Serialize(new
        {
            Period = new { PeriodStart = ToUtc(req.PeriodStart), PeriodEnd = ToUtc(req.PeriodEnd) },
            TotalKwh = list.Sum(r => r.EnergyKwh),
            TotalCost = list.Sum(r => r.Cost),
            Readings = list.Select(r => new { r.Timestamp, Device = r.Device.Name, r.PowerWatts, r.EnergyKwh, r.Cost })
        });
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };

    private static ReportDto MapDto(Report report) => new(
        report.Id, report.Name, report.ReportType, report.PeriodStart, report.PeriodEnd,
        report.TotalEnergyKwh, report.TotalCost, report.PeakPowerWatts, report.AveragePowerWatts,
        report.GeneratedAt, report.FileFormat);
}
