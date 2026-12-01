using System;
using System.Runtime.InteropServices;

namespace Paperbunkr.App.Services;

public static class BatteryStatusInterop
{
    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
    }

    public static bool IsThrottled()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            if (!Native.GetSystemPowerStatus(out var status))
            {
                return false;
            }

            bool onBattery = status.ACLineStatus == 0;
            bool lowBattery = status.BatteryLifePercent is > 0 and < 20;
            return onBattery && lowBattery;
        }
        catch
        {
            return false;
        }
    }
}
