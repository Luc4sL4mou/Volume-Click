using System.Windows.Forms;
using VolumeClick.Services;

namespace VolumeClick.Tray;

/// <summary>Ícone da bandeja do sistema com o menu de contexto.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _toggle;
    private readonly ToolStripMenuItem _autoStart;

    public TrayIcon(bool enabled, Action<bool> onToggle, Action onMixer, Action onSettings, Action onExit)
    {
        _toggle = new ToolStripMenuItem();
        _toggle.Click += (_, _) => onToggle(!_toggle.Checked);

        var mixer = new ToolStripMenuItem("Mixer de volume");
        mixer.Click += (_, _) => onMixer();

        var settings = new ToolStripMenuItem("Configurações");
        settings.Click += (_, _) => onSettings();

        _autoStart = new ToolStripMenuItem("Iniciar com o Windows") { Checked = AutoStart.IsEnabled() };
        _autoStart.Click += (_, _) =>
        {
            try { AutoStart.Set(!_autoStart.Checked); }
            catch (Exception ex) { Log.Write($"[autostart] {ex.Message}"); }
            _autoStart.Checked = AutoStart.IsEnabled();
        };

        var exit = new ToolStripMenuItem("Sair");
        exit.Click += (_, _) => onExit();

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { _toggle, mixer, settings, _autoStart, new ToolStripSeparator(), exit });
        // Relê o registro ao abrir o menu, caso tenha mudado por fora.
        menu.Opening += (_, _) => _autoStart.Checked = AutoStart.IsEnabled();

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) onMixer(); };

        SetEnabled(enabled);
    }

    /// <summary>
    /// Carrega o ícone embutido no tamanho que a bandeja pede (16 px em 100%, 24 em 150%, 32 em 200%...),
    /// em vez de esticar um tamanho fixo.
    /// </summary>
    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/VolumeClick.ico"));
            using var stream = res.Stream;
            return new System.Drawing.Icon(stream, SystemInformation.SmallIconSize);
        }
        catch
        {
            return System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!; // plano B: ícone do .exe
        }
    }

    public void SetEnabled(bool enabled)
    {
        _toggle.Checked = enabled;
        _toggle.Text = enabled ? "Ativado" : "Pausado";
        _icon.Text = enabled ? "Volume Click — ativado" : "Volume Click — pausado";
    }

    public void Dispose()
    {
        _icon.Visible = false; // sem isso o ícone "fantasma" fica na bandeja até passar o mouse
        _icon.Dispose();
    }
}
