using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace VolumeClick.Settings;

/// <summary>
/// Tema claro/escuro da janela de configurações: troca as cores (pincéis usados via DynamicResource
/// no XAML) e a cor da barra de título do Windows.
/// </summary>
public static class Theme
{
    private static readonly Dictionary<string, Color> Dark = new()
    {
        ["BgBrush"] = C(0x202020),
        ["SurfaceBrush"] = C(0x2B2B2B),            // caixas dos atalhos, lista da caixa de seleção
        ["ControlBrush"] = C(0x2D2D2D),            // botões, caixa de seleção
        ["ControlHoverBrush"] = C(0x383838),
        ["ControlBorderBrush"] = C(0x454545),
        ["TrackBrush"] = C(0x6A6A6A),
        ["TextBrush"] = C(0xFFFFFF),
        ["SubtleTextBrush"] = C(0xA8A8A8),
        ["AccentBrush"] = C(0x4CC2FF),
        ["AccentTextBrush"] = C(0x000000),
        ["SelectedBrush"] = C(0x1F3A4D),
        ["ErrorBrush"] = C(0xFF7B72),
    };

    private static readonly Dictionary<string, Color> Light = new()
    {
        ["BgBrush"] = C(0xF3F3F3),
        ["SurfaceBrush"] = C(0xFFFFFF),
        ["ControlBrush"] = C(0xFBFBFB),
        ["ControlHoverBrush"] = C(0xEDEDED),
        ["ControlBorderBrush"] = C(0xCCCCCC),
        ["TrackBrush"] = C(0xB0B0B0),
        ["TextBrush"] = C(0x1A1A1A),
        ["SubtleTextBrush"] = C(0x666666),
        ["AccentBrush"] = C(0x005FB8),
        ["AccentTextBrush"] = C(0xFFFFFF),
        ["SelectedBrush"] = C(0xDCEBF7),
        ["ErrorBrush"] = C(0xB22222),
    };

    public static void Apply(Window window, bool dark)
    {
        foreach (var (key, color) in dark ? Dark : Light)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            window.Resources[key] = brush;
        }
        SetDarkTitleBar(window, dark);
    }

    // Barra de título escura (Windows 10 20H1+ / 11). Em versões sem suporte a chamada só não faz nada.
    private static void SetDarkTitleBar(Window window, bool dark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            int value = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
        }
        catch { /* dwmapi indisponível: fica a barra padrão */ }
    }

    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
