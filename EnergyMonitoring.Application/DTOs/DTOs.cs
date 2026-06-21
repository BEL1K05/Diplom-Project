using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Application.DTOs;

// Auth
public record RegisterRequest(string FirstName, string LastName, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, string RefreshToken, UserProfileDto User);
public record UserProfileDto(Guid Id, string FirstName, string LastName, string Email, UserRole Role, DateTime CreatedAt, DateTime? LastLoginAt);

// Buildings
public record CreateBuildingRequest(
    string Name, BuildingType Type, string Address, string City, string Country,
    double TotalAreaSquareMeters, int NumberOfFloors,
    TimeSpan WorkingHoursStart, TimeSpan WorkingHoursEnd, decimal EnergyPricePerKwh);

public record UpdateBuildingRequest(
    string Name, BuildingType Type, string Address, string City, string Country,
    double TotalAreaSquareMeters, int NumberOfFloors,
    TimeSpan WorkingHoursStart, TimeSpan WorkingHoursEnd, decimal EnergyPricePerKwh);

public record BuildingDto(
    Guid Id, string Name, BuildingType Type, string Address, string City, string Country,
    double TotalAreaSquareMeters, int NumberOfFloors,
    TimeSpan WorkingHoursStart, TimeSpan WorkingHoursEnd, decimal EnergyPricePerKwh,
    int DeviceCount, int ActiveSensorCount, DateTime CreatedAt);

public record BuildingSummaryDto(
    Guid Id, string Name, double TodayKwh, double MonthKwh, decimal TodayCost, decimal MonthCost,
    double PeakPowerWatts, int AlertCount, double EnergyIntensity);

// Rooms
public record CreateRoomRequest(string Name, int Floor, double AreaSquareMeters, string? Description);
public record RoomDto(Guid Id, Guid BuildingId, string Name, int Floor, double AreaSquareMeters, string? Description, int DeviceCount, DateTime CreatedAt);

// Devices
public record CreateDeviceRequest(
    Guid? RoomId, string Name, DeviceCategory Category,
    string? Manufacturer, string? Model, double RatedPowerWatts,
    DevicePriority Priority, DateTime? InstalledAt);

public record UpdateDeviceRequest(
    Guid? RoomId, string Name, DeviceCategory Category,
    string? Manufacturer, string? Model, double RatedPowerWatts,
    DeviceStatus Status, DevicePriority Priority);

public record DeviceDto(
    Guid Id, Guid BuildingId, Guid? RoomId, string? RoomName, string Name,
    DeviceCategory Category, string? Manufacturer, string? Model,
    double RatedPowerWatts, DeviceStatus Status, DevicePriority Priority,
    bool HasSensor, bool SensorConnected, double? CurrentPowerWatts,
    DateTime InstalledAt, DateTime CreatedAt);

// Sensors
public record ConnectSensorRequest(string Name, SensorType SensorType, int SamplingIntervalSeconds);
public record SensorDto(
    Guid Id, Guid DeviceId, string DeviceName, string Name, string SensorCode,
    SensorType SensorType, bool IsConnected, DateTime? ConnectedAt,
    int SamplingIntervalSeconds, DateTime? LastReadingAt, DateTime CreatedAt);

// Energy Readings
public record EnergyReadingDto(
    Guid Id, Guid SensorId, Guid DeviceId, string DeviceName, Guid BuildingId,
    DateTime Timestamp, double PowerWatts, double EnergyKwh, double Voltage,
    double CurrentAmps, double PowerFactor, double FrequencyHz, decimal Cost, bool IsAnomaly);

public record AggregatedEnergyDto(DateTime Period, double TotalKwh, double AvgPowerWatts, double PeakPowerWatts, decimal TotalCost);

public record ReadingsQueryDto(
    Guid? BuildingId, Guid? DeviceId, Guid? SensorId,
    DateTime? From, DateTime? To, string Granularity = "hourly",
    int Page = 1, int PageSize = 50);

// Analytics
public record DashboardSummaryDto(
    double TodayKwh, double WeekKwh, double MonthKwh,
    decimal TodayCost, decimal WeekCost, decimal MonthCost,
    int BuildingCount, int DeviceCount, int ActiveSensorCount, int UnreadAlertCount,
    double PeakPowerToday, double AvgPowerToday, double Co2Today);

public record BuildingAnalyticsDto(
    Guid BuildingId, string BuildingName,
    double CurrentPeriodKwh, double PreviousPeriodKwh, double ChangePercent,
    decimal CurrentCost, decimal PreviousCost,
    double EnergyIntensity, List<AggregatedEnergyDto> TimeSeries);

public record DeviceAnalyticsDto(Guid DeviceId, string DeviceName, DeviceCategory Category,
    double TotalKwh, decimal TotalCost, double AvgPowerWatts, double PeakPowerWatts, int AnomalyCount);

public record CategoryConsumptionDto(string Category, double TotalKwh, decimal TotalCost, double Percentage);

public record PeakHourDto(int Hour, double AvgPowerWatts, double TotalKwh);

public record RecommendationDto(string DeviceName, string Category, string Message, string Severity);

// Alerts
public record AlertDto(
    Guid Id, Guid BuildingId, string BuildingName, Guid? DeviceId, string? DeviceName,
    AlertType Type, AlertSeverity Severity, string Title, string Message,
    double? ThresholdValue, double? ActualValue, bool IsRead, DateTime CreatedAt, DateTime? ResolvedAt);

// Reports
public record ReportRequestDto(Guid? BuildingId, string Name, ReportType ReportType,
    DateTime PeriodStart, DateTime PeriodEnd, ReportFormat FileFormat);

public record ReportDto(Guid Id, string Name, ReportType ReportType, DateTime PeriodStart,
    DateTime PeriodEnd, double TotalEnergyKwh, decimal TotalCost, double PeakPowerWatts,
    double AveragePowerWatts, DateTime GeneratedAt, ReportFormat FileFormat);

// Pagination
public record PaginatedResponse<T>(IEnumerable<T> Items, int TotalCount, int Page, int PageSize, int TotalPages);

// Admin
public record AdminUserDto(Guid Id, string FullName, string Email, UserRole Role,
    bool IsActive, DateTime CreatedAt, DateTime? LastLoginAt, int BuildingCount);

public record SystemSummaryDto(int TotalUsers, int TotalBuildings, int TotalDevices,
    int TotalSensors, double TodayKwh, double MonthKwh, int ActiveAlerts);
