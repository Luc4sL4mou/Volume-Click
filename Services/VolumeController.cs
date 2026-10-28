using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace VolumeClick.Services;

/// <summary>
/// Controla o volume MESTRE do dispositivo de saída padrão e acompanha quando ele muda
/// (ex.: você troca de caixas de som para fones).
/// </summary>
public sealed class VolumeController : IDisposable, IMMNotificationClient
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly object _lock = new();
    private MMDevice? _device;

    // Marcada pelo Windows quando o dispositivo padrão muda. O aviso (IMMNotificationClient) só
    // liga esta flag: a documentação proíbe esperar um lock ou liberar o dispositivo dentro dele,
    // porque isso pode travar o serviço de áudio (e o app junto). A troca é feita na próxima mudança de volume.
    private volatile bool _defaultChanged;

    /// <summary>Volume 0–100 depois de cada mudança.</summary>
    public event Action<int>? VolumeChanged;

    public VolumeController() => _enumerator.RegisterEndpointNotificationCallback(this);

    private MMDevice Device()
    {
        if (_defaultChanged)
        {
            _defaultChanged = false;
            ResetDevice();
            Log.Write("[volume] dispositivo de saída padrão mudou; usando o novo.");
        }
        return _device ??= _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
    }

    /// <summary>Volume atual 0–100, ou -1 se não houver dispositivo de saída disponível.</summary>
    public int GetVolume()
    {
        lock (_lock)
        {
            return WithRetry(() => (int)Math.Round(Device().AudioEndpointVolume.MasterVolumeLevelScalar * 100));
        }
    }

    /// <summary>Soma 'deltaPercent' ao volume (positivo ou negativo), limitando entre 0 e 100.</summary>
    public int Change(int deltaPercent)
    {
        int result;
        lock (_lock)
        {
            result = WithRetry(() => ApplyDelta(deltaPercent));
        }
        if (result >= 0) VolumeChanged?.Invoke(result);
        return result;
    }

    // Tenta de novo com o dispositivo reaberto (ex.: fone USB removido). Se ainda falhar, registra
    // e devolve -1 em vez de lançar: isto roda em threads de fundo, onde uma exceção derrubaria o app.
    private int WithRetry(Func<int> action)
    {
        try
        {
            return action();
        }
        catch (Exception first)
        {
            ResetDevice();
            try
            {
                return action();
            }
            catch (Exception ex)
            {
                Log.Write($"[volume] sem dispositivo de saída utilizável ({first.Message} / {ex.Message}).");
                ResetDevice();
                return -1;
            }
        }
    }

    private int ApplyDelta(int delta)
    {
        var vol = Device().AudioEndpointVolume;
        int current = (int)Math.Round(vol.MasterVolumeLevelScalar * 100);
        int next = Math.Clamp(current + delta, 0, 100);
        vol.MasterVolumeLevelScalar = next / 100f;
        if (next > 0 && vol.Mute) vol.Mute = false; // subir o volume tira do mudo
        return next;
    }

    private void ResetDevice()
    {
        try { _device?.Dispose(); } catch { /* dispositivo já sumiu */ }
        _device = null;
    }

    // --- IMMNotificationClient: avisos do Windows (thread do serviço de áudio; NÃO bloquear aqui) ---
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Render) _defaultChanged = true;
    }
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) { }
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        try { _enumerator.UnregisterEndpointNotificationCallback(this); } catch { }
        lock (_lock) ResetDevice();
        _enumerator.Dispose();
    }
}
