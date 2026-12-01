using System.Runtime.InteropServices;

namespace Paperbunkr.App.Services;

public sealed class BatteryStatusService : IBatteryStatusService
{
    private const byte BatteryFlagNoBattery = 128;

    private const byte BatteryLifePercentUnknown = 255;

    private const byte AcLineStatusOnline = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte Reserved1;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus systemPowerStatus);

    public BatteryStatusSample? GetStatus()
    {
        if (!GetSystemPowerStatus(out var status) || status.BatteryFlag == BatteryFlagNoBattery)
        {
            return null;
        }

        if (status.BatteryLifePercent == BatteryLifePercentUnknown)
        {
            return null;
        }

        return new BatteryStatusSample(status.BatteryLifePercent, status.ACLineStatus == AcLineStatusOnline);
    }
}
