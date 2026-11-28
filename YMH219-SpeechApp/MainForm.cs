using System.Globalization;
using System.Speech.Recognition;
using System.Text;
using SpeechApp.Services;

namespace SpeechApp;

/// <summary>
/// Ana pencere: sol tarafta Text-to-Speech, sag tarafta Speech-to-Text bolumu bulunur.
/// Aynı anda yalnızca tek bir işlem aktif olabilir (mikrofon hoparlör sesini yakalamasın diye).
/// </summary>
public sealed class MainForm : Form
{
    /// <summary>Uygulamanın o anki işlem durumu.</summary>
    private enum AppState
    {
        Idle,
        Speaking,
        Paused,
        Listening
    }

    /// <summary>Tanıma dili seçim kutusu için sarmalayıcı.</summary>
    private sealed class RecognizerItem
    {
        public RecognizerItem(RecognizerInfo info) => Info = info;

        public RecognizerInfo Info { get; }

        public override string ToString() => $"{Info.Culture.DisplayName} ({Info.Culture.Name})";
    }

    // ---- Servisler ----
    private readonly TextToSpeechService? _tts;
    private readonly SpeechToTextService _stt = new();
    private readonly List<string> _startupWarnings = new();

    private AppState _state = AppState.Idle;
    private bool _ttsAvailable;
    private bool _sttAvailable;

    // ---- Üst bilgi şeridi ve durum çubuğu ----
    private readonly Label _banner = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();

    // ---- Text-to-Speech kontrolleri ----
    private readonly RichTextBox _rtbTts = new();
    private readonly ComboBox _cmbVoice = new();
    private readonly TrackBar _trackRate = new();
    private readonly TrackBar _trackVolume = new();
    private readonly Label _lblRate = new();
    private readonly Label _lblVolume = new();
    private readonly Button _btnSpeak = new();
    private readonly Button _btnPause = new();
    private readonly Button _btnStop = new();
    private readonly Button _btnClearTts = new();

    // ---- Speech-to-Text kontrolleri ----
    private readonly ComboBox _cmbRecognizer = new();
    private readonly Button _btnListen = new();
    private readonly Button _btnStopListen = new();
    private readonly ProgressBar _audioLevel = new();
    private readonly Label _lblHypothesis = new();
    private readonly RichTextBox _rtbStt = new();
    private readonly ListView _lvHistory = new();
    private readonly Button _btnClearStt = new();
    private readonly Button _btnSave = new();

    public MainForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "YMH219 – Konuşma Uygulaması (Text-to-Speech / Speech-to-Text)";
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(1100, 720);
        MinimumSize = new Size(980, 640);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();

        InitializeTextToSpeech(out _tts);
        InitializeSpeechToText();

        SetState(AppState.Idle);
    }

    // =====================================================================
    //  Başlangıç
    // =====================================================================

    private void InitializeTextToSpeech(out TextToSpeechService? tts)
    {
        tts = null;
        try
        {
            var service = new TextToSpeechService();
            var voices = service.GetVoices();
            if (voices.Count == 0)
            {
                service.Dispose();
                _startupWarnings.Add(
                    "Bu bilgisayarda yüklü bir ses (voice) bulunamadı. Text-to-Speech bölümü devre dışı.");
                return;
            }

            foreach (var voice in voices)
            {
                _cmbVoice.Items.Add(voice);
            }

            var defaultName = service.DefaultVoiceName;
            var defaultIndex = 0;
            for (var i = 0; i < voices.Count; i++)
            {
                if (voices[i].Name == defaultName)
                {
                    defaultIndex = i;
                    break;
                }
            }

            _cmbVoice.SelectedIndex = defaultIndex;

            service.WordSpoken += (_, e) => UiInvoke(() => HighlightWord(e.Position, e.Length));
            service.Finished += (_, e) => UiInvoke(() => OnSpeechFinished(e));

            tts = service;
            _ttsAvailable = true;
        }
        catch (SpeechServiceException ex)
        {
            _startupWarnings.Add("Text-to-Speech başlatılamadı: " + ex.Message);
        }
        catch (Exception ex)
        {
            _startupWarnings.Add("Text-to-Speech başlatılırken beklenmeyen bir hata oluştu: " + ex.Message);
        }
    }

    private void InitializeSpeechToText()
    {
        var recognizers = SpeechToTextService.GetInstalledRecognizers();
        if (recognizers.Count == 0)
        {
            _startupWarnings.Add(
                "Bu bilgisayarda kurulu bir konuşma tanıma (Speech Recognition) dili bulunamadı. " +
                "Speech-to-Text bölümü devre dışı. Windows Ayarlar > Zaman ve Dil > Dil ve bölge " +
                "bölümünden konuşma tanıma desteği olan bir dil ekleyin.");
            return;
        }

        var uiCulture = CultureInfo.CurrentUICulture;
        var selected = 0;
        for (var i = 0; i < recognizers.Count; i++)
        {
            _cmbRecognizer.Items.Add(new RecognizerItem(recognizers[i]));
            if (recognizers[i].Culture.Name == uiCulture.Name)
            {
                selected = i;
            }
        }

        _cmbRecognizer.SelectedIndex = selected;

        _stt.Recognized += (_, e) => UiInvoke(() => OnTranscribed(e));
        _stt.HypothesisChanged += (_, text) => UiInvoke(() => _lblHypothesis.Text = "Geçici sonuç: " + text);
        _stt.AudioLevelChanged += (_, level) => UiInvoke(() => SetAudioLevel(level));
        _stt.ErrorOccurred += (_, message) => UiInvoke(() => OnListeningFailed(message));

        _sttAvailable = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        if (_startupWarnings.Count > 0)
        {
            ShowWarning(string.Join(Environment.NewLine + Environment.NewLine, _startupWarnings));
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _stt.Dispose();
        _tts?.Dispose();
        base.OnFormClosed(e);
    }

    // =====================================================================
    //  Arayüz kurulumu
    // =====================================================================

    private void BuildLayout()
    {
        SuspendLayout();

        _banner.Dock = DockStyle.Fill;
        _banner.TextAlign = ContentAlignment.MiddleLeft;
        _banner.Font = new Font("Segoe UI Semibold", 11.5F);
        _banner.ForeColor = Color.White;
        _banner.Padding = new Padding(14, 0, 0, 0);
        _banner.Margin = new Padding(0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(8),
            Margin = new Padding(0)
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        content.Controls.Add(BuildTtsGroup(), 0, 0);
        content.Controls.Add(BuildSttGroup(), 1, 0);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.Controls.Add(_banner, 0, 0);
        root.Controls.Add(content, 0, 1);

        _statusLabel.Text = "Hazır";
        _statusStrip.Items.Add(_statusLabel);

        Controls.Add(root);
        Controls.Add(_statusStrip);
        root.BringToFront();

        ResumeLayout(true);
    }

    private GroupBox BuildTtsGroup()
    {
        var group = new GroupBox
        {
            Text = "Text-to-Speech (Metinden Sese)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Margin = new Padding(6)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var caption = new Label
        {
            Text = "Seslendirilecek metin:",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        _rtbTts.Dock = DockStyle.Fill;
        _rtbTts.Font = new Font("Segoe UI", 11F);
        _rtbTts.HideSelection = false;
        _rtbTts.Margin = new Padding(0, 0, 0, 8);
        _rtbTts.Text = "Hello! This is a sample text for the object oriented programming speech application. " +
                       "You can replace it with your own text and press the Start button.";

        var options = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 3,
            Margin = new Padding(0, 0, 0, 8)
        };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        options.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        options.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        options.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _cmbVoice.Dock = DockStyle.Fill;
        _cmbVoice.DropDownStyle = ComboBoxStyle.DropDownList;

        ConfigureSlider(_trackRate, -10, 10, 0, 5);
        ConfigureSlider(_trackVolume, 0, 100, 100, 25);
        _lblRate.Text = "Hız: 0";
        _lblVolume.Text = "Ses düzeyi: 100";
        ConfigureSliderLabel(_lblRate);
        ConfigureSliderLabel(_lblVolume);
        _trackRate.ValueChanged += (_, _) => _lblRate.Text = $"Hız: {_trackRate.Value}";
        _trackVolume.ValueChanged += (_, _) => _lblVolume.Text = $"Ses düzeyi: {_trackVolume.Value}";

        var voiceLabel = new Label { Text = "Ses:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        options.Controls.Add(voiceLabel, 0, 0);
        options.Controls.Add(_cmbVoice, 1, 0);
        options.Controls.Add(_lblRate, 0, 1);
        options.Controls.Add(_trackRate, 1, 1);
        options.Controls.Add(_lblVolume, 0, 2);
        options.Controls.Add(_trackVolume, 1, 2);

        ConfigureButton(_btnSpeak, "Başlat", OnSpeakClick);
        ConfigureButton(_btnPause, "Duraklat", OnPauseClick);
        ConfigureButton(_btnStop, "Durdur", OnStopSpeakingClick);
        ConfigureButton(_btnClearTts, "Temizle", OnClearTtsClick);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0)
        };
        buttons.Controls.AddRange(new Control[] { _btnSpeak, _btnPause, _btnStop, _btnClearTts });

        layout.Controls.Add(caption, 0, 0);
        layout.Controls.Add(_rtbTts, 0, 1);
        layout.Controls.Add(options, 0, 2);
        layout.Controls.Add(buttons, 0, 3);

        group.Controls.Add(layout);
        return group;
    }

    private GroupBox BuildSttGroup()
    {
        var group = new GroupBox
        {
            Text = "Speech-to-Text (Konuşmadan Metne)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Margin = new Padding(6)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // dil seçimi
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // başlat/durdur
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // mikrofon düzeyi + geçici sonuç
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // "Dönüştürülen metin" başlığı
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));      // metin alanı
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // "Tanıma geçmişi" başlığı
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));      // liste
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // temizle/kaydet

        // Dil seçimi
        var languageRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        };
        languageRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        languageRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        languageRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _cmbRecognizer.Dock = DockStyle.Fill;
        _cmbRecognizer.DropDownStyle = ComboBoxStyle.DropDownList;
        languageRow.Controls.Add(
            new Label { Text = "Tanıma dili:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        languageRow.Controls.Add(_cmbRecognizer, 1, 0);

        // Başlat / Durdur
        ConfigureButton(_btnListen, "Dinlemeyi Başlat", OnListenClick);
        ConfigureButton(_btnStopListen, "Dinlemeyi Durdur", OnStopListenClick);
        var listenButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 8)
        };
        listenButtons.Controls.AddRange(new Control[] { _btnListen, _btnStopListen });

        // Mikrofon düzeyi ve geçici sonuç
        _audioLevel.Dock = DockStyle.Top;
        _audioLevel.Minimum = 0;
        _audioLevel.Maximum = 100;
        _audioLevel.Height = 14;
        _audioLevel.Margin = new Padding(0, 0, 0, 4);
        _lblHypothesis.Text = "Geçici sonuç: —";
        _lblHypothesis.AutoSize = true;
        _lblHypothesis.ForeColor = SystemColors.GrayText;
        var levelPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0, 0, 0, 8)
        };
        levelPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        levelPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        levelPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        levelPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        levelPanel.Controls.Add(new Label { Text = "Mikrofon düzeyi:", AutoSize = true }, 0, 0);
        levelPanel.Controls.Add(_audioLevel, 0, 1);
        levelPanel.Controls.Add(_lblHypothesis, 0, 2);

        // Dönüştürülen metin
        var textCaption = new Label
        {
            Text = "Dönüştürülen metin:",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };
        _rtbStt.Dock = DockStyle.Fill;
        _rtbStt.Font = new Font("Segoe UI", 11F);
        _rtbStt.Margin = new Padding(0, 0, 0, 8);
        _rtbStt.TextChanged += (_, _) => UpdateButtons();

        // Zaman damgalı geçmiş
        var historyCaption = new Label
        {
            Text = "Tanıma geçmişi (zaman damgalı):",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };
        _lvHistory.Dock = DockStyle.Fill;
        _lvHistory.View = View.Details;
        _lvHistory.FullRowSelect = true;
        _lvHistory.GridLines = true;
        _lvHistory.HideSelection = false;
        _lvHistory.Margin = new Padding(0, 0, 0, 8);
        _lvHistory.Columns.Add("Saat", 90);
        _lvHistory.Columns.Add("Metin", 300);
        _lvHistory.Columns.Add("Güven", 70);
        _lvHistory.Resize += (_, _) => ResizeHistoryColumns();

        // Temizle / Kaydet
        ConfigureButton(_btnClearStt, "Temizle", OnClearSttClick);
        ConfigureButton(_btnSave, "Metni .txt Olarak Kaydet", OnSaveClick);
        var bottomButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0)
        };
        bottomButtons.Controls.AddRange(new Control[] { _btnClearStt, _btnSave });

        layout.Controls.Add(languageRow, 0, 0);
        layout.Controls.Add(listenButtons, 0, 1);
        layout.Controls.Add(levelPanel, 0, 2);
        layout.Controls.Add(textCaption, 0, 3);
        layout.Controls.Add(_rtbStt, 0, 4);
        layout.Controls.Add(historyCaption, 0, 5);
        layout.Controls.Add(_lvHistory, 0, 6);
        layout.Controls.Add(bottomButtons, 0, 7);

        group.Controls.Add(layout);
        return group;
    }

    private static void ConfigureButton(Button button, string text, EventHandler onClick)
    {
        button.Text = text;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(110, 34);
        button.Padding = new Padding(6, 0, 6, 0);
        button.Margin = new Padding(0, 0, 8, 6);
        button.Click += onClick;
    }

    private static void ConfigureSlider(TrackBar track, int min, int max, int value, int tickFrequency)
    {
        track.Minimum = min;
        track.Maximum = max;
        track.Value = value;
        track.TickFrequency = tickFrequency;
        track.Dock = DockStyle.Fill;
    }

    private static void ConfigureSliderLabel(Label label)
    {
        label.AutoSize = false;
        label.Dock = DockStyle.Fill;
        label.TextAlign = ContentAlignment.MiddleLeft;
    }

    private void ResizeHistoryColumns()
    {
        if (_lvHistory.Columns.Count < 3)
        {
            return;
        }

        var remaining = _lvHistory.ClientSize.Width
                        - _lvHistory.Columns[0].Width
                        - _lvHistory.Columns[2].Width;
        _lvHistory.Columns[1].Width = Math.Max(120, remaining);
    }

    // =====================================================================
    //  Text-to-Speech olayları
    // =====================================================================

    private void OnSpeakClick(object? sender, EventArgs e)
    {
        if (_tts is null || _state != AppState.Idle)
        {
            return;
        }

        var text = _rtbTts.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowWarning("Seslendirilecek bir metin yazın.");
            return;
        }

        try
        {
            var voice = (_cmbVoice.SelectedItem as VoiceItem)?.Name;
            _tts.Speak(text, voice, _trackRate.Value, _trackVolume.Value);
            SetState(AppState.Speaking);
        }
        catch (SpeechServiceException ex)
        {
            SetState(AppState.Idle);
            ShowError(ex.Message);
        }
    }

    private void OnPauseClick(object? sender, EventArgs e)
    {
        if (_tts is null)
        {
            return;
        }

        if (_state == AppState.Speaking)
        {
            _tts.Pause();
            SetState(AppState.Paused);
        }
        else if (_state == AppState.Paused)
        {
            _tts.Resume();
            SetState(AppState.Speaking);
        }
    }

    private void OnStopSpeakingClick(object? sender, EventArgs e)
    {
        if (_tts is null)
        {
            return;
        }

        _tts.Stop();
        _rtbTts.Select(0, 0);
        SetState(AppState.Idle);
    }

    private void OnClearTtsClick(object? sender, EventArgs e)
    {
        if (_state is AppState.Speaking or AppState.Paused)
        {
            _tts?.Stop();
            SetState(AppState.Idle);
        }

        _rtbTts.Clear();
        _rtbTts.Focus();
        SetStatus("Seslendirme metni temizlendi.");
    }

    private void HighlightWord(int position, int length)
    {
        if (_state is not (AppState.Speaking or AppState.Paused))
        {
            return;
        }

        if (position < 0 || length < 0 || position + length > _rtbTts.TextLength)
        {
            return;
        }

        _rtbTts.Select(position, length);
    }

    private void OnSpeechFinished(SpeechFinishedEventArgs e)
    {
        _rtbTts.Select(0, 0);
        SetState(AppState.Idle);

        if (e.Error is not null)
        {
            ShowError("Seslendirme sırasında bir hata oluştu: " + e.Error.Message);
        }
        else if (!e.Cancelled)
        {
            SetStatus("Seslendirme tamamlandı.");
        }
    }

    // =====================================================================
    //  Speech-to-Text olayları
    // =====================================================================

    private void OnListenClick(object? sender, EventArgs e)
    {
        if (!_sttAvailable || _state != AppState.Idle)
        {
            return;
        }

        try
        {
            _stt.Start((_cmbRecognizer.SelectedItem as RecognizerItem)?.Info);
            _lblHypothesis.Text = "Geçici sonuç: —";
            SetState(AppState.Listening);
        }
        catch (SpeechServiceException ex)
        {
            SetState(AppState.Idle);
            ShowError(ex.Message);
        }
    }

    private void OnStopListenClick(object? sender, EventArgs e)
    {
        StopListening();
        SetStatus("Dinleme durduruldu.");
    }

    private void StopListening()
    {
        _stt.Stop();
        _audioLevel.Value = 0;
        _lblHypothesis.Text = "Geçici sonuç: —";
        SetState(AppState.Idle);
    }

    private void OnListeningFailed(string message)
    {
        StopListening();
        ShowError(message);
    }

    private void OnTranscribed(TranscriptionEventArgs e)
    {
        if (_state != AppState.Listening)
        {
            return;
        }

        _lblHypothesis.Text = "Geçici sonuç: —";
        _rtbStt.AppendText(e.Text + Environment.NewLine);

        var item = new ListViewItem(new[]
        {
            e.Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            e.Text,
            $"%{e.Confidence * 100:0}"
        });
        _lvHistory.Items.Add(item);
        item.EnsureVisible();
    }

    private void SetAudioLevel(int level)
    {
        if (_state == AppState.Listening)
        {
            _audioLevel.Value = Math.Clamp(level, _audioLevel.Minimum, _audioLevel.Maximum);
        }
    }

    private void OnClearSttClick(object? sender, EventArgs e)
    {
        _rtbStt.Clear();
        _lvHistory.Items.Clear();
        _lblHypothesis.Text = "Geçici sonuç: —";
        SetStatus("Dönüştürülen metin temizlendi.");
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (_rtbStt.TextLength == 0)
        {
            ShowWarning("Kaydedilecek bir metin yok.");
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Dönüştürülen metni kaydet",
            Filter = "Metin dosyası (*.txt)|*.txt",
            DefaultExt = "txt",
            FileName = $"konusma_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, _rtbStt.Text, Encoding.UTF8);
            SetStatus("Metin kaydedildi: " + dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Dosya kaydedilemedi: " + ex.Message);
        }
    }

    // =====================================================================
    //  Durum yönetimi ve yardımcılar
    // =====================================================================

    private void SetState(AppState state)
    {
        _state = state;

        switch (state)
        {
            case AppState.Speaking:
                SetBanner("Aktif işlem: Metin seslendiriliyor (Text-to-Speech)", "#1D4ED8");
                SetStatus("Seslendirme sürüyor…");
                break;
            case AppState.Paused:
                SetBanner("Aktif işlem: Seslendirme duraklatıldı", "#B45309");
                SetStatus("Seslendirme duraklatıldı. Devam etmek için \"Devam Et\" düğmesine basın.");
                break;
            case AppState.Listening:
                SetBanner("Aktif işlem: Mikrofon dinleniyor (Speech-to-Text) – konuşabilirsiniz", "#B91C1C");
                SetStatus("Dinleniyor…");
                break;
            default:
                SetBanner("Aktif işlem: Yok – hazır", "#475569");
                break;
        }

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var idle = _state == AppState.Idle;
        var speaking = _state is AppState.Speaking or AppState.Paused;
        var listening = _state == AppState.Listening;

        _btnSpeak.Enabled = _ttsAvailable && idle;
        _btnPause.Enabled = _ttsAvailable && speaking;
        _btnPause.Text = _state == AppState.Paused ? "Devam Et" : "Duraklat";
        _btnStop.Enabled = _ttsAvailable && speaking;
        _btnClearTts.Enabled = _ttsAvailable;
        _cmbVoice.Enabled = _ttsAvailable && idle;
        _trackRate.Enabled = _ttsAvailable && idle;
        _trackVolume.Enabled = _ttsAvailable && idle;
        _rtbTts.ReadOnly = speaking;

        _btnListen.Enabled = _sttAvailable && idle;
        _btnStopListen.Enabled = _sttAvailable && listening;
        _cmbRecognizer.Enabled = _sttAvailable && idle;
        _btnSave.Enabled = _rtbStt.TextLength > 0;
    }

    private void SetBanner(string text, string htmlColor)
    {
        _banner.Text = text;
        _banner.BackColor = ColorTranslator.FromHtml(htmlColor);
    }

    private void SetStatus(string text) => _statusLabel.Text = text;

    private void ShowError(string message)
    {
        SetStatus(message);
        MessageBox.Show(this, message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void ShowWarning(string message)
    {
        MessageBox.Show(this, message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    /// <summary>Arka plan iş parçacığında gelen olayları arayüz iş parçacığına taşır.</summary>
    private void UiInvoke(Action action)
    {
        if (IsDisposed || Disposing)
        {
            return;
        }

        if (!InvokeRequired)
        {
            action();
            return;
        }

        try
        {
            BeginInvoke(action);
        }
        catch (ObjectDisposedException)
        {
            // Form kapanırken gelen geç olaylar yoksayılır.
        }
        catch (InvalidOperationException)
        {
            // Pencere tutamacı henüz yok veya yok edildi.
        }
    }
}
