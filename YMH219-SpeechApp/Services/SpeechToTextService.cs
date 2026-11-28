using System.Speech.Recognition;

namespace SpeechApp.Services;

/// <summary>Tanınan bir cümle ve güven değeri.</summary>
public sealed class TranscriptionEventArgs : EventArgs
{
    public TranscriptionEventArgs(string text, float confidence)
    {
        Text = text;
        Confidence = confidence;
        Timestamp = DateTime.Now;
    }

    public string Text { get; }

    /// <summary>0 ile 1 arasında güven değeri.</summary>
    public float Confidence { get; }

    public DateTime Timestamp { get; }
}

/// <summary>
/// System.Speech.Recognition.SpeechRecognitionEngine sinifini sarmalar.
/// Mikrofondan alınan konuşmayı dikte (DictationGrammar) ile metne çevirir.
/// Olaylar arka plan iş parçacığında tetiklenir; arayüz tarafında Invoke gerekir.
/// </summary>
public sealed class SpeechToTextService : IDisposable
{
    private SpeechRecognitionEngine? _engine;

    public event EventHandler<TranscriptionEventArgs>? Recognized;
    public event EventHandler<string>? HypothesisChanged;
    public event EventHandler<int>? AudioLevelChanged;
    public event EventHandler<string>? ErrorOccurred;

    public bool IsListening => _engine is not null;

    /// <summary>Bilgisayarda kurulu konuşma tanıma dillerini döndürür (yoksa boş liste).</summary>
    public static IReadOnlyList<RecognizerInfo> GetInstalledRecognizers()
    {
        try
        {
            return SpeechRecognitionEngine.InstalledRecognizers();
        }
        catch (Exception)
        {
            // Konuşma tanıma bileşeni hiç yoksa liste boş kabul edilir.
            return Array.Empty<RecognizerInfo>();
        }
    }

    /// <summary>Mikrofonu dinlemeye başlar. Hata olursa <see cref="SpeechServiceException"/> fırlatır.</summary>
    public void Start(RecognizerInfo? recognizer)
    {
        if (_engine is not null)
        {
            return;
        }

        SpeechRecognitionEngine? engine = null;

        // 1) Tanıma motorunu ve dilbilgisini oluştur
        try
        {
            engine = recognizer is null
                ? new SpeechRecognitionEngine()
                : new SpeechRecognitionEngine(recognizer);
            engine.LoadGrammar(new DictationGrammar());
        }
        catch (Exception ex)
        {
            engine?.Dispose();
            throw new SpeechServiceException(
                "Konuşma tanıma servisi başlatılamadı. Windows'ta seçilen dil için konuşma tanıma " +
                "bileşeninin kurulu olduğundan emin olun (Ayarlar > Zaman ve Dil > Dil ve bölge).", ex);
        }

        // 2) Mikrofonu bağla
        try
        {
            engine.SetInputToDefaultAudioDevice();
        }
        catch (Exception ex)
        {
            engine.Dispose();
            throw new SpeechServiceException(
                "Mikrofon bulunamadı veya kullanılamıyor. Mikrofonun bağlı olduğunu ve Windows " +
                "Ayarlar > Gizlilik ve güvenlik > Mikrofon bölümünde masaüstü uygulamalarının " +
                "mikrofona erişimine izin verildiğini kontrol edin.", ex);
        }

        // 3) Dinlemeyi başlat
        engine.SpeechRecognized += OnSpeechRecognized;
        engine.SpeechHypothesized += OnSpeechHypothesized;
        engine.AudioLevelUpdated += OnAudioLevelUpdated;
        engine.RecognizeCompleted += OnRecognizeCompleted;
        _engine = engine;

        try
        {
            engine.RecognizeAsync(RecognizeMode.Multiple);
        }
        catch (Exception ex)
        {
            ReleaseEngine();
            throw new SpeechServiceException("Dinleme başlatılamadı: " + ex.Message, ex);
        }
    }

    /// <summary>Dinlemeyi durdurur ve kaynakları serbest bırakır.</summary>
    public void Stop()
    {
        ReleaseEngine();
    }

    private void ReleaseEngine()
    {
        var engine = _engine;
        if (engine is null)
        {
            return;
        }

        _engine = null;
        engine.SpeechRecognized -= OnSpeechRecognized;
        engine.SpeechHypothesized -= OnSpeechHypothesized;
        engine.AudioLevelUpdated -= OnAudioLevelUpdated;
        engine.RecognizeCompleted -= OnRecognizeCompleted;

        try
        {
            engine.RecognizeAsyncCancel();
        }
        catch (InvalidOperationException)
        {
            // Zaten durmuş olabilir.
        }

        engine.Dispose();
    }

    private void OnSpeechRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        if (!ReferenceEquals(sender, _engine) || string.IsNullOrWhiteSpace(e.Result?.Text))
        {
            return;
        }

        Recognized?.Invoke(this, new TranscriptionEventArgs(e.Result.Text, e.Result.Confidence));
    }

    private void OnSpeechHypothesized(object? sender, SpeechHypothesizedEventArgs e)
    {
        if (ReferenceEquals(sender, _engine) && e.Result is not null)
        {
            HypothesisChanged?.Invoke(this, e.Result.Text);
        }
    }

    private void OnAudioLevelUpdated(object? sender, AudioLevelUpdatedEventArgs e)
    {
        if (ReferenceEquals(sender, _engine))
        {
            AudioLevelChanged?.Invoke(this, e.AudioLevel);
        }
    }

    private void OnRecognizeCompleted(object? sender, RecognizeCompletedEventArgs e)
    {
        // Dinleme beklenmedik şekilde sona erdiyse (örneğin mikrofon çıkarıldı) bildir.
        if (ReferenceEquals(sender, _engine) && e.Error is not null)
        {
            ErrorOccurred?.Invoke(this, "Mikrofon dinlemesi beklenmedik şekilde durdu: " + e.Error.Message);
        }
    }

    public void Dispose()
    {
        ReleaseEngine();
    }
}
