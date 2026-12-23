using System.Runtime.InteropServices;
using System.Text.Json;

namespace GasbynOptimizer.Core;

/// <summary>
/// Limit FPS pro programy, které nepotřebují vykreslovat rychle (chat, launchery, nástroje, prohlížeče).
/// Zapisuje do profilu programu v ovladači NVIDIA nastavení „Frame Rate Limiter“ (FRL_FPS_ID z NVAPI). Hry se nemění.
/// </summary>
public static partial class NvidiaProfiles
{
    private const uint FrameLimit = 0x10835002;
    private const string OwnPrefix = "Gasbyn FPS: ";

    public static readonly (uint Fps, string Label, string[] Exes)[] FrameLimits =
    {
        (120, "OBS, TikTok LIVE Studio, prohlížeče (YouTube, Kick, TikTok), VLC", new[]
        {
            "obs64.exe", "TikTok LIVE Studio.exe", "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vlc.exe"
        }),
        (90, "Visual Studio Code", new[] { "Code.exe" }),
        (60, "Discord, Spotify, Steam, Epic a další launchery, chaty, LagoFast, Streamer.bot, Speaker.bot, terminál, nástroje, Gasbyn Optimizer", new[]
        {
            "Discord.exe", "Spotify.exe", "steamwebhelper.exe", "EpicGamesLauncher.exe", "Battle.net.exe", "EADesktop.exe", "upc.exe",
            "Riot Client.exe", "GalaxyClient.exe", "CurseForge.exe", "Overwolf.exe", "LagoFast.exe", "Streamer.bot.exe", "Speaker.bot.exe",
            "ms-teams.exe", "slack.exe", "Telegram.exe", "WhatsApp.exe", "WindowsTerminal.exe", "nvidiaProfileInspector.exe",
            "Intelligent standby list cleaner ISLC.exe", "GasbynOptimizer.exe", "lghub.exe", "iCUE.exe", "RazerAppEngine.exe"
        }),
        (45, "Bongo Cat, Wallpaper Engine", new[] { "BongoCat.exe", "wallpaper32.exe", "wallpaper64.exe" })
    };

    private sealed class LimitBackup
    {
        public long? Original { get; set; }
        public bool Created { get; set; }
    }

    private static string LimitBackupPath => Path.Combine(AppPaths.DataDir, "nvidia-fps-limits-backup.json");

    private static Dictionary<string, LimitBackup> LoadLimitBackup()
    {
        try
        {
            if (File.Exists(LimitBackupPath))
                return JsonSerializer.Deserialize<Dictionary<string, LimitBackup>>(File.ReadAllText(LimitBackupPath)) ?? new();
        }
        catch (Exception ex) { Log.Write("Záloha limitů FPS se nenačetla: " + ex.Message); }
        return new Dictionary<string, LimitBackup>();
    }

    private static void SaveLimitBackup(Dictionary<string, LimitBackup> data)
    {
        AppPaths.EnsureDataDir();
        File.WriteAllText(LimitBackupPath, JsonSerializer.Serialize(data));
    }

    /// <summary>Jsou limity zapnuté? Po přeinstalaci ovladače, která je smazala, vrací false.</summary>
    public static bool LoadLimits()
    {
        if (!LoadState().Limits) return false;
        var backup = LoadLimitBackup();
        if (backup.Count == 0) return false;

        using var drs = new Drs();
        foreach (var exe in backup.Keys)
            if (drs.FindApplication(exe) is { } profile && drs.TryGet(profile, FrameLimit, out var value, out _) && value > 0)
                return true;
        return false;
    }

    public static string SetLimits(bool on)
    {
        var note = on ? ApplyLimits() : RemoveLimits();
        var state = LoadState();
        state.Limits = on;
        SaveState(state);
        return note;
    }

    private static string ApplyLimits()
    {
        using var drs = new Drs();
        var backup = LoadLimitBackup();
        var originals = new Dictionary<IntPtr, long?>();  // víc programů může sdílet jeden profil
        var done = 0;
        var failed = 0;

        foreach (var (fps, _, exes) in FrameLimits)
            foreach (var exe in exes)
            {
                try
                {
                    var created = false;
                    var profile = drs.FindApplication(exe) ?? drs.CreateApplication(OwnPrefix + exe, exe, out created);
                    if (!originals.TryGetValue(profile, out var original))
                        originals[profile] = original = drs.TryGet(profile, FrameLimit, out var old, out var userSet) && userSet ? old : null;
                    if (!backup.ContainsKey(exe)) backup[exe] = new LimitBackup { Original = original, Created = created };

                    var rc = drs.Set(profile, FrameLimit, fps);
                    if (rc != 0) throw new InvalidOperationException("NVAPI kód " + rc);
                    done++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Log.Write("Limit FPS pro " + exe + " selhal: " + ex.Message);
                }
            }

        if (done == 0) throw new InvalidOperationException("Ovladač NVIDIA nepřijal žádný limit FPS. Zkus aktualizovat ovladač.");

        SaveLimitBackup(backup);  // dřív než uložení ovladače, ať jde vždy vrátit
        drs.Save();
        return failed > 0 ? "Limit nastaven u " + done + " programů, u " + failed + " ho ovladač nepřijal." : "";
    }

    private static string RemoveLimits()
    {
        using var drs = new Drs();
        foreach (var (exe, saved) in LoadLimitBackup())
        {
            try
            {
                if (saved.Created)
                    drs.DeleteProfile(OwnPrefix + exe);
                else if (drs.FindApplication(exe) is { } profile)
                {
                    if (saved.Original is long old) drs.Set(profile, FrameLimit, unchecked((uint)old));
                    else drs.Delete(profile, FrameLimit);
                }
            }
            catch (Exception ex) { Log.Write("Limit FPS pro " + exe + " se nevrátil: " + ex.Message); }
        }
        drs.Save();
        SaveLimitBackup(new Dictionary<string, LimitBackup>());
        return "";
    }

    // --- profily jednotlivých programů (NVAPI DRS) -----------------------------------------------

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FindAppD(IntPtr session, IntPtr appName, out IntPtr profile, IntPtr application);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int CreateProfileD(IntPtr session, IntPtr info, out IntPtr profile);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int CreateAppD(IntPtr session, IntPtr profile, IntPtr application);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DeleteProfileD(IntPtr session, IntPtr profile);

    private sealed partial class Drs
    {
        // Rozměry struktur z nvapi.h: řetězec 2048 znaků UTF-16, NVDRS_APPLICATION V1 a V4, NVDRS_PROFILE V1.
        private const int TextBytes = NameChars * 2;
        private const int AppV1Size = 8 + 3 * TextBytes, AppV4Size = 8 + 4 * TextBytes + 4 + TextBytes;
        private const int ProfileSize = 4 + TextBytes + 16;

        private static IntPtr Zeroed(int size)
        {
            var buffer = Marshal.AllocHGlobal(size);
            for (var i = 0; i < size; i += 4) Marshal.WriteInt32(buffer, i, 0);
            return buffer;
        }

        private static void WriteText(IntPtr buffer, int offset, string text)
        {
            for (var i = 0; i < Math.Min(text.Length, NameChars - 1); i++) Marshal.WriteInt16(buffer, offset + i * 2, text[i]);
        }

        /// <summary>Profil, do kterého ovladač program řadí, nebo null.</summary>
        public IntPtr? FindApplication(string exe)
        {
            var name = Zeroed(TextBytes);
            var app = Zeroed(AppV4Size);
            try
            {
                WriteText(name, 0, exe);
                Marshal.WriteInt32(app, 0, AppV4Size | (4 << 16));
                return Fn<FindAppD>(0xEEE566B2)(_session, name, out var profile, app) == 0 ? profile : null;
            }
            finally
            {
                Marshal.FreeHGlobal(name);
                Marshal.FreeHGlobal(app);
            }
        }

        public IntPtr CreateApplication(string profileName, string exe, out bool created)
        {
            created = false;
            var info = Zeroed(ProfileSize);
            var app = Zeroed(AppV1Size);
            var nameBuffer = Zeroed(TextBytes);
            try
            {
                WriteText(nameBuffer, 0, profileName);
                if (_find(_session, nameBuffer, out var profile) != 0)
                {
                    Marshal.WriteInt32(info, 0, ProfileSize | (1 << 16));
                    WriteText(info, 4, profileName);
                    Marshal.WriteInt32(info, 4 + TextBytes, 1);  // podporované karty: GeForce
                    Check(Fn<CreateProfileD>(0xCC176068)(_session, info, out profile), "Vytvoření profilu");
                }

                Marshal.WriteInt32(app, 0, AppV1Size | (1 << 16));
                WriteText(app, 8, exe);
                WriteText(app, 8 + TextBytes, exe);
                Check(Fn<CreateAppD>(0x4347A9DE)(_session, profile, app), "Přidání programu do profilu");
                created = true;
                return profile;
            }
            finally
            {
                Marshal.FreeHGlobal(info);
                Marshal.FreeHGlobal(app);
                Marshal.FreeHGlobal(nameBuffer);
            }
        }

        public void DeleteProfile(string name)
        {
            var buffer = Zeroed(TextBytes);
            try
            {
                WriteText(buffer, 0, name);
                if (_find(_session, buffer, out var profile) == 0) Fn<DeleteProfileD>(0x17093206)(_session, profile);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }
}
