namespace VolumeClick.Services;

/// <summary>
/// Transforma "botão pressionado/solto" em ações: 1 passo ao pressionar e,
/// se continuar segurando, repete a cada RepeatIntervalMs depois de InitialDelayMs.
/// </summary>
public sealed class ButtonRepeater : IDisposable
{
    private readonly Action<int> _step; // recebe +1 ou -1 (direção)
    private readonly Timer _timer;
    private volatile int _direction;

    public int InitialDelayMs { get; set; } = 400;
    public int RepeatIntervalMs { get; set; } = 80;

    public ButtonRepeater(Action<int> step)
    {
        _step = step;
        _timer = new Timer(_ => _step(_direction), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Press(int direction)
    {
        _direction = direction;
        // Roda fora do callback do hook (thread do pool) para o mouse nunca esperar pelo áudio.
        ThreadPool.QueueUserWorkItem(_ => _step(direction));
        _timer.Change(InitialDelayMs, RepeatIntervalMs);
    }

    public void Release() => _timer.Change(Timeout.Infinite, Timeout.Infinite);

    public void Dispose() => _timer.Dispose();
}
