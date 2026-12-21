using System.Runtime.InteropServices;
using System.Text.Json;

namespace GasbynOptimizer.Core;

public enum NvLevel { Basic, Moderated, Maximum }

/// <summary>
/// Profily ovladače NVIDIA (jako v NVIDIA Profile Inspectoru): Základní (výchozí), Moderated a Maximum pro celý systém
/// a samostatný profil pro Fortnite. Nastavení se zapisují přímo do ovladače přes NVAPI (DRS), původní hodnoty se zálohují.
/// </summary>
public static class NvidiaProfiles
{
    // Hodnoty nastavení podle ID jako v NVIDIA Profile Inspectoru.
    private const uint Cpl = 390467, Rbar = 983226, NegLod = 1686376, Refresh = 6600001, PreRender = 8102046,
        AfOpt = 8703344, VSync = 11041231, ShaderCache = 11306135, TexQuality = 13510289, AfSample = 15151633,
        AfSetting = 270426537, Power = 274197361, Ansel = 276158834, LowLatency = 277041152, AfMode = 282245910,
        OglCache = 546258734, Threaded = 549528094, CudaP2 = 1343646814;

    private static readonly (uint Id, uint Value)[] ModeratedSet =
    {
        (Cpl, 1), (Rbar, 1), (NegLod, 1), (Refresh, 1), (AfSetting, 16), (Ansel, 0), (LowLatency, 1), (AfMode, 1), (OglCache, 1), (CudaP2, 0)
    };

    private static readonly (uint Id, uint Value)[] MaximumSet =
    {
        (Cpl, 2), (Rbar, 1), (NegLod, 1), (Refresh, 1), (PreRender, 1), (AfOpt, 1), (VSync, 138504007), (ShaderCache, 4294967295),
        (TexQuality, 20), (AfSample, 1), (Power, 1), (Ansel, 0), (LowLatency, 1), (OglCache, 1), (Threaded, 1), (CudaP2, 0)
    };

    private static readonly (uint Id, uint Value)[] FortniteSet =
    {
        (NegLod, 1), (TexQuality, 20), (PreRender, 1), (VSync, 138504007), (Power, 1), (Threaded, 1), (ShaderCache, 4294967295)
    };

    private const string FortniteProfile = "Fortnite";

    private static (uint Id, uint Value)[] Managed => ModeratedSet.Concat(MaximumSet).GroupBy(s => s.Id).Select(g => g.First()).ToArray();

    // --- veřejné API -----------------------------------------------------------------------------

    public static NvLevel DetectLevel()
    {
        using var drs = new Drs();
        var profile = drs.Base();
        if (Matches(drs, profile, MaximumSet)) return NvLevel.Maximum;
        if (Matches(drs, profile, ModeratedSet)) return NvLevel.Moderated;
        return NvLevel.Basic;
    }

    public static bool IsFortniteOn()
    {
        using var drs = new Drs();
        return Matches(drs, drs.Find(FortniteProfile), FortniteSet);
    }

    /// <summary>Nastaví úroveň. Vrátí poznámku, když ovladač některé nastavení nepřijal (jinak prázdný text).</summary>
    public static string ApplyLevel(NvLevel level) =>
        Apply(null, Managed, level switch { NvLevel.Moderated => ModeratedSet, NvLevel.Maximum => MaximumSet, _ => Array.Empty<(uint, uint)>() });

    public static string SetFortnite(bool on) =>
        Apply(FortniteProfile, FortniteSet, on ? FortniteSet : Array.Empty<(uint, uint)>());

    // --- zápis -----------------------------------------------------------------------------------

    private static bool Matches(Drs drs, IntPtr profile, (uint Id, uint Value)[] set)
    {
        foreach (var (id, value) in set)
            if (!drs.TryGet(profile, id, out var current, out _) || current != value) return false;
        return true;
    }

    private static string Apply(string? profileName, (uint Id, uint Value)[] managed, (uint Id, uint Value)[] target)
    {
        using var drs = new Drs();
        var profile = profileName == null ? drs.Base() : drs.Find(profileName);
        var backups = LoadBackup();
        var key = profileName ?? "base";
        if (!backups.TryGetValue(key, out var saved)) backups[key] = saved = new Dictionary<string, long?>();

        // Původní hodnoty se uloží jen jednou, při prvním zásahu. Podle nich se pak „Základní“ vrací.
        foreach (var (id, _) in managed)
            if (!saved.ContainsKey(id.ToString()))
                saved[id.ToString()] = drs.TryGet(profile, id, out var original, out var userSet) && userSet ? (long?)original : null;

        var wanted = target.ToDictionary(t => t.Id, t => t.Value);
        var failed = 0;
        foreach (var (id, _) in managed)
        {
            if (wanted.TryGetValue(id, out var value))
            {
                var rc = drs.Set(profile, id, value);
                if (rc != 0) { failed++; Log.Write("NVAPI: nastavení " + id + " selhalo (kód " + rc + ")"); }
            }
            else if (saved.TryGetValue(id.ToString(), out var original) && original is long old)
                drs.Set(profile, id, unchecked((uint)old));
            else
                drs.Delete(profile, id);
        }

        if (failed > 0 && failed == target.Length)
            throw new InvalidOperationException("Ovladač NVIDIA nepřijal žádné nastavení. Zkus aktualizovat ovladač.");

        drs.Save();
        if (target.Length == 0) backups.Remove(key);
        SaveBackup(backups);
        return failed > 0 ? failed + " nastavení ovladač nepřijal, ostatní jsou použita." : "";
    }

    private static string BackupPath => Path.Combine(AppPaths.DataDir, "nvidia-profile-backup.json");

    private static Dictionary<string, Dictionary<string, long?>> LoadBackup()
    {
        try
        {
            if (File.Exists(BackupPath))
                return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, long?>>>(File.ReadAllText(BackupPath)) ?? new();
        }
        catch (Exception ex) { Log.Write("Záloha profilu NVIDIA se nenačetla: " + ex.Message); }
        return new Dictionary<string, Dictionary<string, long?>>();
    }

    private static void SaveBackup(Dictionary<string, Dictionary<string, long?>> data)
    {
        AppPaths.EnsureDataDir();
        File.WriteAllText(BackupPath, JsonSerializer.Serialize(data));
    }

    // --- NVAPI (DRS) -----------------------------------------------------------------------------

    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr QueryInterface(uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int InitD();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int CreateSessionD(out IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int SessionD(IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int BaseD(IntPtr session, out IntPtr profile);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FindD(IntPtr session, IntPtr name, out IntPtr profile);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int SetD(IntPtr session, IntPtr profile, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int GetD(IntPtr session, IntPtr profile, uint id, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DeleteD(IntPtr session, IntPtr profile, uint id);

    private static T Fn<T>(uint id) where T : Delegate
    {
        var pointer = QueryInterface(id);
        if (pointer == IntPtr.Zero) throw new InvalidOperationException("Funkce NVAPI " + id.ToString("X") + " není v ovladači.");
        return Marshal.GetDelegateForFunctionPointer<T>(pointer);
    }

    // Struktura NVDRS_SETTING_V1: verze, název (2048 znaků UTF-16), ID, typ, umístění, 2x příznak, dvě hodnoty (unie po 4100 bajtech).
    private const int SettingSize = 12320, OffId = 4100, OffType = 4104, OffLocation = 4108, OffPredefined = 4112, OffValue = 8220;
    private const int NameChars = 2048;

    private sealed class Drs : IDisposable
    {
        private readonly IntPtr _session;
        private readonly SetD _set = Fn<SetD>(0x577DD202);
        private readonly GetD _get = Fn<GetD>(0x73BF8338);
        private readonly DeleteD _delete = Fn<DeleteD>(0xE4A26362);
        private readonly SessionD _save = Fn<SessionD>(0xFCBC7E14);
        private readonly SessionD _destroy = Fn<SessionD>(0xDAD9CFF8);
        private readonly BaseD _base = Fn<BaseD>(0xDA8466A0);
        private readonly FindD _find = Fn<FindD>(0x7E4A9A0B);

        public Drs()
        {
            Check(Fn<InitD>(0x0150E828)(), "Inicializace NVAPI");
            Check(Fn<CreateSessionD>(0x0694D52E)(out _session), "Vytvoření relace ovladače");
            try { Check(Fn<SessionD>(0x375DBD6B)(_session), "Načtení nastavení ovladače"); }
            catch { _destroy(_session); throw; }
        }

        private static void Check(int rc, string what)
        {
            if (rc != 0) throw new InvalidOperationException(what + " selhalo (NVAPI kód " + rc + ").");
        }

        public IntPtr Base()
        {
            Check(_base(_session, out var profile), "Nalezení základního profilu");
            return profile;
        }

        public IntPtr Find(string name)
        {
            var buffer = Marshal.AllocHGlobal(NameChars * 2);
            try
            {
                for (var i = 0; i < NameChars; i++) Marshal.WriteInt16(buffer, i * 2, i < name.Length ? name[i] : (char)0);
                var rc = _find(_session, buffer, out var profile);
                if (rc != 0)
                    throw new InvalidOperationException("Profil „" + name + "“ není v ovladači NVIDIA. Aktualizuj ovladač nebo jednou spusť hru.");
                return profile;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static IntPtr NewSetting(uint id)
        {
            var buffer = Marshal.AllocHGlobal(SettingSize);
            for (var i = 0; i < SettingSize; i += 4) Marshal.WriteInt32(buffer, i, 0);
            Marshal.WriteInt32(buffer, 0, SettingSize | (1 << 16));
            Marshal.WriteInt32(buffer, OffId, unchecked((int)id));
            return buffer;
        }

        /// <param name="userSet">true, když hodnotu nastavil uživatel (ne výchozí hodnota ovladače).</param>
        public bool TryGet(IntPtr profile, uint id, out uint value, out bool userSet)
        {
            value = 0;
            userSet = false;
            var buffer = NewSetting(id);
            try
            {
                if (_get(_session, profile, id, buffer) != 0) return false;
                value = unchecked((uint)Marshal.ReadInt32(buffer, OffValue));
                userSet = Marshal.ReadInt32(buffer, OffPredefined) == 0;
                return true;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        public int Set(IntPtr profile, uint id, uint value)
        {
            var buffer = NewSetting(id);
            try
            {
                Marshal.WriteInt32(buffer, OffType, 0);      // DWORD
                Marshal.WriteInt32(buffer, OffLocation, 0);  // aktuální profil
                Marshal.WriteInt32(buffer, OffValue, unchecked((int)value));
                return _set(_session, profile, buffer);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        public int Delete(IntPtr profile, uint id) => _delete(_session, profile, id);

        public void Save() => Check(_save(_session), "Uložení nastavení ovladače");

        public void Dispose() { try { _destroy(_session); } catch { /* konec relace nic nemění */ } }
    }
}
