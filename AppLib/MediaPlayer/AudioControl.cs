using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Providers;
using SoundFlow.Structs;

public abstract class AudioControl : IDisposable
{
    private readonly MiniAudioEngine _engine;
    private readonly AudioPlaybackDevice _device;
    private readonly FileStream _stream;
    private readonly ISoundDataProvider _provider;
    private readonly SoundPlayer _player;
    private bool _disposed;

    public string Source { get; }
    public string Format { get; }
    public int SampleRate { get; }
    public int Channels { get; }
    public TimeSpan Duration => TimeSpan.FromSeconds(_player.Duration);
    public TimeSpan Position => TimeSpan.FromSeconds(_player.Time);
    public bool IsPlaying => _player.State == PlaybackState.Playing;

    protected AudioControl(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Chybí cesta k souboru.", nameof(path));

        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Audio soubor neexistuje.", fullPath);

        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        if (ext is not (".wav" or ".mp3" or ".flac" or ".ogg"))
            throw new NotSupportedException($"Nepodporovaný formát: {ext}");

        var engine = new MiniAudioEngine();
        var audioFormat = new AudioFormat
        {
            Format = SampleFormat.F32,
            SampleRate = 48000,
            Channels = 2
        };

        AudioPlaybackDevice? device = null;
        FileStream? stream = null;
        ISoundDataProvider? provider = null;
        SoundPlayer? player = null;
        try
        {
            device = engine.InitializePlaybackDevice(deviceInfo: null, audioFormat);
            stream = File.OpenRead(fullPath);
            provider = new StreamDataProvider(engine, audioFormat, stream);
            player = new SoundPlayer(engine, audioFormat, provider);

            Source = fullPath;
            Format = ext;
            SampleRate = audioFormat.SampleRate;
            Channels = audioFormat.Channels;
            _engine = engine;
            _device = device;
            _stream = stream;
            _provider = provider;
            _player = player;

            _device.MasterMixer.AddComponent(_player);
            _device.Start();
        }
        catch
        {
            player?.Dispose();
            provider?.Dispose();
            stream?.Dispose();
            device?.Dispose();
            engine.Dispose();
            throw;
        }
    }

    public virtual void Play() => _player.Play();

    public virtual void Pause() => _player.Pause();

    public virtual void Stop() => _player.Stop();

    public virtual void SetVolume(float volume) => _player.Volume = Math.Clamp(volume, 0f, 1f);

    public virtual bool TrySeek(TimeSpan target)
    {
        if (target < TimeSpan.Zero)
            return false;

        return _player.Seek((float)target.TotalSeconds);
    }

    public virtual void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _player.Stop();
        _device.MasterMixer.RemoveComponent(_player);
        _device.Stop();
        _player.Dispose();
        _provider.Dispose();
        _stream.Dispose();
        _device.Dispose();
        _engine.Dispose();
    }
}
