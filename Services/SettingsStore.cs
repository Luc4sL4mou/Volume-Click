using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using VolumeClick.Input;
using VolumeClick.Overlay;

namespace VolumeClick.Services;

public sealed class AppSettings
{
    /// <summary>Quanto cada clique muda o volume (em %).</summary>
    public int StepPercent { get; set; } = 2;

    // ----- Atalhos do mouse (padrão: botões laterais) -----
    public bool MouseEnabled { get; set; } = true;
    public InputTrigger MouseUp { get; set; } = InputTrigger.DefaultUp;
    public InputTrigger MouseDown { get; set; } = InputTrigger.DefaultDown;

    // ----- Atalhos do teclado (padrão: Ctrl + e Ctrl -) -----
    public bool KeyboardEnabled { get; set; } = true;
    public InputTrigger KeyboardUp { get; set; } = InputTrigger.DefaultKeyUp;
    public InputTrigger KeyboardDown { get; set; } = InputTrigger.DefaultKeyDown;

    // Campos de versões antigas do arquivo; só são lidos para migrar e nunca mais gravados.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? SwapButtons { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public InputTrigger? VolumeUp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public InputTrigger? VolumeDown { get; set; }

    public int OverlayDisplayMs { get; set; } = 2000;
    public OverlayPosition OverlayPosition { get; set; } = OverlayPosition.BottomCenter;

    /// <summary>Tema da janela de configurações (padrão: escuro).</summary>
    public bool DarkMode { get; set; } = true;

    /// <summary>Segurando o botão: espera isto antes de começar a repetir...</summary>
    public int RepeatDelayMs { get; set; } = 400;
    /// <summary>...e depois repete a cada tanto.</summary>
    public int RepeatIntervalMs { get; set; } = 80;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    /// <summary>Os atalhos que estão valendo agora (só dos grupos marcados como ativados).</summary>
    public Binding[] ActiveBindings()
    {
        var list = new List<Binding>(4);
        if (MouseEnabled)
        {
            list.Add(new Binding(MouseUp, VolumeAction.Up));
            list.Add(new Binding(MouseDown, VolumeAction.Down));
        }
        if (KeyboardEnabled)
        {
            list.Add(new Binding(KeyboardUp, VolumeAction.Up));
            list.Add(new Binding(KeyboardDown, VolumeAction.Down));
        }
        return list.ToArray();
    }

    /// <summary>Corrige valores absurdos (ex.: arquivo editado à mão) e migra formatos antigos.</summary>
    public AppSettings Normalize()
    {
        StepPercent = Math.Clamp(StepPercent, 1, 20);
        OverlayDisplayMs = Math.Clamp(OverlayDisplayMs, 500, 10000);
        RepeatDelayMs = Math.Clamp(RepeatDelayMs, 100, 2000);
        RepeatIntervalMs = Math.Clamp(RepeatIntervalMs, 20, 500);
        if (!Enum.IsDefined(OverlayPosition)) OverlayPosition = OverlayPosition.BottomCenter;

        // Migração: VolumeUp/VolumeDown (versão anterior) viraram os atalhos do mouse.
        if (VolumeUp != null && VolumeUp.IsValid(out _)) MouseUp = VolumeUp;
        if (VolumeDown != null && VolumeDown.IsValid(out _)) MouseDown = VolumeDown;
        // Migração: "SwapButtons": true (versão mais antiga) = botões padrão invertidos.
        if (SwapButtons == true && VolumeUp == null && VolumeDown == null)
            (MouseUp, MouseDown) = (InputTrigger.DefaultDown, InputTrigger.DefaultUp);
        VolumeUp = VolumeDown = null;
        SwapButtons = null;

        // Atalho ausente/ilegível no arquivo volta ao padrão.
        if (MouseUp is null || !MouseUp.IsValid(out _)) MouseUp = InputTrigger.DefaultUp;
        if (MouseDown is null || !MouseDown.IsValid(out _)) MouseDown = InputTrigger.DefaultDown;
        if (KeyboardUp is null || !KeyboardUp.IsValid(out _)) KeyboardUp = InputTrigger.DefaultKeyUp;
        if (KeyboardDown is null || !KeyboardDown.IsValid(out _)) KeyboardDown = InputTrigger.DefaultKeyDown;

        // Dois atalhos não podem disparar com a mesma entrada: se houver, volta tudo ao padrão.
        var all = new[] { MouseUp, MouseDown, KeyboardUp, KeyboardDown };
        bool duplicated = all.Where((a, i) => all.Where((b, j) => j > i && a.Conflicts(b)).Any()).Any();
        if (duplicated)
        {
            MouseUp = InputTrigger.DefaultUp;
            MouseDown = InputTrigger.DefaultDown;
            KeyboardUp = InputTrigger.DefaultKeyUp;
            KeyboardDown = InputTrigger.DefaultKeyDown;
        }
        return this;
    }
}

/// <summary>Lê/grava %AppData%\VolumeClick\settings.json.</summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "Ctrl+OemPlus", não "Ctrl+OemPlus"
        Converters = { new JsonStringEnumConverter() },
    };

    private static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VolumeClick");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options);
                if (s != null)
                {
                    bool oldFormat = s.SwapButtons != null || s.VolumeUp != null || s.VolumeDown != null;
                    s.Normalize();
                    if (oldFormat) Save(s); // regrava já no formato novo
                    return s;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write($"[config] não consegui ler o arquivo ({ex.Message}); usando padrões.");
        }

        var defaults = new AppSettings();
        Save(defaults); // cria o arquivo na primeira execução
        return defaults;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            // Grava num arquivo temporário e troca: nunca deixa o JSON pela metade se o app fechar no meio.
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Options));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Write($"[config] erro ao salvar: {ex.Message}");
        }
    }
}
