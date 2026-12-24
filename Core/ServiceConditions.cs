using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>Podmínky, za kterých se některé služby raději nevypínají.</summary>
internal static class ServiceConditions
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLine, BatteryFlag, Percent, Saver;
        public int LifeTime, FullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);

    /// <summary>Má počítač baterii (notebook, tablet)? Když to nejde zjistit, bere se, že ano.</summary>
    public static bool HasBattery => !GetSystemPowerStatus(out var s) || (s.BatteryFlag & 128) == 0;

    /// <summary>Je počítač v doméně (firemní nebo školní síť)?</summary>
    public static bool InDomain
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", false);
            return !string.IsNullOrWhiteSpace(key?.GetValue("Domain") as string);
        }
    }

    /// <summary>Má některý uživatel nastavený PIN Windows Hello?</summary>
    public static bool HasPin
    {
        get
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\NgcPin\Credentials", false);
                return key != null && key.SubKeyCount > 0;
            }
            catch { return true; }
        }
    }
}
