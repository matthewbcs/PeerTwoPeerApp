namespace LoanSource.Application.SystemInformation;

internal sealed class SystemInfoService(TimeProvider timeProvider) : ISystemInfoService
{
    public SystemInfo GetSystemInfo() => new(timeProvider.GetUtcNow());
}
