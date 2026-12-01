namespace Paperbunkr.App.Services;

public readonly record struct BatteryStatusSample(int Percentage, bool IsCharging);

public interface IBatteryStatusService
{
    BatteryStatusSample? GetStatus();
}
