namespace EnergyMonitoring.Application.DTOs;

public record DashboardResponseDto(
    DashboardSummaryFullDto Summary,
    List<EnergySeriesPointDto> EnergySeries,
    List<TopConsumerDto> TopConsumers,
    List<DashboardRecommendationDto> Recommendations,
    List<DashboardAlertDto> RecentAlerts
);

public record DashboardSummaryFullDto(
    double TodayKwh,
    decimal TodayCost,
    double AvgPowerToday,
    double Co2Today,
    double MonthKwh,
    int UnreadAlertCount,
    int BuildingCount,
    int DeviceCount,
    int ActiveSensorCount,
    double PeakPowerToday,
    int EfficiencyScore
);

public record EnergySeriesPointDto(
    DateTime Timestamp,
    double Kwh,
    double PowerWatts,
    decimal Cost,
    double Co2Kg
);

public record TopConsumerDto(
    string DeviceId,
    string DeviceName,
    string Category,
    string BuildingName,
    double TotalKwh,
    decimal TotalCost,
    double AvgPowerWatts,
    double PeakPowerWatts,
    double Percentage
);

public record DashboardRecommendationDto(
    string Id,
    string DeviceId,
    string DeviceName,
    string Category,
    string Severity,
    string Message,
    double EstimatedSavingsKwh,
    decimal EstimatedSavingsCost
);

public record DashboardAlertDto(
    string Id,
    string Title,
    string Message,
    string Severity,
    string BuildingName,
    string? DeviceName,
    DateTime CreatedAt,
    bool IsRead
);

// SignalR payloads
public record LiveEnergyReadingDto(
    string DeviceId,
    string DeviceName,
    string BuildingId,
    string BuildingName,
    DateTime Timestamp,
    double PowerWatts,
    double Kwh,
    decimal Cost,
    double Co2Kg,
    string Status
);
