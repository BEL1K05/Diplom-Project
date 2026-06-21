using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Domain.Entities;
using EnergyMonitoring.Domain.Enums;

namespace EnergyMonitoring.Application.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<UserProfileDto> GetProfileAsync(Guid userId);
}

public interface IBuildingService
{
    Task<IEnumerable<BuildingDto>> GetAllAsync(Guid userId);
    Task<BuildingDto?> GetByIdAsync(Guid id, Guid userId);
    Task<BuildingDto> CreateAsync(CreateBuildingRequest request, Guid userId);
    Task<BuildingDto> UpdateAsync(Guid id, UpdateBuildingRequest request, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
    Task<BuildingSummaryDto> GetSummaryAsync(Guid id, Guid userId);
}

public interface IRoomService
{
    Task<IEnumerable<RoomDto>> GetByBuildingAsync(Guid buildingId, Guid userId);
    Task<RoomDto?> GetByIdAsync(Guid id, Guid userId);
    Task<RoomDto> CreateAsync(Guid buildingId, CreateRoomRequest request, Guid userId);
    Task<RoomDto> UpdateAsync(Guid id, CreateRoomRequest request, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
}

public interface IDeviceService
{
    Task<PaginatedResponse<DeviceDto>> GetByBuildingAsync(Guid buildingId, Guid userId, int page, int pageSize, DeviceCategory? category = null, DeviceStatus? status = null);
    Task<DeviceDto?> GetByIdAsync(Guid id, Guid userId);
    Task<DeviceDto> CreateAsync(Guid buildingId, CreateDeviceRequest request, Guid userId);
    Task<DeviceDto> UpdateAsync(Guid id, UpdateDeviceRequest request, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
    Task<DeviceDto> UpdateStatusAsync(Guid id, DeviceStatus status, Guid userId);
}

public interface ISensorService
{
    Task<SensorDto> ConnectAsync(Guid deviceId, ConnectSensorRequest request, Guid userId);
    Task DisconnectAsync(Guid deviceId, Guid userId);
    Task<SensorDto?> GetByDeviceAsync(Guid deviceId, Guid userId);
    Task<SensorDto?> GetByIdAsync(Guid id);
}

public interface IEnergyReadingService
{
    Task<PaginatedResponse<EnergyReadingDto>> GetReadingsAsync(ReadingsQueryDto query, Guid userId);
    Task<IEnumerable<EnergyReadingDto>> GetLatestAsync(Guid userId);
    Task<IEnumerable<EnergyReadingDto>> GetLiveAsync(Guid buildingId, Guid userId);
    Task<IEnumerable<AggregatedEnergyDto>> GetAggregatedAsync(ReadingsQueryDto query, Guid userId);
}

public interface IAnalyticsService
{
    Task<DashboardSummaryDto> GetDashboardAsync(Guid userId);
    Task<BuildingAnalyticsDto> GetBuildingAnalyticsAsync(Guid buildingId, Guid userId, DateTime? from, DateTime? to);
    Task<IEnumerable<DeviceAnalyticsDto>> GetTopDevicesAsync(Guid userId, int count = 10);
    Task<IEnumerable<CategoryConsumptionDto>> GetConsumptionByCategoryAsync(Guid userId, DateTime? from, DateTime? to);
    Task<IEnumerable<PeakHourDto>> GetPeakHoursAsync(Guid userId, Guid? buildingId = null);
    Task<IEnumerable<RecommendationDto>> GetRecommendationsAsync(Guid userId);
}

public interface IAlertService
{
    Task<PaginatedResponse<AlertDto>> GetAlertsAsync(Guid userId, int page, int pageSize, AlertSeverity? severity = null, bool? isRead = null);
    Task<int> GetUnreadCountAsync(Guid userId);
    Task MarkAsReadAsync(Guid id, Guid userId);
    Task ResolveAsync(Guid id, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
}

public interface IReportService
{
    Task<ReportDto> GenerateAsync(ReportRequestDto request, Guid userId);
    Task<IEnumerable<ReportDto>> GetAllAsync(Guid userId);
    Task<ReportDto?> GetByIdAsync(Guid id, Guid userId);
    Task<(byte[] Content, string ContentType, string FileName)> DownloadAsync(Guid id, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
}

public interface IAdminService
{
    Task<IEnumerable<AdminUserDto>> GetUsersAsync();
    Task<SystemSummaryDto> GetSystemSummaryAsync();
    Task<IEnumerable<AggregatedEnergyDto>> GetGlobalConsumptionAsync(DateTime? from, DateTime? to);
    Task SetUserStatusAsync(Guid userId, bool isActive);
}

public interface ISimulationService
{
    Task GenerateReadingsAsync(CancellationToken cancellationToken);
}

public interface IDashboardService
{
    Task<DashboardResponseDto> GetDashboardSummaryAsync(Guid userId);
}

public interface IEnergyRealtimeService
{
    Task PushLiveReadingAsync(LiveEnergyReadingDto reading);
    Task PushDashboardUpdateAsync(Guid userId);
    Task PushAlertAsync(Guid userId, DashboardAlertDto alert);
    Task PushRecommendationAsync(Guid userId, DashboardRecommendationDto rec);
}
