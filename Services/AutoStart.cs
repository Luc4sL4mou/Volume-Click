using Microsoft.Win32;

namespace VolumeClick.Services;

/// <summary>"Iniciar com o Windows": uma entrada em HKCU\...\Run (não precisa de administrador).</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "VolumeClick";

    // Ao iniciar com o Windows o app abre escondido na bandeja (sem a janela de configurações).
    private static string ExeQuoted => $"\"{Environment.ProcessPath}\"";
    private static string Command => $"{ExeQuoted} --background";

    private static string? CurrentValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) as string;
    }

    // Só conta como ligado se apontar para ESTE .exe (se você mover o arquivo, desmarca).
    public static bool IsEnabled() => CurrentValue() is { } v && v.StartsWith(ExeQuoted, StringComparison.OrdinalIgnoreCase);

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>Atualiza uma entrada criada por versões antigas (sem --background).</summary>
    public static void UpgradeIfNeeded()
    {
        if (IsEnabled() && CurrentValue() != Command) Set(true);
    }
}
