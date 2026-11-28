using System.Speech.Synthesis;

namespace SpeechApp.Services;

/// <summary>Arayüzdeki ses seçim kutusunda gösterilecek ses bilgisi.</summary>
public sealed class VoiceItem
{
    public VoiceItem(string name, string culture)
    {
        Name = name;
        Culture = culture;
    }

    public string Name { get; }
    public string Culture { get; }

    public override string ToString() => $"{Name} ({Culture})";
}

/// <summary>Seslendirme sırasında o an okunan kelimenin konumu.</summary>
public sealed class WordSpokenEventArgs : EventArgs
{
    public WordSpokenEventArgs(int position, int length)
    {
        Position = position;
        Length = length;
    }

    public int Position { get; }
    public int Length { get; }
}

/// <summary>Seslendirme bittiğinde (veya iptal edildiğinde) tetiklenir.</summary>
public sealed class SpeechFinishedEventArgs : EventArgs
{
    public SpeechFinishedEventArgs(bool cancelled, Exception? error)
    {
        Cancelled = cancelled;
        Error = error;
    }

    public bool Cancelled { get; }
    public Exception? Error { get; }
}

/// <summary>
/// System.Speech.Synthesis.SpeechSynthesizer sinifini sarmalar.
/// Arayüzden bağımsızdır; olaylar arka plan iş parçacığında tetiklenebilir,
/// bu yüzden arayüz tarafında Invoke/BeginInvoke ile işlenmelidir.
/// </summary>
public sealed class TextToSpeechService : IDisposable
{
    private readonly SpeechSynthesizer _synthesizer = new();
    private Prompt? _currentPrompt;
    private bool _disposed;

    public event EventHandler<WordSpokenEventArgs>? WordSpoken;
    public event EventHandler<SpeechFinishedEventArgs>? Finished;

    public TextToSpeechService()
    {
        try
        {
            _synthesizer.SetOutputToDefaultAudioDevice();
        }
        catch (Exception ex)
        {
            _synthesizer.Dispose();
            throw new SpeechServiceException(
                "Ses çıkış aygıtı (hoparlör/kulaklık) bulunamadı veya kullanılamıyor. " +
                "Bir çıkış aygıtının bağlı ve Windows'ta seçili olduğundan emin olun.", ex);
        }

        _synthesizer.SpeakProgress += OnSpeakProgress;
        _synthesizer.SpeakCompleted += OnSpeakCompleted;
    }

    public SynthesizerState State => _synthesizer.State;

    /// <summary>Bilgisayarda yüklü ve etkin sesleri döndürür.</summary>
    public IReadOnlyList<VoiceItem> GetVoices()
    {
        return _synthesizer.GetInstalledVoices()
            .Where(v => v.Enabled)
            .Select(v => new VoiceItem(v.VoiceInfo.Name, v.VoiceInfo.Culture.Name))
            .ToList();
    }

    /// <summary>Varsayılan sesin adı (yoksa null).</summary>
    public string? DefaultVoiceName
    {
        get
        {
            try
            {
                return _synthesizer.Voice?.Name;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }

    /// <summary>Verilen metni asenkron olarak seslendirmeye başlar.</summary>
    /// <param name="rate">Konuşma hızı, -10 ile 10 arası.</param>
    /// <param name="volume">Ses düzeyi, 0 ile 100 arası.</param>
    public void Speak(string text, string? voiceName, int rate, int volume)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new SpeechServiceException("Seslendirilecek bir metin yazın.");
        }

        try
        {
            if (!string.IsNullOrEmpty(voiceName))
            {
                _synthesizer.SelectVoice(voiceName);
            }

            _synthesizer.Rate = Math.Clamp(rate, -10, 10);
            _synthesizer.Volume = Math.Clamp(volume, 0, 100);

            // Prompt, SpeakAsync'ten ÖNCE saklanır; çok kısa metinlerde tamamlanma olayı
            // SpeakAsync dönmeden tetiklenirse bile eşleşme bozulmaz.
            var prompt = new Prompt(text);
            _currentPrompt = prompt;
            _synthesizer.SpeakAsync(prompt);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            throw new SpeechServiceException(
                "Metin seslendirilemedi. Seçilen ses bu bilgisayarda kullanılamıyor olabilir: " + ex.Message, ex);
        }
    }

    public void Pause()
    {
        if (_synthesizer.State == SynthesizerState.Speaking)
        {
            _synthesizer.Pause();
        }
    }

    public void Resume()
    {
        if (_synthesizer.State == SynthesizerState.Paused)
        {
            _synthesizer.Resume();
        }
    }

    /// <summary>Çalan veya duraklatılmış seslendirmeyi tamamen durdurur.</summary>
    public void Stop()
    {
        if (_synthesizer.State == SynthesizerState.Paused)
        {
            // Duraklatılmış bir seslendirmeyi iptal etmeden önce devam ettirmek gerekir.
            _synthesizer.Resume();
        }

        _synthesizer.SpeakAsyncCancelAll();
    }

    private void OnSpeakProgress(object? sender, SpeakProgressEventArgs e)
    {
        WordSpoken?.Invoke(this, new WordSpokenEventArgs(e.CharacterPosition, e.CharacterCount));
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        // Eski (iptal edilmiş) bir seslendirmenin geç gelen olayını yok say.
        if (!ReferenceEquals(e.Prompt, _currentPrompt))
        {
            return;
        }

        Finished?.Invoke(this, new SpeechFinishedEventArgs(e.Cancelled, e.Error));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _synthesizer.SpeakProgress -= OnSpeakProgress;
        _synthesizer.SpeakCompleted -= OnSpeakCompleted;

        try
        {
            _synthesizer.SpeakAsyncCancelAll();
        }
        catch (InvalidOperationException)
        {
            // Kapanış sırasında yoksayılabilir.
        }

        _synthesizer.Dispose();
    }
}
