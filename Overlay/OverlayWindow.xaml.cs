using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using VolumeClick.Native;

namespace VolumeClick.Overlay;

public enum OverlayPosition
{
    BottomCenter, TopCenter, Center,
    BottomLeft, BottomRight, TopLeft, TopRight
}

/// <summary>
/// Janelinha que mostra o volume. Não rouba foco e não recebe cliques.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double MarginDip = 24;  // distância da borda/barra de tarefas
    private const int FadeMs = 300;

    private readonly DispatcherTimer _hideTimer = new();
    private IntPtr _hwnd;
    private int _fadeToken;

    /// <summary>Quanto tempo fica visível antes do fade-out.</summary>
    public int DisplayMs { get; set; } = 2000;
    public OverlayPosition Position { get; set; } = OverlayPosition.BottomCenter;

    public OverlayWindow()
    {
        InitializeComponent();

        // Cria o handle (HWND) agora, sem mostrar a janela, para aplicar os estilos antes do 1º uso.
        _hwnd = new WindowInteropHelper(this).EnsureHandle();

        // A MÁGICA que impede de roubar foco e de ser clicável:
        //  NOACTIVATE  -> clicar/exibir nunca ativa a janela (o app em foco continua em foco)
        //  TOOLWINDOW  -> não aparece no Alt+Tab nem na barra de tarefas
        //  TRANSPARENT -> o mouse "atravessa": cliques vão para o que está atrás
        // (ShowActivated=False e Topmost=True já estão no XAML.)
        WindowNative.SetExStyle(_hwnd, WindowNative.GetExStyle(_hwnd)
            | WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW | WindowNative.WS_EX_TRANSPARENT);

        _hideTimer.Tick += (_, _) => { _hideTimer.Stop(); FadeOut(); };
    }

    /// <summary>Mostra (ou reanima) o overlay com o volume 0–100. Chamar na thread da UI.</summary>
    public void ShowVolume(int volume)
    {
        volume = Math.Clamp(volume, 0, 100);

        ValueText.Text = volume.ToString();
        IconText.Text = volume == 0 ? ""      // mudo
                      : volume < 34 ? ""
                      : volume < 67 ? ""
                      : "";
        Fill.Background = new SolidColorBrush(GetAccentColor());
        // O trilho tem largura definida pelo layout; usa a largura atual (ou estima antes do 1º layout).
        double trackWidth = Track.ActualWidth > 0 ? Track.ActualWidth : 124;
        Fill.Width = trackWidth * volume / 100.0;

        // Cancela qualquer fade em andamento e volta a opacidade total.
        _fadeToken++;
        BeginAnimation(OpacityProperty, null);
        Opacity = 1;

        PositionOnCursorMonitor();
        if (!IsVisible) Show();

        // Reinicia a contagem: mexer de novo antes de sumir "renova" o tempo.
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(200, DisplayMs));
        _hideTimer.Start();
    }

    private void FadeOut()
    {
        int token = ++_fadeToken;
        var anim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(FadeMs));
        anim.Completed += (_, _) =>
        {
            if (token != _fadeToken) return; // outro ShowVolume aconteceu durante o fade
            BeginAnimation(OpacityProperty, null);
            Opacity = 0;
            Hide();
        };
        BeginAnimation(OpacityProperty, anim);
    }

    /// <summary>Posiciona no monitor onde o cursor está, na posição configurada, sem ativar a janela.</summary>
    private void PositionOnCursorMonitor()
    {
        var (work, dpi) = WindowNative.GetCursorMonitor();
        double scale = dpi / 96.0;
        int w = (int)Math.Round(Width * scale);
        int h = (int)Math.Round(Height * scale);
        int margin = (int)Math.Round(MarginDip * scale);

        int left = work.Left + margin;
        int right = work.Right - margin - w;
        int centerX = work.Left + (work.Right - work.Left - w) / 2;
        int top = work.Top + margin;
        int bottom = work.Bottom - margin - h; // work.Bottom já está ACIMA da barra de tarefas
        int centerY = work.Top + (work.Bottom - work.Top - h) / 2;

        (int x, int y) = Position switch
        {
            OverlayPosition.TopCenter => (centerX, top),
            OverlayPosition.Center => (centerX, centerY),
            OverlayPosition.BottomLeft => (left, bottom),
            OverlayPosition.BottomRight => (right, bottom),
            OverlayPosition.TopLeft => (left, top),
            OverlayPosition.TopRight => (right, top),
            _ => (centerX, bottom),
        };

        // SetWindowPos em pixels reais; SWP_NOACTIVATE garante que o foco não muda.
        WindowNative.SetWindowPos(_hwnd, WindowNative.HWND_TOPMOST, x, y, w, h, WindowNative.SWP_NOACTIVATE);
    }

    /// <summary>Cor de destaque (accent) escolhida pelo usuário no Windows.</summary>
    private static Color GetAccentColor()
    {
        try
        {
            // Valor ABGR em HKCU\Software\Microsoft\Windows\DWM\AccentColor
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr)
            {
                return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            }
        }
        catch { }
        return SystemParameters.WindowGlassColor;
    }
}
