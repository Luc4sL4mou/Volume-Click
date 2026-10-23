using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using VolumeClick.Input;
using VolumeClick.Native;
using VolumeClick.Overlay;
using VolumeClick.Services;
using VolumeClick.Settings;
using VolumeClick.Tray;

namespace VolumeClick;

public partial class App : Application
{
    private const string MutexName = "VolumeClick.SingleInstance";
    private const string ShowEventName = "VolumeClick.ShowSettings";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showEvent;
    private InputHook? _hook;
    private VolumeController? _volume;
    private ButtonRepeater? _repeater;
    private OverlayWindow? _overlay;
    private TrayIcon? _tray;
    private SettingsWindow? _settingsWindow;

    // Trocada por inteiro ao salvar; o hook só lê a referência (seguro entre threads).
    private volatile AppSettings _settings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool background = HasArg(e, "background"); // usado pelo "Iniciar com o Windows": abre só na bandeja

        // Instância única: o 1º processo cria o mutex; os seguintes encontram-no pronto.
        bool isFirst;
        try
        {
            _singleInstance = new Mutex(true, MutexName, out isFirst);
        }
        catch (UnauthorizedAccessException)
        {
            // O mutex existe mas pertence a uma instância ELEVADA (administrador): já há outra rodando.
            _singleInstance = null;
            isFirst = false;
        }
        if (!isFirst)
        {
            _singleInstance?.Dispose();
            _singleInstance = null;
            if (!background) SignalRunningInstance(); // clicou no .exe de novo: pede à instância da bandeja para abrir a janela
            Shutdown();
            return;
        }
        StartShowListener();

        // Diagnóstico: "VolumeClick.exe console" abre um console mostrando a entrada detectada.
        if (HasArg(e, "console"))
        {
            AllocConsole();
            Console.CancelKeyPress += (_, a) => { a.Cancel = true; Dispatcher.Invoke(Shutdown); };
        }

        try { AutoStart.UpgradeIfNeeded(); } catch { /* sem permissão no registro: ignora */ }

        _settings = SettingsStore.Load();

        _volume = new VolumeController();
        _overlay = new OverlayWindow();
        _repeater = new ButtonRepeater(dir => _volume.Change(dir * _settings.StepPercent));

        // VolumeChanged chega numa thread do pool; a janela só pode ser tocada na thread da UI.
        _volume.VolumeChanged += v =>
        {
            Console.WriteLine($"[volume] {v}%{(v == 0 ? "  (mudo)" : "")}");
            Dispatcher.BeginInvoke(() => _overlay.ShowVolume(v));
        };

        _hook = new InputHook();
        _hook.Pressed += b =>
        {
            Console.WriteLine($"[input] {b.Trigger.Describe()} -> {(b.Action == VolumeAction.Up ? "aumentar" : "diminuir")}");
            _repeater!.Press(Direction(b.Action));
        };
        _hook.Released += _ => _repeater!.Release();
        // Roda do mouse: um passo por "clique" da roda, sem repetir.
        _hook.Pulse += action => ThreadPool.QueueUserWorkItem(_ => _volume!.Change(Direction(action) * _settings.StepPercent));
        ApplySettings(_settings);
        _hook.Start();

        _tray = new TrayIcon(
            enabled: true,
            onToggle: SetEnabled,
            onSettings: OpenSettings,
            onExit: Shutdown);

        Console.WriteLine($"Volume Click rodando. Volume atual: {_volume.GetVolume()}%");

        // Abriu o programa "de propósito" (atalho/.exe): mostra a janela. Iniciando com o Windows: fica só na bandeja.
        if (!background) OpenSettings();
    }

    private static bool HasArg(StartupEventArgs e, string name) =>
        e.Args.Any(a => a.TrimStart('-').Equals(name, StringComparison.OrdinalIgnoreCase));

    private static int Direction(VolumeAction a) => a == VolumeAction.Up ? +1 : -1;

    // ---- "Clicar no .exe de novo abre a janela da instância que já está na bandeja" ----

    // Instância principal: fica esperando um sinal (evento nomeado) das próximas execuções.
    private void StartShowListener()
    {
        try
        {
            // Libera o evento para qualquer usuário logado: assim uma cópia comum consegue
            // acordar uma instância rodando como administrador.
            var security = new EventWaitHandleSecurity();
            security.AddAccessRule(new EventWaitHandleAccessRule(
                new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify,
                AccessControlType.Allow));
            _showEvent = EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, ShowEventName, out _, security);

            var evt = _showEvent;
            new Thread(() =>
            {
                while (evt.WaitOne())
                    Dispatcher.BeginInvoke(OpenSettings);
            }) { IsBackground = true, Name = "ShowSettingsListener" }.Start();
        }
        catch (Exception ex) { Console.WriteLine($"[app] não consegui criar o evento de abrir janela: {ex.Message}"); }
    }

    // Segunda execução: avisa a primeira e sai.
    private static void SignalRunningInstance()
    {
        try
        {
            AllowSetForegroundWindow(-1); // ASFW_ANY: deixa a outra instância trazer a janela para frente
            using var evt = EventWaitHandleAcl.OpenExisting(ShowEventName, EventWaitHandleRights.Modify);
            evt.Set();
        }
        catch { /* a outra instância ainda está iniciando: sem problema */ }
    }

    // ---- demais ----

    private void SetEnabled(bool enabled)
    {
        _hook!.Enabled = enabled;   // pausado = o hook deixa tudo passar normalmente
        if (!enabled) _repeater!.Release();
        _tray!.SetEnabled(enabled);
    }

    private void OpenSettings()
    {
        if (_settingsWindow != null) { _settingsWindow.BringToFront(); return; } // já aberta

        _settingsWindow = new SettingsWindow(_settings, _hook!, newSettings =>
        {
            SettingsStore.Save(newSettings);
            ApplySettings(newSettings);
            _overlay!.ShowVolume(_volume!.GetVolume()); // mostra a janelinha já com as novas opções
        });
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.BringToFront();
    }

    private void ApplySettings(AppSettings s)
    {
        _settings = s;
        _repeater!.InitialDelayMs = s.RepeatDelayMs;
        _repeater.RepeatIntervalMs = s.RepeatIntervalMs;
        _overlay!.DisplayMs = s.OverlayDisplayMs;
        _overlay.Position = s.OverlayPosition;
        _hook?.SetBindings(s.ActiveBindings());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _repeater?.Dispose();
        _hook?.Dispose();   // desinstala os hooks globais
        _volume?.Dispose();
        _overlay?.Close();
        _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);
}
