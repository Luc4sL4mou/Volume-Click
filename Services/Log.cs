using System.IO;

namespace VolumeClick.Services;

/// <summary>
/// Log simples em %AppData%\VolumeClick\volumeclick.log para diagnosticar falhas.
/// Registra só o ciclo de vida do app e erros, NUNCA as teclas digitadas.
/// </summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024; // passou disso, o atual vira .old e começa outro
    private static readonly object Gate = new();

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VolumeClick", "volumeclick.log");

    public static void Write(string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [PID {Environment.ProcessId}] {message}";
        Console.WriteLine(line);
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > MaxBytes) File.Move(FilePath, FilePath + ".old", overwrite: true);
                File.AppendAllText(FilePath, line + Environment.NewLine);
            }
        }
        catch { /* o log nunca pode derrubar o app */ }
    }
}
