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

    /// <summary>Volume 0–100 depois de cada mudança.</summary>
    public event Action<int>? VolumeChanged;

    public VolumeController() => _enumerator.RegisterEndpointNotificationCallback(this);

    // Cache do dispositivo; é invalidado em OnDefaultDeviceChanged.
    private MMDevice Device() =>
        _device ??= _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

    public int GetVolume()
    {
        lock (_lock)
            return (int)Math.Round(Device().AudioEndpointVolume.MasterVolumeLevelScalar * 100);
    }

    /// <summary>Soma 'deltaPercent' ao volume (positivo ou negativo), limitando entre 0 e 100.</summary>
    public int Change(int deltaPercent)
    {
        int result;
        lock (_lock)
        {
            try
            {
                result = ApplyDelta(deltaPercent);
            }
            catch (Exception ex) // dispositivo pode ter sumido (ex.: fone USB removido)
            {
                Console.WriteLine($"[volume] erro ({ex.Message}); reabrindo dispositivo padrão...");
                ResetDevice();
                result = ApplyDelta(deltaPercent);
            }
        }
        VolumeChanged?.Invoke(result);
        return result;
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
        _device?.Dispose();
        _device = null;
    }

    // --- IMMNotificationClient: avisos do Windows (chegam em thread própria do COM) ---
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow != DataFlow.Render) return;
        lock (_lock) ResetDevice();
        Console.WriteLine("[volume] dispositivo de saída padrão mudou; acompanhando o novo.");
    }
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) { }
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        _enumerator.UnregisterEndpointNotificationCallback(this);
        lock (_lock) ResetDevice();
        _enumerator.Dispose();
    }
}
