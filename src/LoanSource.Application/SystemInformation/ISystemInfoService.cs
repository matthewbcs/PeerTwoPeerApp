namespace LoanSource.Application.SystemInformation;

/// <summary>
/// Example service showing how a request flows from Web, through an Application contract,
/// to something supplied by Infrastructure. Remove it once a real use case does the same job.
/// </summary>
public interface ISystemInfoService
{
    SystemInfo GetSystemInfo();
}
