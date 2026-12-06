using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiPreferencesService : IPreferencesService
{
    public string? GetString(string key, string? defaultValue = null) =>
        Preferences.Default.Get<string?>(key, defaultValue);

    public void SetString(string key, string value) => Preferences.Default.Set(key, value);

    public bool GetBool(string key, bool defaultValue = false) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetBool(string key, bool value) => Preferences.Default.Set(key, value);

    public int GetInt(string key, int defaultValue = 0) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetInt(string key, int value) => Preferences.Default.Set(key, value);

    public long GetLong(string key, long defaultValue = 0) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetLong(string key, long value) => Preferences.Default.Set(key, value);

    public void Remove(string key) => Preferences.Default.Remove(key);
}
