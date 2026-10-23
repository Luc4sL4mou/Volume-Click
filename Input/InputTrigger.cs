using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace VolumeClick.Input;

public enum TriggerKind { Mouse, Wheel, Key }

[Flags]
public enum KeyModifiers { None = 0, Ctrl = 1, Alt = 2, Shift = 4 }

public enum VolumeAction { Up, Down }

/// <summary>Um atalho ligado a uma ação (ex.: "Ctrl + +" -> aumentar).</summary>
public readonly record struct Binding(InputTrigger Trigger, VolumeAction Action);

/// <summary>
/// "O que o usuário aperta" para disparar uma ação: um botão do mouse, a roda (com modificador)
/// ou uma tecla (com ou sem modificadores). Salvo no JSON como texto, ex.: "XButton2", "Ctrl+OemPlus".
/// </summary>
[JsonConverter(typeof(InputTriggerJsonConverter))]
public sealed record InputTrigger(TriggerKind Kind, int Code, KeyModifiers Modifiers = KeyModifiers.None)
{
    // Códigos dos botões do mouse (Kind = Mouse)
    public const int XButton1 = 1, XButton2 = 2, MiddleButton = 3;

    // Nossa referência/padrão: botão "Avançar" aumenta, botão "Voltar" diminui.
    public static readonly InputTrigger DefaultUp = new(TriggerKind.Mouse, XButton2);
    public static readonly InputTrigger DefaultDown = new(TriggerKind.Mouse, XButton1);

    // Padrão do teclado: Ctrl e "+" aumenta, Ctrl e "-" diminui.
    public static readonly InputTrigger DefaultKeyUp = new(TriggerKind.Key, VK_OEM_PLUS, KeyModifiers.Ctrl);
    public static readonly InputTrigger DefaultKeyDown = new(TriggerKind.Key, VK_OEM_MINUS, KeyModifiers.Ctrl);

    private const int VK_OEM_PLUS = 0xBB, VK_OEM_MINUS = 0xBD, VK_ADD = 0x6B, VK_SUBTRACT = 0x6D;

    /// <summary>Para o teclado, "+" do teclado numérico e "=/+" da fileira de cima contam como a mesma tecla (idem "-").</summary>
    public static int NormalizeKeyCode(int vk) => vk switch { VK_ADD => VK_OEM_PLUS, VK_SUBTRACT => VK_OEM_MINUS, _ => vk };

    /// <summary>Código usado para comparar entradas com o atalho.</summary>
    public int MatchCode => Kind == TriggerKind.Key ? NormalizeKeyCode(Code) : Code;

    /// <summary>Verdadeiro se os dois disparariam com a mesma entrada (usado para impedir atalhos repetidos).</summary>
    public bool Conflicts(InputTrigger other) =>
        Kind == other.Kind && MatchCode == other.MatchCode && Modifiers == other.Modifiers;

    private const int VK_ESCAPE = 0x1B, VK_LWIN = 0x5B, VK_RWIN = 0x5C;

    public static bool IsModifierKey(int vk) => vk is >= 0x10 and <= 0x12 or >= 0xA0 and <= 0xA5;

    // Teclas que podem ser usadas sozinhas sem atrapalhar a digitação: F1–F24, Pause, Scroll Lock.
    private static bool IsStandalone(int vk) => vk is >= 0x70 and <= 0x87 or 0x13 or 0x91;

    public bool IsValid(out string reason)
    {
        reason = "";
        switch (Kind)
        {
            case TriggerKind.Mouse:
                if (Code is XButton1 or XButton2 or MiddleButton) return true;
                reason = "Botão do mouse não suportado.";
                return false;

            case TriggerKind.Wheel:
                if (Code is not (1 or -1)) { reason = "Direção da roda inválida."; return false; }
                if (Modifiers == KeyModifiers.None)
                {
                    reason = "A roda do mouse precisa de Ctrl, Alt ou Shift junto (senão bloquearia a rolagem normal).";
                    return false;
                }
                return true;

            default: // Key
                if (KeyInterop.KeyFromVirtualKey(Code) == Key.None) { reason = "Tecla desconhecida."; return false; }
                if (IsModifierKey(Code)) { reason = "Escolha também uma tecla; Ctrl/Alt/Shift sozinhos não servem."; return false; }
                if (Code is VK_ESCAPE or VK_LWIN or VK_RWIN) { reason = "Essa tecla é reservada pelo sistema."; return false; }
                if (Modifiers == KeyModifiers.None && !IsStandalone(Code))
                {
                    reason = "Essa tecla precisa de Ctrl, Alt ou Shift junto, para não atrapalhar a digitação. " +
                             "Teclas F1–F24 podem ser usadas sozinhas.";
                    return false;
                }
                return true;
        }
    }

    // ---------- texto salvo no JSON ----------

    public string Serialize()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(KeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(Kind switch
        {
            TriggerKind.Mouse => Code switch { XButton1 => "XButton1", XButton2 => "XButton2", _ => "MiddleButton" },
            TriggerKind.Wheel => Code > 0 ? "WheelUp" : "WheelDown",
            _ => KeyInterop.KeyFromVirtualKey(Code).ToString(),
        });
        return string.Join("+", parts);
    }

    public static InputTrigger? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;

        var mods = KeyModifiers.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl" or "control": mods |= KeyModifiers.Ctrl; break;
                case "alt": mods |= KeyModifiers.Alt; break;
                case "shift": mods |= KeyModifiers.Shift; break;
                default: return null;
            }
        }

        string name = parts[^1];
        InputTrigger? t = name.ToLowerInvariant() switch
        {
            "xbutton1" => new(TriggerKind.Mouse, XButton1, mods),
            "xbutton2" => new(TriggerKind.Mouse, XButton2, mods),
            "middlebutton" or "middle" => new(TriggerKind.Mouse, MiddleButton, mods),
            "wheelup" => new(TriggerKind.Wheel, 1, mods),
            "wheeldown" => new(TriggerKind.Wheel, -1, mods),
            _ => null,
        };
        if (t == null)
        {
            if (!Enum.TryParse<Key>(name, true, out var key) || !Enum.IsDefined(key) || key == Key.None) return null;
            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk == 0) return null;
            t = new InputTrigger(TriggerKind.Key, vk, mods);
        }
        return t.IsValid(out _) ? t : null;
    }

    // ---------- texto amigável mostrado na tela ----------

    public string Describe()
    {
        string mods = "";
        if (Modifiers.HasFlag(KeyModifiers.Ctrl)) mods += "Ctrl + ";
        if (Modifiers.HasFlag(KeyModifiers.Alt)) mods += "Alt + ";
        if (Modifiers.HasFlag(KeyModifiers.Shift)) mods += "Shift + ";

        string main = Kind switch
        {
            TriggerKind.Mouse => Code switch
            {
                XButton1 => "Botão lateral 1 (Voltar)",
                XButton2 => "Botão lateral 2 (Avançar)",
                _ => "Botão do meio (roda)",
            },
            TriggerKind.Wheel => Code > 0 ? "Roda para cima" : "Roda para baixo",
            _ => KeyName(Code),
        };
        return mods + main;
    }

    private static string KeyName(int vk)
    {
        var key = KeyInterop.KeyFromVirtualKey(vk);
        switch (key)
        {
            case Key.Return: return "Enter";
            case Key.Back: return "Backspace";
            case Key.Prior: return "Page Up";
            case Key.Next: return "Page Down";
            case Key.Capital: return "Caps Lock";
            case Key.Scroll: return "Scroll Lock";
            case Key.OemPlus: return "+";
            case Key.OemMinus: return "-";
            case Key.Add: return "Num +";
            case Key.Subtract: return "Num -";
            case Key.Multiply: return "Num *";
            case Key.Divide: return "Num /";
            case Key.Decimal: return "Num .";
            case Key.Left: return "←";
            case Key.Right: return "→";
            case Key.Up: return "↑";
            case Key.Down: return "↓";
        }
        if (key is >= Key.NumPad0 and <= Key.NumPad9) return "Num " + (key - Key.NumPad0);

        // Teclas de pontuação (=, -, ,, ., ;...): mostra o caractere do layout atual do teclado.
        if (vk is >= 0xBA and <= 0xE2)
        {
            uint c = MapVirtualKey((uint)vk, 2 /* MAPVK_VK_TO_CHAR */) & 0x7FFF;
            if (c > 32) return ((char)c).ToString();
        }
        return key.ToString();
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
}

public sealed class InputTriggerJsonConverter : JsonConverter<InputTrigger>
{
    public override InputTrigger? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return InputTrigger.Parse(reader.GetString());
        reader.Skip();
        return null;
    }

    public override void Write(Utf8JsonWriter writer, InputTrigger value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Serialize());
}
