using System.Diagnostics;
using System.Runtime.InteropServices;
using VolumeClick.Input;
using VolumeClick.Services;

namespace VolumeClick.Native;

/// <summary>
/// Hooks globais de mouse (WH_MOUSE_LL) e teclado (WH_KEYBOARD_LL) numa thread própria com seu
/// loop de mensagens, para nunca competir com a interface e não causar lag.
/// Quando uma entrada corresponde a um dos atalhos configurados, ela é ENGOLIDA (return 1):
/// o app em foco nunca a recebe. Também oferece um "modo captura" para a tela de configurações.
/// </summary>
public sealed class InputHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
    private const int WM_QUIT = 0x0012, WM_TIMER = 0x0113;
    private const uint WatchdogMs = 3000;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int WM_MBUTTONDOWN = 0x0207, WM_MBUTTONUP = 0x0208, WM_MOUSEWHEEL = 0x020A;
    private const int WM_XBUTTONDOWN = 0x020B, WM_XBUTTONUP = 0x020C;
    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_ESCAPE = 0x1B;

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    // Guardados em campos: se o GC coletasse os delegates, o Windows chamaria memória inválida (crash).
    private readonly HookProc _mouseProc, _keyProc;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _mouseHook, _keyHook, _module;

    // Vigia: último momento (GetTickCount) em que o Windows chamou um dos nossos hooks.
    private int _lastCallbackTick;
    private int _lastReinstallLogTick, _reinstallsSinceLog;

    private volatile Binding[] _bindings = Array.Empty<Binding>();
    private volatile bool _resetHeld;
    private volatile Action<InputTrigger?>? _capture;

    // Só usados na thread do hook (sem lock).
    // Entradas que engolimos ao PRESSIONAR; precisamos engolir também o "soltar" correspondente.
    private readonly Dictionary<(TriggerKind, int), VolumeAction?> _held = new();
    private int _wheelAccum;

    /// <summary>Quando false, os atalhos não agem e tudo passa normalmente (a captura continua funcionando).</summary>
    public volatile bool Enabled = true;

    /// <summary>Atalho pressionado (botão/tecla). Chamado no callback do hook: handlers MUITO rápidos.</summary>
    public event Action<Binding>? Pressed;
    /// <summary>O botão/tecla foi solto.</summary>
    public event Action<VolumeAction>? Released;
    /// <summary>Um "toque" da roda do mouse (não tem segurar/soltar).</summary>
    public event Action<VolumeAction>? Pulse;

    public InputHook()
    {
        _mouseProc = MouseCallback;
        _keyProc = KeyCallback;
    }

    /// <summary>Define os atalhos ativos (mouse e/ou teclado). Lista vazia = nada é bloqueado.</summary>
    public void SetBindings(IEnumerable<Binding> bindings)
    {
        _bindings = bindings.ToArray();
        _resetHeld = true; // a thread do hook limpa o estado de "segurando" na próxima entrada
    }

    /// <summary>
    /// Captura a PRÓXIMA entrada (botão do mouse, tecla com modificadores, roda com modificador).
    /// Chama onDone(trigger) na thread do hook, ou onDone(null) se foi Esc. Esc sozinho cancela.
    /// </summary>
    public void BeginCapture(Action<InputTrigger?> onDone) => _capture = onDone;
    public void CancelCapture() => _capture = null;

    public void Start()
    {
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = GetCurrentThreadId();
            using (var module = Process.GetCurrentProcess().MainModule!)
                _module = GetModuleHandle(module.ModuleName);
            InstallHooks();
            Log.Write($"[hook] hooks instalados (thread {_threadId}).");
            ready.Set();

            // Vigia: a cada 3 s confere se o Windows não removeu os hooks (veja CheckHooksAlive).
            SetTimer(IntPtr.Zero, IntPtr.Zero, WatchdogMs, IntPtr.Zero);

            // Loop de mensagens: sem ele o Windows não entrega eventos aos hooks.
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_TIMER) CheckHooksAlive();
            }

            // Libera os hooks ao sair.
            if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
            if (_keyHook != IntPtr.Zero) UnhookWindowsHookEx(_keyHook);
            _mouseHook = _keyHook = IntPtr.Zero;
        }) { IsBackground = true, Name = "InputHook" };
        _thread.Start();
        ready.Wait();
    }

    // Instala os hooks novos ANTES de remover os antigos: não existe instante sem hook.
    private void InstallHooks()
    {
        var mouse = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, _module, 0);
        if (mouse == IntPtr.Zero)
            Log.Write($"[hook] FALHOU ao instalar o hook de mouse. Erro Win32: {Marshal.GetLastWin32Error()}");
        var key = SetWindowsHookEx(WH_KEYBOARD_LL, _keyProc, _module, 0);
        if (key == IntPtr.Zero)
            Log.Write($"[hook] FALHOU ao instalar o hook de teclado. Erro Win32: {Marshal.GetLastWin32Error()}");

        if (mouse != IntPtr.Zero)
        {
            if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
            _mouseHook = mouse;
        }
        if (key != IntPtr.Zero)
        {
            if (_keyHook != IntPtr.Zero) UnhookWindowsHookEx(_keyHook);
            _keyHook = key;
        }
        _lastCallbackTick = Environment.TickCount;
    }

    /// <summary>
    /// O Windows remove um hook de baixo nível EM SILÊNCIO quando ele demora a responder (PC sob carga,
    /// volta da suspensão...), e os atalhos param até reabrir o app. Aqui comparamos a última entrada
    /// do sistema (GetLastInputInfo) com a última vez que nossos hooks foram chamados: se houve
    /// mouse/teclado depois disso e ninguém nos chamou, os hooks foram removidos e são reinstalados.
    /// (Na tela de bloqueio isso também dispara; reinstalar sem necessidade é inofensivo.)
    /// </summary>
    private void CheckHooksAlive()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return;
        if (unchecked((int)info.dwTime - _lastCallbackTick) <= 1500) return;

        // Se um botão/tecla estava pressionado quando o hook sumiu, o "soltar" se perdeu: solta agora.
        foreach (var action in _held.Values)
            if (action != null) Released?.Invoke(action.Value);
        _held.Clear();

        InstallHooks();

        _reinstallsSinceLog++;
        int now = Environment.TickCount;
        if (unchecked(now - _lastReinstallLogTick) > 60_000) // no máximo 1 linha por minuto no log
        {
            Log.Write($"[hook] hooks reinstalados ({_reinstallsSinceLog}x): havia entrada do mouse/teclado sem os hooks serem chamados.");
            _reinstallsSinceLog = 0;
            _lastReinstallLogTick = now;
        }
    }

    // ---------------- callbacks do Windows ----------------

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        _lastCallbackTick = Environment.TickCount; // prova de vida para o vigia
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            // Filtro rápido: movimentos do mouse (milhares por segundo) passam direto.
            if (msg is WM_XBUTTONDOWN or WM_XBUTTONUP or WM_MBUTTONDOWN or WM_MBUTTONUP or WM_MOUSEWHEEL)
            {
                try
                {
                    // MSLLHOOKSTRUCT: POINT pt (8 bytes) e depois mouseData (offset 8).
                    int mouseData = Marshal.ReadInt32(lParam, 8);
                    bool swallow = false;
                    switch (msg)
                    {
                        case WM_XBUTTONDOWN or WM_XBUTTONUP:
                            int which = (mouseData >> 16) & 0xFFFF; // high-word: 1 = XButton1, 2 = XButton2
                            if (which is 1 or 2)
                                swallow = msg == WM_XBUTTONDOWN ? OnDown(TriggerKind.Mouse, which) : OnUp(TriggerKind.Mouse, which);
                            break;
                        case WM_MBUTTONDOWN:
                            swallow = OnDown(TriggerKind.Mouse, InputTrigger.MiddleButton);
                            break;
                        case WM_MBUTTONUP:
                            swallow = OnUp(TriggerKind.Mouse, InputTrigger.MiddleButton);
                            break;
                        case WM_MOUSEWHEEL:
                            swallow = OnWheel((short)((mouseData >> 16) & 0xFFFF));
                            break;
                    }
                    if (swallow) return (IntPtr)1; // engole: o app em foco nunca recebe
                }
                catch (Exception ex) { Console.WriteLine($"[hook] erro no mouse: {ex.Message}"); }
            }
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        _lastCallbackTick = Environment.TickCount; // prova de vida para o vigia
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (down || msg is WM_KEYUP or WM_SYSKEYUP)
            {
                try
                {
                    int vk = Marshal.ReadInt32(lParam); // KBDLLHOOKSTRUCT.vkCode é o 1º campo
                    if (down ? OnDown(TriggerKind.Key, vk) : OnUp(TriggerKind.Key, vk)) return (IntPtr)1;
                }
                catch (Exception ex) { Console.WriteLine($"[hook] erro no teclado: {ex.Message}"); }
            }
        }
        return CallNextHookEx(_keyHook, nCode, wParam, lParam);
    }

    // ---------------- lógica (thread do hook) ----------------

    private bool OnDown(TriggerKind kind, int code)
    {
        if (_resetHeld) { _held.Clear(); _resetHeld = false; }
        var key = (kind, code);

        var capture = _capture;
        if (capture != null)
        {
            if (kind == TriggerKind.Key && InputTrigger.IsModifierKey(code)) return false; // só segurando Ctrl/Alt/Shift: espera a tecla
            var mods = CurrentModifiers();
            _capture = null;
            _held[key] = null; // engole o "soltar" desta entrada também
            bool cancel = kind == TriggerKind.Key && code == VK_ESCAPE && mods == KeyModifiers.None;
            capture(cancel ? null : new InputTrigger(kind, code, mods));
            return true;
        }

        if (!Enabled) return false;
        if (_held.ContainsKey(key)) return true; // repetição automática da tecla enquanto segura: só engole

        var binding = Match(kind, code);
        if (binding == null) return false;
        _held[key] = binding.Value.Action;
        Pressed?.Invoke(binding.Value);
        return true;
    }

    private bool OnUp(TriggerKind kind, int code)
    {
        if (!_held.Remove((kind, code), out var action)) return false;
        if (action != null) Released?.Invoke(action.Value);
        return true;
    }

    private bool OnWheel(int delta)
    {
        if (delta == 0) return false;
        int dir = delta > 0 ? 1 : -1;

        var capture = _capture;
        if (capture != null)
        {
            var mods = CurrentModifiers();
            if (mods == KeyModifiers.None) return false; // roda sem modificador = rolagem normal
            _capture = null;
            capture(new InputTrigger(TriggerKind.Wheel, dir, mods));
            return true;
        }

        if (!Enabled) return false;
        var binding = Match(TriggerKind.Wheel, dir);
        if (binding == null) return false;
        var action = binding.Value.Action;

        // Mouses de roda "fina" mandam deltas pequenos; soma até completar um "clique" (120).
        _wheelAccum = Math.Sign(_wheelAccum) == dir ? _wheelAccum + delta : delta;
        int notches = Math.Min(Math.Abs(_wheelAccum) / 120, 10);
        _wheelAccum -= dir * notches * 120;
        for (int i = 0; i < notches; i++) Pulse?.Invoke(action);
        return true;
    }

    private Binding? Match(TriggerKind kind, int code)
    {
        var items = _bindings;
        // "+" do teclado numérico e "=/+" da fileira de cima são tratados como a mesma tecla.
        int matchCode = kind == TriggerKind.Key ? InputTrigger.NormalizeKeyCode(code) : code;

        bool anyKey = false;
        foreach (var b in items)
            if (b.Trigger.Kind == kind && b.Trigger.MatchCode == matchCode) { anyKey = true; break; }
        if (!anyKey) return null; // caso comum: nem consulta o estado dos modificadores

        var mods = CurrentModifiers();
        foreach (var b in items) // 1º: modificadores exatamente iguais
            if (b.Trigger.Kind == kind && b.Trigger.MatchCode == matchCode && b.Trigger.Modifiers == mods) return b;

        if (kind == TriggerKind.Key && mods.HasFlag(KeyModifiers.Shift))
        {
            // 2º: tolera Shift a mais (ex.: o "+" da fileira de cima exige Shift em muitos teclados).
            var withoutShift = mods & ~KeyModifiers.Shift;
            foreach (var b in items)
                if (b.Trigger.Kind == kind && b.Trigger.MatchCode == matchCode && b.Trigger.Modifiers == withoutShift) return b;
        }
        return null;
    }

    // Ctrl/Alt/Shift nunca são engolidos, então o estado físico do Windows é confiável.
    private static KeyModifiers CurrentModifiers()
    {
        var m = KeyModifiers.None;
        if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0) m |= KeyModifiers.Ctrl;
        if ((GetAsyncKeyState(VK_MENU) & 0x8000) != 0) m |= KeyModifiers.Alt;
        if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) m |= KeyModifiers.Shift;
        return m;
    }

    public void Dispose()
    {
        if (_thread is null) return;
        PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero); // encerra o loop -> desinstala os hooks
        _thread.Join(2000);
        _thread = null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam;
        public uint time; public POINT pt;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    [DllImport("user32.dll")]
    private static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
