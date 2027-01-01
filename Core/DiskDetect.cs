using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace GasbynOptimizer.Core;

public enum DiskKind { Unknown, Hdd, Ssd, Nvme }

/// <summary>Jeden fyzický disk a důvod, podle čeho byl typ určen.</summary>
public sealed record DiskInfo(int Number, string Model, double SizeGb, DiskKind Kind, string Evidence, bool IsSystem)
{
    public string KindText => Kind switch { DiskKind.Nvme => "NVMe SSD", DiskKind.Ssd => "SSD", DiskKind.Hdd => "HDD", _ => "nezjištěno" };
}

/// <summary>
/// Rozpoznání disků z několika zdrojů: řadič (NVMe), otáčky přímo z disku (ATA IDENTIFY), penalizace za hledání, TRIM,
/// model a teprve nakonec údaje Windows. Samotné „otáčky 0“ od Windows se neberou jako důkaz SSD, protože je tak hlásí
/// i některé pevné disky za řadiči Intel RST / RAID.
/// </summary>
internal static class DiskDetect
{
    private static readonly Regex HddModel = new(
        @"\bST\d{3,5}(DM|LM|VN|VX|NE|NM|LT|LX)\d|\bWDC? ?WD\d{2,}[A-Z]{4}|\bWD\d{3,}[A-Z]{4}\b|TOSHIBA (DT|MQ|HDW|MG|MK)|\b(DT0\d|MQ0\d|HDW[DLRTE])|HGST|Hitachi|\bH[DTU][SEAN]\d{6}|SAMSUNG HD\d",
        RegexOptions.IgnoreCase);

    private static readonly Regex SsdModel = new(
        @"SSD|NVMe|Solid State|\bWDS\d|\bSA400|\bSUV\d|\bCT\d+(MX|BX|P)\d|\bMZ[- ]?[A-Z0-9]{3}",
        RegexOptions.IgnoreCase);

    private static readonly Lazy<List<DiskInfo>> Cache = new(Detect);

    public static IReadOnlyList<DiskInfo> All => Cache.Value;

    public static DiskInfo? SystemDisk => All.FirstOrDefault(d => d.IsSystem);

    private static List<DiskInfo> Detect()
    {
        var result = new List<DiskInfo>();
        try
        {
            var windows = WindowsDisks();
            var systemNumber = SystemDiskNumber();

            var numbers = new SortedSet<int>(windows.Keys);
            if (systemNumber >= 0) numbers.Add(systemNumber);

            foreach (var number in numbers)
            {
                windows.TryGetValue(number, out var w);
                var s = new Signals { Bus = w.Bus, Media = w.Media, Spindle = w.Spindle, Model = w.Model ?? "" };
                ReadDevice(number, s);
                var (kind, evidence) = Decide(s);
                result.Add(new DiskInfo(number, s.Model, w.SizeGb, kind, evidence, number == systemNumber));
            }

            // Systémový disk se nepodařilo spárovat, ale v počítači je jen jeden.
            if (result.Count == 1 && !result[0].IsSystem) result[0] = result[0] with { IsSystem = true };

            foreach (var d in result)
                Log.Write("Disk " + d.Number + (d.IsSystem ? " (systémový)" : "") + ": " + d.Model + " = " + d.KindText + " [" + d.Evidence + "]");
        }
        catch (Exception ex)
        {
            Log.Write("Disky se nepodařilo zjistit: " + ex.Message);
        }
        return result;
    }

    private sealed class Signals
    {
        public int Bus;
        public int Media;
        public uint? Spindle;
        public string Model = "";
        public bool? SeekPenalty;
        public bool? Trim;
        public int Rotation; // 0 = nezjištěno, 1 = bez otáček, jinak otáčky za minutu
    }

    private static (DiskKind, string) Decide(Signals s)
    {
        if (s.Bus == 17) return (DiskKind.Nvme, "řadič NVMe");
        if (s.Rotation == 1) return (DiskKind.Ssd, "disk hlásí, že nemá otáčky");
        if (s.Rotation > 1) return (DiskKind.Hdd, "disk hlásí " + s.Rotation + " ot/min");
        if (HddModel.IsMatch(s.Model) && !SsdModel.IsMatch(s.Model)) return (DiskKind.Hdd, "model pevného disku");
        if (s.SeekPenalty == true) return (DiskKind.Hdd, "disk má prodlevu při hledání");
        if (SsdModel.IsMatch(s.Model)) return (DiskKind.Ssd, "model SSD");
        if (s.Media == 3) return (DiskKind.Hdd, "údaj Windows");
        if (s.Trim == true && s.SeekPenalty == false) return (DiskKind.Ssd, "podporuje TRIM a nemá prodlevu při hledání");
        if (s.Media == 4) return (DiskKind.Ssd, "údaj Windows");
        if (s.Spindle is > 0 and < uint.MaxValue) return (DiskKind.Hdd, s.Spindle + " ot/min podle Windows");
        return (DiskKind.Unknown, "disk ani Windows typ neuvádí");
    }

    private static Dictionary<int, (int Bus, int Media, uint? Spindle, string Model, double SizeGb)> WindowsDisks()
    {
        var map = new Dictionary<int, (int, int, uint?, string, double)>();
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage",
                "SELECT DeviceId, MediaType, BusType, SpindleSpeed, FriendlyName, Size FROM MSFT_PhysicalDisk");
            foreach (var d in searcher.Get())
            {
                if (!int.TryParse(d["DeviceId"]?.ToString(), out var number)) continue;
                int.TryParse(d["BusType"]?.ToString(), out var bus);
                int.TryParse(d["MediaType"]?.ToString(), out var media);
                uint? spindle = uint.TryParse(d["SpindleSpeed"]?.ToString(), out var rpm) ? rpm : null;
                double.TryParse(d["Size"]?.ToString(), out var size);
                map[number] = (bus, media, spindle, (d["FriendlyName"]?.ToString() ?? "").Trim(), Math.Round(size / 1e9));
            }
        }
        catch (Exception ex) { Log.Write("Seznam disků z Windows selhal: " + ex.Message); }
        return map;
    }

    // --- přímé dotazy na disk (jen čtení) ------------------------------------------------------

    private const uint GenericReadWrite = 0xC0000000;
    private const uint IoctlVolumeExtents = 0x00560000;
    private const uint IoctlStorageQuery = 0x002D1400;
    private const uint IoctlAtaPassThrough = 0x0004D02C;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[]? input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);

    private static SafeFileHandle Open(string path, uint access) => CreateFileW(path, access, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);

    private static int SystemDiskNumber()
    {
        try
        {
            using var volume = Open(@"\\.\" + Environment.SystemDirectory[..2], 0);
            var buffer = new byte[256];
            if (!volume.IsInvalid && DeviceIoControl(volume, IoctlVolumeExtents, null, 0, buffer, buffer.Length, out _, IntPtr.Zero) &&
                BitConverter.ToInt32(buffer, 0) > 0)
                return BitConverter.ToInt32(buffer, 8);
        }
        catch (Exception ex) { Log.Write("Číslo systémového disku selhalo: " + ex.Message); }
        return -1;
    }

    private static byte[]? Property(SafeFileHandle disk, int id)
    {
        var query = new byte[12];
        BitConverter.GetBytes(id).CopyTo(query, 0);
        var buffer = new byte[1024];
        return DeviceIoControl(disk, IoctlStorageQuery, query, query.Length, buffer, buffer.Length, out var got, IntPtr.Zero) && got > 8 ? buffer : null;
    }

    private static string AsciiAt(byte[] buffer, int offset)
    {
        if (offset <= 0 || offset >= buffer.Length) return "";
        var end = Array.IndexOf(buffer, (byte)0, offset);
        return Encoding.ASCII.GetString(buffer, offset, (end < 0 ? buffer.Length : end) - offset).Trim();
    }

    private static void ReadDevice(int number, Signals s)
    {
        var path = @"\\.\PhysicalDrive" + number;
        try
        {
            using (var disk = Open(path, 0))
            {
                if (disk.IsInvalid) return;
                var device = Property(disk, 0);
                if (device != null)
                {
                    var bus = BitConverter.ToInt32(device, 28);
                    if (bus > 0 && (s.Bus == 0 || bus == 17)) s.Bus = bus;
                    var product = AsciiAt(device, BitConverter.ToInt32(device, 16));
                    var vendor = AsciiAt(device, BitConverter.ToInt32(device, 12));
                    if (s.Model.Length == 0) s.Model = (vendor + " " + product).Trim();
                }
                var seek = Property(disk, 7);
                if (seek != null) s.SeekPenalty = seek[8] != 0;
                var trim = Property(disk, 8);
                if (trim != null) s.Trim = trim[8] != 0;
            }

            if (s.Bus != 17 && s.Bus != 7) s.Rotation = AtaRotationRate(path);
        }
        catch (Exception ex) { Log.Write("Dotaz na disk " + number + " selhal: " + ex.Message); }
    }

    /// <summary>Slovo 217 z ATA IDENTIFY DEVICE: 1 = bez otáček (SSD), 1025 až 65534 = otáčky talíře.</summary>
    private static int AtaRotationRate(string path)
    {
        using var disk = Open(path, GenericReadWrite);
        if (disk.IsInvalid) return 0;

        const int header = 48; // ATA_PASS_THROUGH_EX na x64
        var buffer = new byte[header + 512];
        buffer[0] = header;
        buffer[2] = 0x03; // DRDY_REQUIRED | DATA_IN
        BitConverter.GetBytes(512).CopyTo(buffer, 8);
        BitConverter.GetBytes(5).CopyTo(buffer, 12);
        BitConverter.GetBytes((long)header).CopyTo(buffer, 24);
        buffer[46] = 0xEC; // IDENTIFY DEVICE

        if (!DeviceIoControl(disk, IoctlAtaPassThrough, buffer, buffer.Length, buffer, buffer.Length, out _, IntPtr.Zero)) return 0;
        var rate = BitConverter.ToUInt16(buffer, header + 217 * 2);
        return rate == 1 || (rate >= 1025 && rate < 65535) ? rate : 0;
    }
}
