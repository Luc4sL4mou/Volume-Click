using System.IO;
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

    /// <summary>
    /// O AudioRouter foi incorporado: herda o "Iniciar com o Windows" dele e remove a entrada antiga.
    /// </summary>
    public static void AdoptAudioRouter()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue("AudioRouter") is null) return;
        if (CurrentValue() is null) Set(true);
        key.DeleteValue("AudioRouter", throwOnMissingValue: false);
    }

    /// <summary>
    /// Atualiza uma entrada criada por versões antigas (sem --background) e repara a que aponta para
    /// um .exe que não existe mais (programa movido de pasta): passa a apontar para este.
    /// </summary>
    public static void UpgradeIfNeeded()
    {
        if (CurrentValue() is not { } v) return;
        if (IsEnabled()) { if (v != Command) Set(true); return; }
        if (!File.Exists(ExePathOf(v))) Set(true);
    }

    // "C:\pasta\VolumeClick.exe" --background  ->  C:\pasta\VolumeClick.exe
    private static string ExePathOf(string command)
    {
        command = command.Trim();
        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            return end > 0 ? command[1..end] : command.Trim('"');
        }
        int space = command.IndexOf(' ');
        return space > 0 ? command[..space] : command;
    }
}
