using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;
using EnergyMonitoring.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EnergyMonitoring.Infrastructure.Repositories;

public class PdfReportService
{
    private readonly AppDbContext _db;

    public PdfReportService(AppDbContext db)
    {
        _db = db;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> GeneratePdfAsync(Guid reportId, Guid userId)
    {
        var report = await _db.Reports
            .FirstOrDefaultAsync(r => r.Id == reportId && r.UserId == userId)
            ?? throw new KeyNotFoundException("Report not found.");

        var buildingIds = await _db.Buildings
            .Where(b => b.UserId == userId && (report.BuildingId == null || b.Id == report.BuildingId))
            .Select(b => b.Id)
            .ToListAsync();

        var readings = await _db.EnergyReadings
            .Where(r => buildingIds.Contains(r.BuildingId)
                && r.Timestamp >= report.PeriodStart
                && r.Timestamp <= report.PeriodEnd)
            .Include(r => r.Device)
            .Include(r => r.Building)
            .ToListAsync();

        var alerts = await _db.Alerts
            .Where(a => a.UserId == userId
                && a.CreatedAt >= report.PeriodStart
                && a.CreatedAt <= report.PeriodEnd
                && (a.Severity == AlertSeverity.Critical || a.Severity == AlertSeverity.Warning))
            .Include(a => a.Building)
            .Take(10)
            .ToListAsync();

        string buildingName = "All Buildings";
        if (report.BuildingId.HasValue)
        {
            var b = await _db.Buildings.FindAsync(report.BuildingId.Value);
            buildingName = b?.Name ?? "Unknown";
        }

        // Top devices
        var topDevices = readings
            .GroupBy(r => r.DeviceId)
            .Select(g =>
            {
                var device = g.First().Device;
                return (
                    Name: device?.Name ?? "Unknown",
                    Category: device?.Category.ToString() ?? "",
                    Kwh: g.Sum(x => x.EnergyKwh),
                    Cost: g.Sum(x => x.Cost)
                );
            })
            .OrderByDescending(d => d.Kwh)
            .Take(5)
            .ToList();

        // Daily series
        var dailySeries = readings
            .GroupBy(r => r.Timestamp.Date)
            .OrderBy(g => g.Key)
            .Select(g => (Date: g.Key, Kwh: g.Sum(x => x.EnergyKwh), Cost: g.Sum(x => x.Cost)))
            .ToList();

        var totalKwh = readings.Sum(r => r.EnergyKwh);
        var totalCost = readings.Sum(r => r.Cost);
        var peakPower = readings.Any() ? readings.Max(r => r.PowerWatts) : 0;
        var co2 = totalKwh * 0.4;

        // Colors
        var primary = "#0EA5E9";
        var bg = "#F4F7FA";
        var cardBg = Colors.White;
        var textDark = "#0F172A";
        var textMuted = "#64748B";
        var green = "#10B981";
        var warning = "#F59E0B";
        var critical = "#EF4444";
        var border = "#DBE4EE";

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(10).FontColor(textDark));
                page.Background().Background(bg);

                page.Header().Element(header =>
                {
                    header.Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("⚡ EnergyMonitor").Bold().FontSize(18).FontColor(primary);
                            col.Item().Text(report.Name).FontSize(14).FontColor(textDark).Bold();
                            col.Item().Text($"Generated: {report.GeneratedAt:yyyy-MM-dd HH:mm} UTC").FontColor(textMuted).FontSize(9);
                        });
                        row.ConstantItem(120).Column(col =>
                        {
                            col.Item().Text($"Period:").FontColor(textMuted).FontSize(9);
                            col.Item().Text($"{report.PeriodStart:yyyy-MM-dd}").FontSize(9);
                            col.Item().Text($"— {report.PeriodEnd:yyyy-MM-dd}").FontSize(9);
                            col.Item().PaddingTop(4).Text($"Building: {buildingName}").FontColor(textMuted).FontSize(9);
                        });
                    });
                    header.PaddingBottom(12).LineHorizontal(1).LineColor(border);
                });

                page.Content().Column(content =>
                {
                    content.Spacing(16);

                    // Summary cards
                    content.Item().Text("Summary").Bold().FontSize(13);
                    content.Item().Row(row =>
                    {
                        row.Spacing(8);
                        SummaryCard(row.RelativeItem(), "Total Consumption", $"{totalKwh:F2} kWh", primary);
                        SummaryCard(row.RelativeItem(), "Total Cost", $"${totalCost:F2}", green);
                        SummaryCard(row.RelativeItem(), "CO₂ Emissions", $"{co2:F2} kg", warning);
                        SummaryCard(row.RelativeItem(), "Peak Power", $"{peakPower:F0} W", critical);
                    });

                    // Daily consumption table
                    if (dailySeries.Any())
                    {
                        content.Item().Text("Daily Energy Consumption").Bold().FontSize(12);
                        content.Item().Background(cardBg).Border(1).BorderColor(border).Padding(12).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            // header
                            table.Header(h =>
                            {
                                h.Cell().Background(primary).Padding(6).Text("Date").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(primary).Padding(6).Text("Energy (kWh)").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(primary).Padding(6).Text("Cost ($)").FontColor(Colors.White).Bold().FontSize(9);
                            });

                            foreach (var (Date, Kwh, Cost) in dailySeries.Take(20))
                            {
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text(Date.ToString("yyyy-MM-dd")).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text($"{Kwh:F4}").FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text($"${Cost:F4}").FontSize(9);
                            }
                        });
                    }

                    // Top devices
                    if (topDevices.Any())
                    {
                        content.Item().Text("Top Devices by Consumption").Bold().FontSize(12);
                        content.Item().Background(cardBg).Border(1).BorderColor(border).Padding(12).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(primary).Padding(6).Text("Device").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(primary).Padding(6).Text("Category").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(primary).Padding(6).Text("Energy (kWh)").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(primary).Padding(6).Text("Cost ($)").FontColor(Colors.White).Bold().FontSize(9);
                            });

                            foreach (var d in topDevices)
                            {
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text(d.Name).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text(d.Category).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text($"{d.Kwh:F4}").FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(border).Padding(5).Text($"${d.Cost:F4}").FontSize(9);
                            }
                        });
                    }

                    // Alerts section
                    if (alerts.Any())
                    {
                        content.Item().Text("Critical & Warning Alerts").Bold().FontSize(12);
                        content.Item().Background(cardBg).Border(1).BorderColor(border).Padding(12).Column(col =>
                        {
                            col.Spacing(6);
                            foreach (var alert in alerts)
                            {
                                var alertColor = alert.Severity == AlertSeverity.Critical ? critical : warning;
                                col.Item().Row(row =>
                                {
                                    row.ConstantItem(8).Background(alertColor).Height(30);
                                    row.RelativeItem().PaddingLeft(8).Column(innerCol =>
                                    {
                                        innerCol.Item().Text(alert.Title).Bold().FontSize(9).FontColor(alertColor);
                                        innerCol.Item().Text(alert.Message).FontSize(8).FontColor(textMuted);
                                    });
                                    row.ConstantItem(90).AlignRight().Text(alert.CreatedAt.ToString("yyyy-MM-dd HH:mm")).FontSize(8).FontColor(textMuted);
                                });
                            }
                        });
                    }

                    if (!dailySeries.Any() && !topDevices.Any() && !alerts.Any())
                    {
                        content.Item().Background(cardBg).Border(1).BorderColor(border).Padding(20)
                            .Text("No data available for the selected period and building.")
                            .FontColor(textMuted).Italic();
                    }
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("Generated by EnergyMonitor").FontColor(textMuted).FontSize(8);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.Span("Page ").FontSize(8).FontColor(textMuted);
                        text.CurrentPageNumber().FontSize(8).FontColor(textMuted);
                        text.Span(" of ").FontSize(8).FontColor(textMuted);
                        text.TotalPages().FontSize(8).FontColor(textMuted);
                    });
                });
            });
        });

        return pdf.GeneratePdf();
    }

    private static void SummaryCard(IContainer container, string label, string value, string color)
    {
        container.Background(Colors.White).Border(1).BorderColor("#DBE4EE").BorderLeft(3).BorderColor(color).Padding(10).Column(col =>
        {
            col.Item().Text(label).FontSize(8).FontColor("#64748B");
            col.Item().Text(value).Bold().FontSize(13).FontColor(color);
        });
    }
}
