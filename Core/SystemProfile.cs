using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GasbynOptimizer.Core;

public enum GpuVendor { Unknown, Nvidia, Amd, Intel }

public sealed record GpuInfo(string Name, GpuVendor Vendor, double VramGb = 0, string Driver = "");

public sealed record RamModule(string Slot, string Maker, string Part, double SizeGb, string Type, int Speed, int Rated);

/// <summary>Zjištěný hardware a systém tohoto počítače. Podle něj se určuje, co je podporované a doporučené.</summary>
public sealed class SystemProfile
{
    public string WindowsName { get; private set; } = "Windows";
    public string WindowsVersion { get; private set; } = ""; // např. 24H2
    public int Build { get; private set; }
    public int Ubr { get; private set; }
    public string Architecture { get; private set; } = "";
    public DateTime? WindowsInstalled { get; private set; }
    public bool IsWindows11 => Build >= 22000;

    public string CpuName { get; private set; } = "";
    public string CpuVendor { get; private set; } = ""; // "Intel", "AMD" nebo prázdné, když se nepodařilo zjistit
    public int Cores { get; private set; }
    public int Threads { get; private set; }
    public int PerformanceCores { get; private set; }
    public int EfficiencyCores { get; private set; }
    public int CpuBaseMhz { get; private set; }
    public double CacheL3Mb { get; private set; }
    public string CpuSocket { get; private set; } = "";

    public IReadOnlyList<GpuInfo> Gpus { get; private set; } = Array.Empty<GpuInfo>();
    public IReadOnlyList<string> Displays { get; private set; } = Array.Empty<string>();

    public string BoardVendor { get; private set; } = "";
    public string BoardModel { get; private set; } = "";
    public string BoardRevision { get; private set; } = "";
    public string Chipset { get; private set; } = "";
    public string SystemModel { get; private set; } = "";
    public string BiosVersion { get; private set; } = "";
    public DateTime? BiosDate { get; private set; }
    public bool? IsUefi { get; private set; }

    /// <summary>true = notebook, false = stolní PC, null = nepodařilo se zjistit.</summary>
    public bool? IsLaptop { get; private set; }
    public bool IsVirtualMachine { get; private set; }

    public IReadOnlyList<DiskInfo> Disks { get; private set; } = Array.Empty<DiskInfo>();

    /// <summary>true = systémový disk je SSD, false = HDD, null = nepodařilo se zjistit.</summary>
    public bool? SystemDriveIsSsd { get; private set; }

    /// <summary>true = systémový disk je NVMe, false = jiný typ (SATA SSD nebo HDD), null = nepodařilo se zjistit.</summary>
    public bool? SystemDriveIsNvme { get; private set; }
    public string DiskOverride { get; private set; } = "";
    public string TypeOverride { get; private set; } = "";

    /// <summary>true = počítač má Wi-Fi adaptér, false = nemá, null = nepodařilo se zjistit.</summary>
    public bool? HasWifi { get; private set; }
    public IReadOnlyList<string> NetworkAdapters { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> AudioDevices { get; private set; } = Array.Empty<string>();

    public double RamGb { get; private set; }
    public double RamUsableGb { get; private set; }
    public IReadOnlyList<RamModule> RamModules { get; private set; } = Array.Empty<RamModule>();
    public int RamSlots { get; private set; }
    /// <summary>"DDR3", "DDR4", "DDR5"… nebo prázdné, když se nepodařilo zjistit.</summary>
    public string RamType { get; private set; } = "";
    /// <summary>Aktuální takt paměti v MHz (efektivní, podle Windows), 0 = nezjištěno.</summary>
    public int RamSpeedMhz { get; private set; }
    public int RamRatedMhz { get; private set; }
    /// <summary>true = Secure Boot je zapnutý, false = vypnutý, null = nepodařilo se zjistit.</summary>
    public bool? SecureBootOn { get; private set; }
    /// <summary>true = virtualizace (VT-x/AMD-V) je povolená ve firmwaru, false = vypnutá, null = nepodařilo se zjistit.</summary>
    public bool? VirtualizationOn { get; private set; }
    public string TpmVersion { get; private set; } = "";

    public bool HasGpu(GpuVendor vendor) => Gpus.Any(g => g.Vendor == vendor);

    public bool HasIntelArc => Gpus.Any(g => g.Vendor == GpuVendor.Intel &&
                                             g.Name.Contains("Arc", StringComparison.OrdinalIgnoreCase));

    public string GpuText => Gpus.Count == 0 ? "nezjištěno" : string.Join(", ", Gpus.Select(g => g.Name));

    public string BoardText => string.IsNullOrWhiteSpace(BoardVendor) && string.IsNullOrWhiteSpace(BoardModel)
        ? "nezjištěno"
        : (BoardVendor + " " + BoardModel).Trim();

    public string TypeText => IsLaptop switch { true => "Notebook", false => "Stolní PC", _ => "nezjištěno" };

    public string DriveText => SystemDriveIsNvme == true ? "NVMe SSD" : SystemDriveIsSsd switch { true => "SSD", false => "HDD", _ => "nezjištěno" };

    public string SecureBootText => SecureBootOn switch { true => "zapnutý", false => "vypnutý", _ => "nezjištěno" };
    public string VirtualizationText => VirtualizationOn switch { true => "zapnutá", false => "vypnutá", _ => "nezjištěno" };

    /// <summary>Jednořádkové shrnutí pod nadpisem stránky.</summary>
    public string Summary
    {
        get
        {
            var parts = new List<string> { WindowsName };
            if (CpuName.Length > 0) parts.Add(CpuName);
            if (Gpus.Count > 0) parts.Add(Gpus[0].Name);
            if (IsLaptop == true) parts.Add("notebook");
            return string.Join("  ·  ", parts);
        }
    }

    /// <summary>Kompletní výpis pro kartu „Tento počítač“ a pro zkopírování.</summary>
    public string Details
    {
        get
        {
            var l = new List<string>();
            void Head(string title) { if (l.Count > 0) l.Add(""); l.Add(title.ToUpperInvariant()); }
            void Row(string name, string value) => l.Add(name + ":  " + (value.Length > 0 ? value : "nezjištěno"));

            Head("Operační systém");
            Row("Windows", WindowsName + (WindowsVersion.Length > 0 ? " " + WindowsVersion : ""));
            Row("Sestavení", Build + (Ubr > 0 ? "." + Ubr : "") + (Architecture.Length > 0 ? "  ·  " + Architecture : ""));
            if (WindowsInstalled is { } installed) Row("Nainstalováno", installed.ToString("d. M. yyyy"));

            Head("Procesor");
            Row("Model", CpuName);
            var cores = Cores > 0 ? Cores + " jader, " + Threads + " vláken" : "";
            if (EfficiencyCores > 0) cores += "  (" + PerformanceCores + " výkonných + " + EfficiencyCores + " úsporných)";
            Row("Jádra", cores);
            if (CpuBaseMhz > 0) Row("Základní takt", CpuBaseMhz + " MHz");
            if (CacheL3Mb > 0) Row("L3 cache", CacheL3Mb.ToString("0.#") + " MB");
            if (CpuSocket.Length > 0) Row("Patice", CpuSocket);

            Head("Grafika a monitory");
            if (Gpus.Count == 0) Row("Grafická karta", "");
            foreach (var g in Gpus)
                Row("Grafická karta", g.Name + (g.VramGb >= 1 ? "  ·  " + g.VramGb.ToString("0.#") + " GB" : "") +
                                      (g.Driver.Length > 0 ? "  ·  ovladač " + g.Driver : ""));
            foreach (var d in Displays) Row("Monitor", d);

            Head("Paměť RAM");
            Row("Velikost", RamGb > 0 ? RamGb.ToString("0.#") + " GB" + (RamUsableGb > 0 ? "  (využitelných " + RamUsableGb.ToString("0.#") + " GB)" : "") : "");
            Row("Typ", RamType);
            Row("Takt", RamSpeedMhz > 0 ? RamSpeedMhz + " MHz" : "");
            if (RamModules.Count > 0) Row("Obsazené sloty", RamModules.Count + (RamSlots >= RamModules.Count ? " z " + RamSlots : ""));
            foreach (var m in RamModules)
                Row(m.Slot.Length > 0 ? m.Slot : "Modul", (m.SizeGb.ToString("0.#") + " GB " + m.Type + "  " + m.Maker + " " + m.Part).Trim() +
                                                          (m.Rated > 0 ? "  ·  až " + m.Rated + " MHz" : ""));
            if (RamSpeedMhz > 0 && RamRatedMhz > RamSpeedMhz + 100)
                l.Add("Tip: paměť zvládne " + RamRatedMhz + " MHz, ale běží na " + RamSpeedMhz + " MHz. V BIOSu zkontroluj profil XMP / EXPO.");

            Head("Základní deska a BIOS");
            Row("Deska", BoardText);
            Row("Revize", BoardRevision);
            if (Chipset.Length > 0) Row("Čipset", Chipset);
            if (SystemModel.Length > 0) Row("Model počítače", SystemModel);
            Row("BIOS", BiosVersion + (BiosDate is { } bios ? "  (" + bios.ToString("d. M. yyyy") + ")" : ""));
            Row("Režim startu", IsUefi switch { true => "UEFI", false => "Legacy (CSM)", _ => "" });
            Row("Secure Boot", SecureBootText);
            Row("TPM", TpmVersion);
            Row("Virtualizace (VT-x/AMD-V)", VirtualizationText);

            Head("Typ počítače a disky");
            Row("Typ počítače", TypeText + (IsVirtualMachine ? " (virtuální počítač)" : "") + (TypeOverride.Length > 0 ? "  (nastaveno ručně)" : ""));
            Row("Systémový disk", DriveText + (DiskOverride.Length > 0 ? "  (nastaveno ručně)" : ""));
            foreach (var d in Disks)
                Row("Disk " + d.Number + (d.IsSystem ? " (Windows)" : ""),
                    (d.Model + (d.SizeGb > 0 ? "  ·  " + d.SizeGb + " GB" : "")).Trim() + "  ·  " + d.KindText + "  [" + d.Evidence + "]");

            Head("Síť a zvuk");
            foreach (var n in NetworkAdapters) Row("Síťová karta", n);
            foreach (var a in AudioDevices) Row("Zvuk", a);
            return string.Join(Environment.NewLine, l);
        }
    }

    // --- detekce -----------------------------------------------------------------------------

    private static readonly string[] IgnoredAdapters =
    {
        "Remote Display", "Virtual", "Parsec", "Meta Virtual", "Hyper-V", "Citrix", "Idd"
    };

    private static readonly int[] LaptopChassis = { 8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32 };
    private static readonly int[] DesktopChassis = { 3, 4, 5, 6, 7, 13, 15, 16, 17, 23, 24, 35, 36 };

    private static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var cleaned = text.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace("(r)", "");
        return Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    /// <summary>Výrobci místo údaje často vyplní zástupný text, ten se zahodí.</summary>
    private static string Real(string? text)
    {
        var t = Clean(text);
        return Regex.IsMatch(t, @"^(none|n/?a|default( string)?|unknown|undefined|not (specified|applicable|available)|to be filled.*|system (product name|manufacturer|version|serial).*|o\.?e\.?m\.?|x+\.?x*|0+(\.0+)?)$",
            RegexOptions.IgnoreCase) ? "" : t;
    }

    private static List<ManagementBaseObject> Query(string scope, string wql)
    {
        var result = new List<ManagementBaseObject>();
        try
        {
            using var searcher = new ManagementObjectSearcher(scope, wql);
            foreach (var item in searcher.Get())
                result.Add(item);
        }
        catch (Exception ex)
        {
            Log.Write("Dotaz na hardware selhal (" + wql + "): " + ex.Message);
        }
        return result;
    }

    private static string Text(ManagementBaseObject item, string property)
    {
        try { return Clean(item[property]?.ToString()); }
        catch { return ""; }
    }

    private static long Number(ManagementBaseObject item, string property) =>
        long.TryParse(Text(item, property), out var value) ? value : 0;

    private static string RegText(string subKey, string name)
    {
        try
        {
            using var root = Reg.Base(true);
            using var key = root.OpenSubKey(subKey, false);
            return Clean(key?.GetValue(name)?.ToString());
        }
        catch { return ""; }
    }

    private const string Cim = @"root\cimv2";

    public static SystemProfile Detect()
    {
        var p = new SystemProfile();
        var settings = AppSettings.Load();

        // Každá část zvlášť: chyba jedné nesmí shodit zbytek.
        Parallel.Invoke(
            () => Safe("Windows", p.DetectWindows),
            () => Safe("procesor", p.DetectCpu),
            () => Safe("grafika", p.DetectGpus),
            () => Safe("monitory", p.DetectDisplays),
            () => Safe("deska", p.DetectBoard),
            () => Safe("paměť", p.DetectRam),
            () => Safe("síť a zvuk", p.DetectNetworkAndAudio),
            () => Safe("zabezpečení", p.DetectFirmware),
            () => Safe("disky", () => p.Disks = DiskDetect.All));

        Safe("typ počítače", p.DetectType);
        p.ApplyOverrides(settings);

        Log.Write("Systém: " + p.Summary + " | deska: " + p.BoardText + " | disk: " + p.DriveText + " | typ: " + p.TypeText);
        return p;
    }

    private static void Safe(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { Log.Write("Zjištění selhalo (" + what + "): " + ex.Message); }
    }

    private void ApplyOverrides(AppSettings settings)
    {
        var system = Disks.FirstOrDefault(d => d.IsSystem);
        if (system != null && system.Kind != DiskKind.Unknown)
        {
            SystemDriveIsSsd = system.Kind != DiskKind.Hdd;
            SystemDriveIsNvme = system.Kind == DiskKind.Nvme;
        }

        DiskOverride = settings.DiskOverride;
        if (DiskOverride is "hdd" or "ssd" or "nvme")
        {
            SystemDriveIsSsd = DiskOverride != "hdd";
            SystemDriveIsNvme = DiskOverride == "nvme";
        }

        TypeOverride = settings.TypeOverride;
        if (TypeOverride is "desktop" or "laptop") IsLaptop = TypeOverride == "laptop";
    }

    /// <summary>Typ systémového disku včetně ručního nastavení (pro katalog optimalizací).</summary>
    internal static bool? SystemDiskIsSsd()
    {
        var choice = AppSettings.Load().DiskOverride;
        if (choice is "hdd" or "ssd" or "nvme") return choice != "hdd";
        var kind = DiskDetect.SystemDisk?.Kind ?? DiskKind.Unknown;
        return kind == DiskKind.Unknown ? null : kind != DiskKind.Hdd;
    }

    private void DetectWindows()
    {
        const string nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        Build = Environment.OSVersion.Version.Build;
        var os = Query(Cim, "SELECT Caption, OSArchitecture FROM Win32_OperatingSystem").FirstOrDefault();
        if (os != null)
        {
            var caption = Text(os, "Caption").Replace("Microsoft ", "");
            if (caption.Length > 0) WindowsName = caption;
            Architecture = Text(os, "OSArchitecture");
        }
        WindowsVersion = RegText(nt, "DisplayVersion");
        if (WindowsVersion.Length == 0) WindowsVersion = RegText(nt, "ReleaseId");
        int.TryParse(RegText(nt, "UBR"), out var ubr);
        Ubr = ubr;
        if (long.TryParse(RegText(nt, "InstallDate"), out var seconds) && seconds > 0)
            WindowsInstalled = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
    }

    private void DetectCpu()
    {
        var all = Query(Cim, "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L3CacheSize, SocketDesignation FROM Win32_Processor");
        var cpu = all.FirstOrDefault();
        CpuName = cpu != null ? Text(cpu, "Name") : "";
        if (CpuName.Length == 0) CpuName = RegText(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");

        var maker = cpu != null ? Text(cpu, "Manufacturer") : "";
        if (maker.Length == 0) maker = RegText(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "VendorIdentifier");
        var both = maker + " " + CpuName;
        if (both.Contains("Intel", StringComparison.OrdinalIgnoreCase)) CpuVendor = "Intel";
        else if (both.Contains("AMD", StringComparison.OrdinalIgnoreCase)) CpuVendor = "AMD";

        Cores = (int)all.Sum(c => Number(c, "NumberOfCores"));
        Threads = (int)all.Sum(c => Number(c, "NumberOfLogicalProcessors"));
        if (Threads == 0) Threads = Environment.ProcessorCount;
        if (cpu != null)
        {
            CpuBaseMhz = (int)Number(cpu, "MaxClockSpeed");
            CacheL3Mb = Number(cpu, "L3CacheSize") / 1024.0;
            var socket = Real(cpu["SocketDesignation"]?.ToString());
            if (socket.Length > 0 && !socket.StartsWith("CPU", StringComparison.OrdinalIgnoreCase)) CpuSocket = socket;
        }
        DetectHybridCores();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship, byte[]? buffer, ref int length);

    /// <summary>U hybridních procesorů (Intel 12. generace a novější) rozliší výkonná a úsporná jádra.</summary>
    private void DetectHybridCores()
    {
        var length = 0;
        GetLogicalProcessorInformationEx(0, null, ref length);
        if (length <= 0) return;
        var buffer = new byte[length];
        if (!GetLogicalProcessorInformationEx(0, buffer, ref length)) return;

        var classes = new List<byte>();
        for (var offset = 0; offset + 10 <= length;)
        {
            var size = BitConverter.ToInt32(buffer, offset + 4);
            if (size <= 0) break;
            classes.Add(buffer[offset + 9]); // EfficiencyClass
            offset += size;
        }
        if (classes.Distinct().Count() < 2) return;
        var top = classes.Max();
        PerformanceCores = classes.Count(c => c == top);
        EfficiencyCores = classes.Count - PerformanceCores;
    }

    private static GpuVendor VendorOf(string name, string compat, string pnp)
    {
        if (pnp.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase)) return GpuVendor.Nvidia;
        if (pnp.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase)) return GpuVendor.Amd;
        if (pnp.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase)) return GpuVendor.Intel;
        var text = name + " " + compat;
        if (text.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("GeForce", StringComparison.OrdinalIgnoreCase)) return GpuVendor.Nvidia;
        if (text.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("ATI ", StringComparison.Ordinal)) return GpuVendor.Amd;
        if (text.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return GpuVendor.Intel;
        return GpuVendor.Unknown;
    }

    /// <summary>Skutečná velikost paměti grafiky z registru. Win32_VideoController ukazuje nejvýš 4 GB.</summary>
    private static double VramFromRegistry(string name)
    {
        const string cls = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        try
        {
            using var root = Reg.Base(true);
            using var parent = root.OpenSubKey(cls, false);
            if (parent == null) return 0;
            foreach (var sub in parent.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
            {
                using var key = parent.OpenSubKey(sub, false);
                if (Clean(key?.GetValue("DriverDesc")?.ToString()) != name) continue;
                var raw = key!.GetValue("HardwareInformation.qwMemorySize") ?? key.GetValue("HardwareInformation.MemorySize");
                long bytes = raw switch
                {
                    long v => v,
                    int v => (uint)v,
                    byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                    byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                    _ => 0
                };
                return Math.Round(bytes / 1073741824.0, 1);
            }
        }
        catch (Exception ex) { Log.Write("Paměť grafiky se nepodařilo zjistit: " + ex.Message); }
        return 0;
    }

    private void DetectGpus()
    {
        var found = new List<(GpuInfo Gpu, bool Pci)>();
        foreach (var video in Query(Cim, "SELECT Name, AdapterCompatibility, PNPDeviceID, DriverVersion, AdapterRAM FROM Win32_VideoController"))
        {
            var name = Text(video, "Name");
            if (name.Length == 0) continue;
            if (IgnoredAdapters.Any(i => name.Contains(i, StringComparison.OrdinalIgnoreCase))) continue;

            var pnp = Text(video, "PNPDeviceID");
            var vendor = VendorOf(name, Text(video, "AdapterCompatibility"), pnp);
            var driver = Text(video, "DriverVersion");
            if (name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
            {
                if (vendor == GpuVendor.Unknown) continue;
                name = vendor + " grafika (chybí ovladač)";
                driver = "";
            }
            else if (vendor == GpuVendor.Nvidia)
            {
                var digits = driver.Replace(".", "");
                if (digits.Length >= 5) driver = digits[^5..^2] + "." + digits[^2..];
            }
            var vram = VramFromRegistry(name);
            if (vram <= 0) vram = Math.Round(Number(video, "AdapterRAM") / 1073741824.0, 1);
            if (found.Any(f => f.Gpu.Name == name)) continue;
            found.Add((new GpuInfo(name, vendor, vram, driver), pnp.StartsWith("PCI", StringComparison.OrdinalIgnoreCase)));
        }
        if (found.Any(f => f.Pci)) found = found.Where(f => f.Pci).ToList();
        // Samostatná karta (víc paměti) jde první.
        Gpus = found.Select(f => f.Gpu).OrderByDescending(g => g.Vendor == GpuVendor.Nvidia).ThenByDescending(g => g.VramGb).ToList();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string? device, uint number, ref DisplayDevice info, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string device, int mode, byte[] devMode);

    private void DetectDisplays()
    {
        var list = new List<string>();
        for (uint i = 0; i < 16; i++)
        {
            var device = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevicesW(null, i, ref device, 0)) break;
            if ((device.StateFlags & 1) == 0) continue; // není připojený k ploše

            var mode = new byte[220]; // DEVMODEW
            BitConverter.GetBytes((ushort)220).CopyTo(mode, 68);
            if (!EnumDisplaySettingsW(device.DeviceName, -1, mode)) continue;
            var width = BitConverter.ToInt32(mode, 172);
            var height = BitConverter.ToInt32(mode, 176);
            var hz = BitConverter.ToInt32(mode, 184);
            list.Add(width + " × " + height + " @ " + hz + " Hz" + ((device.StateFlags & 4) != 0 ? "  (hlavní)" : ""));
        }
        Displays = list;
    }

    private void DetectBoard()
    {
        const string bios = @"HARDWARE\DESCRIPTION\System\BIOS";
        var board = Query(Cim, "SELECT Manufacturer, Product, Version FROM Win32_BaseBoard").FirstOrDefault();

        string Pick(string property, string registry)
        {
            var value = board != null ? Real(Text(board, property)) : "";
            return value.Length > 0 ? value : Real(RegText(bios, registry));
        }

        BoardVendor = Pick("Manufacturer", "BaseBoardManufacturer");
        BoardModel = Pick("Product", "BaseBoardProduct");
        BoardRevision = Pick("Version", "BaseBoardVersion");

        var chip = Regex.Match(BoardModel, @"(?<![A-Z0-9])(A320|B350|X370|B450|X470|A520|B550|X570|A620|B650E?|X670E?|B840|B850|X870E?|H610|B660|H670|Z690|B760|H770|Z790|H810|B860|Z890|H410|B460|H470|Z490|H510|B560|H570|Z590|H310|B360|B365|H370|Z370|Z390|H110|B150|B250|Z170|Z270|X299|TRX40|TRX50|WRX80|WRX90|H81|B85|H87|Z87|H97|Z97)(?![0-9])", RegexOptions.IgnoreCase);
        if (chip.Success) Chipset = chip.Value.ToUpperInvariant();

        var model = (Real(RegText(bios, "SystemManufacturer")) + " " + Real(RegText(bios, "SystemProductName"))).Trim();
        if (model.Length > 0 && !model.EndsWith(BoardModel.Length > 0 ? BoardModel : "?", StringComparison.OrdinalIgnoreCase)) SystemModel = model;

        BiosVersion = Real(RegText(bios, "BIOSVersion"));
        if (DateTime.TryParseExact(RegText(bios, "BIOSReleaseDate"), "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var date))
            BiosDate = date;

        IsVirtualMachine = Regex.IsMatch(model + " " + BoardVendor + " " + BiosVersion, "VMware|VirtualBox|innotek|QEMU|Virtual Machine|KVM|Xen", RegexOptions.IgnoreCase);
    }

    private void DetectRam()
    {
        var modules = new List<RamModule>();
        foreach (var m in Query(Cim, "SELECT * FROM Win32_PhysicalMemory"))
        {
            var smbios = Number(m, "SMBIOSMemoryType");
            var legacy = Number(m, "MemoryType");
            var type = smbios switch
            {
                34 => "DDR5", 26 => "DDR4", 24 => "DDR3", 21 => "DDR2", 20 => "DDR",
                35 => "LPDDR5", 30 => "LPDDR4", 29 => "LPDDR3", 28 => "LPDDR2", 27 => "LPDDR",
                _ => legacy switch { 26 => "DDR4", 24 => "DDR3", 21 => "DDR2", 20 => "DDR", _ => "" }
            };
            var speed = (int)Number(m, "ConfiguredClockSpeed");
            var rated = (int)Number(m, "Speed");
            if (speed == 0) speed = rated;
            var part = Real(m["PartNumber"]?.ToString());
            if (type.Length == 0)
            {
                // Některé desky typ neuvedou: odhadne se z napětí a taktu.
                var voltage = Number(m, "ConfiguredVoltage");
                if (voltage is >= 1050 and <= 1150 && speed >= 4000) type = "DDR5";
                else if (voltage == 1200 && speed >= 2000) type = "DDR4";
                else if (voltage is 1350 or 1500 && speed is >= 800 and <= 2400) type = "DDR3";
                else if (speed >= 4800) type = "DDR5";
            }
            modules.Add(new RamModule(Real(m["DeviceLocator"]?.ToString()), Real(m["Manufacturer"]?.ToString()), part,
                Math.Round(Number(m, "Capacity") / 1073741824.0, 1), type, speed, rated));
        }
        RamModules = modules;
        RamSlots = (int)Query(Cim, "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray").Sum(a => Number(a, "MemoryDevices"));
        RamType = modules.Select(m => m.Type).FirstOrDefault(t => t.Length > 0) ?? "";
        RamSpeedMhz = modules.Where(m => m.Speed > 0).Select(m => m.Speed).DefaultIfEmpty(0).Min();
        RamRatedMhz = modules.Where(m => m.Rated > 0).Select(m => m.Rated).DefaultIfEmpty(0).Min();

        var computer = Query(Cim, "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem").FirstOrDefault();
        if (computer != null) RamUsableGb = Math.Round(Number(computer, "TotalPhysicalMemory") / 1073741824.0, 1);
        var installed = modules.Sum(m => m.SizeGb);
        RamGb = installed > 0 ? Math.Round(installed) : Math.Round(RamUsableGb);
    }

    private void DetectNetworkAndAudio()
    {
        var adapters = Query(Cim, "SELECT Name, NetConnectionID FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE");
        if (adapters.Count > 0)
        {
            HasWifi = adapters.Any(a =>
            {
                var text = (Text(a, "Name") + " " + Text(a, "NetConnectionID")).ToLowerInvariant();
                return text.Contains("wi-fi") || text.Contains("wifi") || text.Contains("wireless") || text.Contains("wlan") || text.Contains("802.11");
            });
            NetworkAdapters = adapters.Select(a => Text(a, "Name"))
                .Where(n => n.Length > 0 && !Regex.IsMatch(n, "Virtual|VPN|TAP-|Bluetooth|Hyper-V|VMware|WAN Miniport", RegexOptions.IgnoreCase))
                .Distinct().ToList();
        }
        AudioDevices = Query(Cim, "SELECT Name FROM Win32_SoundDevice").Select(a => Text(a, "Name")).Where(n => n.Length > 0).Distinct().ToList();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFirmwareType(out uint type);

    private void DetectFirmware()
    {
        if (GetFirmwareType(out var firmware) && firmware is 1 or 2) IsUefi = firmware == 2;

        var state = RegText(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled");
        if (state.Length > 0) SecureBootOn = state != "0";
        else if (IsUefi == false) SecureBootOn = false;

        // Když běží hypervisor (Hyper-V, VBS), procesor hlásí virtualizaci jako vypnutou, i když zapnutá je.
        var computer = Query(Cim, "SELECT HypervisorPresent FROM Win32_ComputerSystem").FirstOrDefault();
        if (computer != null && bool.TryParse(Text(computer, "HypervisorPresent"), out var hypervisor) && hypervisor)
            VirtualizationOn = true;
        else
        {
            var cpu = Query(Cim, "SELECT VirtualizationFirmwareEnabled FROM Win32_Processor").FirstOrDefault();
            if (cpu != null && bool.TryParse(Text(cpu, "VirtualizationFirmwareEnabled"), out var enabled)) VirtualizationOn = enabled;
        }

        var tpm = Query(@"root\cimv2\Security\MicrosoftTpm", "SELECT SpecVersion FROM Win32_Tpm").FirstOrDefault();
        if (tpm != null) TpmVersion = Text(tpm, "SpecVersion").Split(',')[0].Trim();
    }

    /// <summary>
    /// Notebook nebo stolní PC podle víc údajů. Baterie sama nestačí (záložní zdroj UPS se hlásí také jako baterie).
    /// </summary>
    private void DetectType()
    {
        var score = 0;
        var enclosure = Query(Cim, "SELECT ChassisTypes FROM Win32_SystemEnclosure").FirstOrDefault();
        if (enclosure?["ChassisTypes"] is ushort[] chassis)
        {
            if (chassis.Any(c => LaptopChassis.Contains(c))) score += 3;
            else if (chassis.Any(c => DesktopChassis.Contains(c))) score -= 3;
        }
        var computer = Query(Cim, "SELECT PCSystemType FROM Win32_ComputerSystem").FirstOrDefault();
        var kind = computer != null ? Number(computer, "PCSystemType") : 0;
        if (kind == 2) score += 2;
        else if (kind is 1 or 3) score -= 2;
        if (Query(Cim, "SELECT Name FROM Win32_Battery").Count > 0) score += 2;
        else score -= 1;
        // Bez jakéhokoli údaje o skříni a systému nerozhodujeme jen podle chybějící baterie.
        IsLaptop = score > 0 ? true : score < -1 ? false : null;
    }
}

/// <summary>Pravidla podpory optimalizací. Vrací důvod nepodpory, nebo null, když je vše v pořádku.</summary>
public static class Needs
{
    public static string? Windows10(SystemProfile p) =>
        p.IsWindows11 ? "Určeno pro Windows 10." : null;

    public static string? Desktop(SystemProfile p) =>
        p.IsLaptop == true ? "Určeno pro stolní PC. Na notebooku zvyšuje spotřebu a zahřívání." : null;

    public static string? Laptop(SystemProfile p) =>
        p.IsLaptop == false ? "Určeno pro notebooky." : null;

    public static string? Nvidia(SystemProfile p) =>
        p.HasGpu(GpuVendor.Nvidia) ? null : "Vyžaduje grafickou kartu NVIDIA.";

    public static string? AmdGpu(SystemProfile p) =>
        p.HasGpu(GpuVendor.Amd) ? null : "Vyžaduje grafickou kartu AMD Radeon.";

    public static string? IntelCpu(SystemProfile p) =>
        p.CpuVendor == "Intel" ? null : "Vyžaduje procesor Intel.";

    public static string? AmdCpu(SystemProfile p) =>
        p.CpuVendor == "AMD" ? null : "Vyžaduje procesor AMD.";

    public static string? HagsGpu(SystemProfile p) =>
        p.HasGpu(GpuVendor.Nvidia) || p.HasGpu(GpuVendor.Amd) || p.HasIntelArc
            ? null
            : "Vyžaduje grafiku NVIDIA GeForce, AMD Radeon nebo Intel Arc.";

    /// <summary>Neznámý typ disku se bere jako podporovaný, jen jednoznačné HDD je nepodporované.</summary>
    public static string? Ssd(SystemProfile p) =>
        p.SystemDriveIsSsd == false ? "Vyžaduje systém na SSD disku." : null;

    /// <summary>Wi-Fi optimalizace dávají smysl jen na počítači s Wi-Fi adaptérem.</summary>
    public static string? Wifi(SystemProfile p) =>
        p.HasWifi == false ? "Tento počítač nemá Wi-Fi adaptér." : null;

    /// <summary>Optimalizace pro pevný disk. Na SSD a NVMe je nepodporovaná (jen pokročilý režim).</summary>
    public static string? Hdd(SystemProfile p) =>
        p.SystemDriveIsSsd == true ? "Určeno pro systém na pevném disku (HDD). Tvůj systémový disk je SSD." : null;

    /// <summary>Optimalizace pro NVMe disk.</summary>
    public static string? Nvme(SystemProfile p) =>
        p.SystemDriveIsNvme == false ? "Vyžaduje systémový disk NVMe." : null;

    public static string? Asus(SystemProfile p) =>
        p.BoardVendor.Contains("ASUS", StringComparison.OrdinalIgnoreCase) ? null : "Vyžaduje základní desku nebo notebook ASUS.";

    public static string? Msi(SystemProfile p) =>
        p.BoardVendor.Contains("Micro-Star", StringComparison.OrdinalIgnoreCase) ||
        p.BoardVendor.Contains("MSI", StringComparison.OrdinalIgnoreCase)
            ? null
            : "Vyžaduje základní desku nebo notebook MSI.";
}
