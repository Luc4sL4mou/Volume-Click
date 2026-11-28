using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using VolumeClick.Audio;
using VolumeClick.Input;
using VolumeClick.Mixer;
using VolumeClick.Native;
using VolumeClick.Overlay;
using VolumeClick.Services;
using VolumeClick.Settings;
using VolumeClick.Tray;

namespace VolumeClick;

public partial class App : Application
{
    private const string MutexName = "VolumeClick.SingleInstance";
    // "Abra a janela" e "abri" entre execuções. Semáforos (e não eventos) para não perder pedidos
    // quando o programa é aberto várias vezes seguidas: cada pedido conta como um.
    private const string ShowRequestName = "VolumeClick.ShowRequest";
    private const string ShowAckName = "VolumeClick.ShowAck";

    private Mutex? _singleInstance;
    private Semaphore? _showRequest, _showAck;
    private InputHook? _hook;
    private VolumeController? _volume;
    private ButtonRepeater? _repeater;
    private OverlayWindow? _overlay;
    private TrayIcon? _tray;
    private SettingsWindow? _settingsWindow;
    private RouteStore? _routes;
    private RouteWatcher? _watcher;
    private FlyoutWindow? _flyout;
    private bool _keepFlyoutOpen;

    // Trocada por inteiro ao salvar; o hook só lê a referência (seguro entre threads).
    private volatile AppSettings _settings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool background = HasArg(e, "background"); // usado pelo "Iniciar com o Windows": abre só na bandeja

        if (HasArg(e, "selftest")) { Shutdown(SelfTest.Run()); return; }

        // Opções de teste do mixer: --show abre ao iniciar; --keep-open não fecha ao perder o foco;
        // --theme=light|dark ignora o tema do sistema.
        bool show = HasArg(e, "show");
        _keepFlyoutOpen = HasArg(e, "keep-open");
        if (HasArg(e, "theme=light")) SystemTheme.Override = true;
        if (HasArg(e, "theme=dark")) SystemTheme.Override = false;

        // Diagnóstico: "VolumeClick.exe console" abre um console mostrando a entrada detectada.
        if (HasArg(e, "console"))
        {
            AllocConsole();
            Console.CancelKeyPress += (_, a) => { a.Cancel = true; Dispatcher.Invoke(Shutdown); };
        }

        // Rede de proteção: um erro inesperado vai para o log em vez de derrubar o app em silêncio.
        DispatcherUnhandledException += (_, a) => { Log.Write($"[erro] {a.Exception}"); a.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log.Write($"[erro fatal] {a.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, a) => { Log.Write($"[erro] {a.Exception}"); a.SetObserved(); };

        if (!AcquireSingleInstance(background))
        {
            Shutdown();
            return;
        }
        Log.Write($"Volume Click iniciado{(background ? " (com o Windows, na bandeja)" : "")}.");
        StartShowListener();

        try { AutoStart.AdoptAudioRouter(); AutoStart.UpgradeIfNeeded(); } catch { /* sem permissão no registro: ignora */ }
        try
        {
            if (RouteStore.ImportLegacy(RouteStore.LegacyPath, RouteStore.DefaultPath))
                Log.Write("[mixer] saídas por aplicativo importadas do AudioRouter.");
        }
        catch (Exception ex) { Log.Write($"[mixer] não consegui importar as rotas do AudioRouter: {ex.Message}"); }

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
            // Só no console de diagnóstico (nunca no arquivo de log).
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
            onMixer: () => Flyout.Toggle(),
            onSettings: OpenSettings,
            onExit: Shutdown);

        Console.WriteLine($"Volume Click rodando. Volume atual: {_volume.GetVolume()}%");

        // Reaplica as saídas salvas ao iniciar e sempre que um dispositivo conectar/desconectar.
        _routes = new RouteStore();
        _watcher = new RouteWatcher(_routes);
        _watcher.Start();

        // Abriu o programa "de propósito" (atalho/.exe): mostra a janela. Iniciando com o Windows: fica só na bandeja.
        if (show) Flyout.ShowFlyout();
        else if (!background) OpenSettings();
    }

    private static bool HasArg(StartupEventArgs e, string name) =>
        e.Args.Any(a => a.TrimStart('-').Equals(name, StringComparison.OrdinalIgnoreCase));

    private static int Direction(VolumeAction a) => a == VolumeAction.Up ? +1 : -1;

    // ---------------- instância única ----------------

    /// <summary>
    /// true = esta execução é a instância principal. Se já houver outra, pede para ela abrir a janela;
    /// se ela NÃO responder (travada), encerra a travada e assume o lugar dela.
    /// </summary>
    private bool AcquireSingleInstance(bool background)
    {
        if (TryTakeMutex(0)) return true;

        if (background) return false;                 // iniciando com o Windows: não mexe na que já está aberta
        if (AskRunningInstanceToShow()) return false; // ela respondeu e abriu a janela: tudo certo

        Log.Write("[app] a instância aberta não respondeu em 4 s; encerrando-a para abrir uma nova.");
        if (!KillOtherInstances()) return false;
        return TryTakeMutex(3000);
    }

    private bool TryTakeMutex(int waitMs)
    {
        Mutex m;
        try { m = new Mutex(false, MutexName); }
        catch (UnauthorizedAccessException) { return false; } // pertence a uma instância elevada (administrador)

        bool owned;
        try { owned = m.WaitOne(waitMs); }
        catch (AbandonedMutexException) { owned = true; }   // o dono anterior morreu sem liberar: agora é nosso

        if (owned) { _singleInstance = m; return true; }
        m.Dispose();
        return false;
    }

    // Segunda execução: pede à principal para abrir a janela e espera ela confirmar.
    private static bool AskRunningInstanceToShow()
    {
        try
        {
            AllowSetForegroundWindow(-1); // ASFW_ANY: deixa a outra instância trazer a janela para frente
            using var request = SemaphoreAcl.OpenExisting(ShowRequestName, SemaphoreRights.Modify | SemaphoreRights.Synchronize);
            using var ack = SemaphoreAcl.OpenExisting(ShowAckName, SemaphoreRights.Modify | SemaphoreRights.Synchronize);
            request.Release();
            return ack.WaitOne(4000);
        }
        catch
        {
            // A outra ainda está iniciando (ou é uma versão antiga sem esses semáforos): não interfere.
            return true;
        }
    }

    private static bool KillOtherInstances()
    {
        bool ok = true;
        foreach (var p in Process.GetProcessesByName("VolumeClick"))
        {
            using (p)
            {
                if (p.Id == Environment.ProcessId) continue;
                try
                {
                    p.Kill();
                    p.WaitForExit(3000);
                    Log.Write($"[app] instância travada (PID {p.Id}) encerrada.");
                }
                catch (Exception ex)
                {
                    ok = false;
                    Log.Write($"[app] não consegui encerrar a instância PID {p.Id}: {ex.Message}");
                }
            }
        }
        if (!ok)
        {
            MessageBox.Show(
                "Há uma cópia do Volume Click rodando como administrador que não está respondendo.\n\n" +
                "Feche-a pelo Gerenciador de Tarefas e abra o programa de novo.",
                "Volume Click", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        return ok;
    }

    // Instância principal: atende cada pedido de "abrir a janela" e confirma (só depois que a interface respondeu).
    private void StartShowListener()
    {
        try
        {
            // Libera os semáforos para qualquer usuário logado: assim uma cópia comum consegue
            // falar com uma instância rodando como administrador.
            var security = new SemaphoreSecurity();
            security.AddAccessRule(new SemaphoreAccessRule(
                new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                SemaphoreRights.Synchronize | SemaphoreRights.Modify,
                AccessControlType.Allow));
            _showRequest = SemaphoreAcl.Create(0, int.MaxValue, ShowRequestName, out _, security);
            _showAck = SemaphoreAcl.Create(0, int.MaxValue, ShowAckName, out _, security);

            var request = _showRequest;
            var ack = _showAck;
            new Thread(() =>
            {
                while (request.WaitOne())
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        try { OpenSettings(); }
                        finally { ack.Release(); } // a interface está viva: confirma
                    });
                }
            }) { IsBackground = true, Name = "ShowSettingsListener" }.Start();
        }
        catch (Exception ex) { Log.Write($"[app] não consegui criar os semáforos de abrir janela: {ex.Message}"); }
    }

    // ---------------- demais ----------------

    private void SetEnabled(bool enabled)
    {
        _hook!.Enabled = enabled;   // pausado = o hook deixa tudo passar normalmente
        if (!enabled) _repeater!.Release();
        _tray!.SetEnabled(enabled);
    }

    // Criado só no primeiro uso.
    private FlyoutWindow Flyout => _flyout ??= new FlyoutWindow(_routes!) { KeepOpen = _keepFlyoutOpen };

    private void OpenSettings()
    {
        if (_settingsWindow != null) { _settingsWindow.BringToFront(); return; } // já aberta

        _settingsWindow = new SettingsWindow(_settings, _hook!, newSettings =>
        {
            SettingsStore.Save(newSettings);
            ApplySettings(newSettings);
            int v = _volume!.GetVolume();
            if (v >= 0) _overlay!.ShowVolume(v); // mostra a janelinha já com as novas opções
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
        if (_singleInstance != null) Log.Write("Volume Click encerrando.");
        _tray?.Dispose();
        _repeater?.Dispose();
        _hook?.Dispose();   // desinstala os hooks globais

        // Libera a instância única cedo: se algo abaixo demorar, uma nova execução já pode abrir.
        try { _singleInstance?.ReleaseMutex(); } catch { }
        _singleInstance?.Dispose();

        _flyout?.Dispose(); // na thread da UI: para os timers do mixer
        // O serviço de áudio do Windows pode demorar a responder; isso nunca pode prender o processo aberto.
        if (_volume != null && !Task.Run(() => { _watcher?.Dispose(); _volume.Dispose(); }).Wait(1500))
            Log.Write("[app] o áudio do Windows não respondeu ao encerrar; saindo mesmo assim.");

        _overlay?.Close();
        base.OnExit(e);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);
}
