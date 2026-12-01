using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace cYo.Common.Win32;

public static class UXTheme
{

    private static class Native
    {

        public static readonly int DWMWA_USE_IMMERSIVE_DARK_MODE = GetDwmDarkModeAttribute();

        #region Constants
        public const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800;

        public const int WM_THEMECHANGED = 0x031A;

        public static int YES = 1;

        public const int LVM_FIRST = 0x1000;
        public const int LVM_GETHEADER = LVM_FIRST + 31;
        #endregion

        #region Enum/Struct
        public enum PreferredAppMode
        {
            Default,
            AllowDark,
            ForceDark,
            ForceLight,
            Max
        }

        public struct RECT
        {
            public int left;

            public int top;

            public int right;

            public int bottom;

            public RECT(int l, int t, int r_, int b)
            {
                left = l; top = t; right = r_; bottom = b;
            }
        }

        public enum ComboBoxButtonState
        {
            STATE_SYSTEM_NONE = 0,
            STATE_SYSTEM_INVISIBLE = 0x8000,
            STATE_SYSTEM_PRESSED = 8
        }

        public struct COMBOBOXINFO
        {
            public int cbSize;

            public RECT rcItem;

            public RECT rcButton;

            public ComboBoxButtonState buttonState;

            public IntPtr hwndCombo;

            public IntPtr hwndEdit;

            public IntPtr hwndList;
        }
        #endregion

        #region Functions
        [DllImport("user32.dll")]
        public static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO pcbi);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);

        [DllImport("uxtheme.dll", EntryPoint = "#133", SetLastError = true)]
        internal static extern bool AllowDarkModeForWindow(IntPtr hWnd, bool allow);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        internal static extern bool AllowDarkModeForApp(bool allow);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        internal static extern PreferredAppMode SetPreferredAppMode(PreferredAppMode mode);

        [DllImport("uxtheme.dll", EntryPoint = "#136", ExactSpelling = true)]
        internal static extern void FlushMenuThemes();

        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        private const uint GW_CHILD = 5;
        private const uint GW_HWNDNEXT = 2;

        internal static IEnumerable<IntPtr> EnumChildWindows(IntPtr parent)
        {
            IntPtr child = GetWindow(parent, GW_CHILD);
            while (child != IntPtr.Zero)
            {
                yield return child;
                child = GetWindow(child, GW_HWNDNEXT);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        #endregion

    }

    public static bool IsDarkModeSupported = false;

    public static void Initialize()
    {
        IsDarkModeSupported = Native.DWMWA_USE_IMMERSIVE_DARK_MODE != 0;

        Native.AllowDarkModeForApp(true);
        Native.SetPreferredAppMode(Native.PreferredAppMode.ForceDark);

        Native.FlushMenuThemes();
    }

    public static void SetWindowTheme(IntPtr hwnd)
    {
        if (!IsDarkModeSupported || hwnd == IntPtr.Zero) return;

        Native.AllowDarkModeForWindow(hwnd, true);
        Native.SetWindowTheme(hwnd, "DarkMode_Explorer", null);

        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref Native.YES, sizeof(int));

        Native.FlushMenuThemes();
    }

    public static void SetControlTheme(IntPtr hwnd, string themeClass = "DarkMode_Explorer", string subClass = null)
    {
        if (!IsDarkModeSupported || hwnd == IntPtr.Zero) return;

        Native.SetWindowTheme(hwnd, themeClass, subClass);
        Native.AllowDarkModeForWindow(hwnd, true);
    }

    public static void SetComboBoxTheme(IntPtr hwnd)
    {
        if (!IsDarkModeSupported || hwnd == IntPtr.Zero) return;

        Native.SetWindowTheme(hwnd, null, "DarkMode_CFD::Combobox");
        Native.COMBOBOXINFO pcbi = default(Native.COMBOBOXINFO);
        pcbi.cbSize = Marshal.SizeOf((object)pcbi);
        Native.GetComboBoxInfo(hwnd, ref pcbi);

        IntPtr listHandle = pcbi.hwndList;
        if (listHandle != IntPtr.Zero)
        {
            Native.SetWindowTheme(listHandle, "DarkMode_Explorer", null);
        }
    }

    public static void SetListViewTheme(IntPtr hwnd)
    {
        if (!IsDarkModeSupported || hwnd == IntPtr.Zero) return;

        SetControlTheme((hwnd));

        IntPtr columnHeaderHandle = Native.SendMessage(hwnd, Native.LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
        if (columnHeaderHandle != IntPtr.Zero)
        {
            Native.SetWindowTheme(columnHeaderHandle, "DarkMode_ItemsView", null);
        }
    }

    public static void SetTabControlTheme(IntPtr hwnd)
    {
        if (!IsDarkModeSupported || hwnd == IntPtr.Zero) return;

        Native.SetWindowTheme(hwnd, null, "DarkMode::FileExplorerBannerContainer");
    }

    private static int GetDwmDarkModeAttribute()
    {
        var build = Environment.OSVersion.Version.Build;
        return (build < 17763) ? 0 : (build >= 18985) ? 20 : 19;
    }
}
