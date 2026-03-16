using System;
using System.IO;
using Microsoft.Win32;

namespace Fastpad;

/// <summary>
/// Central theme authority. Owns the active <see cref="AppTheme"/> and
/// broadcasts <see cref="ThemeChanged"/> whenever it is replaced.
/// </summary>
public static class ThemeManager
{
    // ── Storage path ──────────────────────────────────────────────────────────
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     "Fastpad");
    private static readonly string ConfigFile =
        Path.Combine(ConfigDir, "theme.json");

    // ── Active theme ──────────────────────────────────────────────────────────
    private static AppTheme _current = AppTheme.Light;

    public static AppTheme Current => _current;

    /// <summary>Fired on the calling thread after <see cref="Apply"/> completes.</summary>
    public static event EventHandler? ThemeChanged;

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Set a new theme and fire <see cref="ThemeChanged"/>.
    /// Pass <paramref name="save"/>=true to persist to disk.
    /// </summary>
    public static void Apply(AppTheme theme, bool save = true)
    {
        _current = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
        if (save) Save(theme);
    }

    /// <summary>
    /// Load the saved theme from disk, or detect the Windows theme if no file
    /// exists. Does NOT fire ThemeChanged — call Apply() after loading to notify.
    /// </summary>
    public static AppTheme Load()
    {
        if (File.Exists(ConfigFile))
        {
            try
            {
                string json = File.ReadAllText(ConfigFile);
                return AppTheme.FromJson(json);
            }
            catch { /* fall through to Windows detection */ }
        }
        return DetectWindowsTheme();
    }

    /// <summary>
    /// Reads the Windows "AppsUseLightTheme" registry key to decide
    /// whether to start in light or dark mode.
    /// Returns Light if the key is absent (older Windows, default light).
    /// </summary>
    public static AppTheme DetectWindowsTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val && val == 0)
                return AppTheme.Dark;
        }
        catch { /* ignore — registry unavailable */ }
        return AppTheme.Light;
    }

    // ── Persistence ───────────────────────────────────────────────────────────
    private static void Save(AppTheme theme)
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(ConfigFile, theme.ToJson());
        }
        catch { /* non-critical */ }
    }
}
