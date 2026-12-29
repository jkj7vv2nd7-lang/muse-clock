using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// 日本語の設定画面（時計とは別のウィンドウ）。
/// 変更はその場で時計に反映され、自動で保存される。
/// この画面を閉じても時計は動き続ける。
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly MainWindow _owner;
    private bool _loading = true;
    private readonly DispatcherTimer _applyTimer;

    /// <summary>撮影用：内容を指定量スクロールする。</summary>
    public void ScrollForShot(double y)
    {
        var scroller = this.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scroller is not null)
            scroller.Offset = new Avalonia.Vector(scroller.Offset.X, y);
    }

    public SettingsWindow(MainWindow owner)
    {
        InitializeComponent();
        _owner = owner;

        // スライダーの連続変更は、少し待ってからまとめて保存する
        _applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _applyTimer.Tick += (_, _) =>
        {
            _applyTimer.Stop();
            _owner.ApplyAllFromSettings();
        };

        ModeCombo.ItemsSource = new[] { "アナログ＋デジタル", "アナログのみ", "デジタルのみ" };
        LayerCombo.ItemsSource = new[] { "最前面", "通常", "最下層", "壁紙側（デスクトップ層）" };
        SizeCombo.ItemsSource = new[] { "小（240）", "中（320）", "大（420）" };
        VoiceCombo.ItemsSource = ChimeVoices.All.Select(v => v.Name).ToArray();
        ChimeIntervalCombo.ItemsSource = new[] { "15分ごと", "30分ごと（正時と30分）", "1時間ごと（正時のみ）" };
        AutoStartCheck.Content = $"{PlatformIntegration.OsName}起動時に自動起動";
        if (!PlatformIntegration.ClickThroughSupported)
        {
            ClickThroughCheck.IsEnabled = false;
            ClickThroughNote.Text = "クリック透過はこのOS（Waylandなど）では使えません。";
        }
        var version = typeof(SettingsWindow).Assembly.GetName().Version;
        VersionText.Text = $"MUSE Clock v{version?.ToString(3) ?? "1.1.0"}（{PlatformIntegration.OsName}版）";
        BgKindCombo.ItemsSource = new[] { "標準の背景" }
            .Concat(BackgroundPatterns.All.Select(p => p.Name))
            .Concat(new[] { "自分の画像" }).ToArray();

        LoadStates();
        WireEvents();
        _loading = false;
    }

    private AppSettings S => _owner.Settings;

    /// <summary>メニュー側で変わった設定を、この画面の表示にも反映する。</summary>
    public void RefreshStates()
    {
        if (_loading)
            return;
        LoadStates();
    }

    /// <summary>いまの設定を各部品の表示に移す。</summary>
    private void LoadStates()
    {
        _loading = true;
        ModeCombo.SelectedIndex = S.Mode switch
        {
            DisplayMode.AnalogOnly => 1,
            DisplayMode.DigitalOnly => 2,
            _ => 0,
        };
        LayerCombo.SelectedIndex = S.LayerValue switch
        {
            LayerMode.Normal => 1,
            LayerMode.Bottom => 2,
            LayerMode.Desktop => 3,
            _ => 0,
        };
        SizeCombo.SelectedIndex = S.Size switch { <= 280 => 0, >= 380 => 2, _ => 1 };
        OpacitySlider.Value = S.OpacityPercent;
        OpacityText.Text = $"{S.OpacityPercent}％";
        ClickThroughCheck.IsChecked = S.ClickThrough;
        CharacterCheck.IsChecked = S.ShowCharacter;
        RotationCheck.IsChecked = S.ChimeRotation;
        SoundCheck.IsChecked = S.ChimeSound;
        SpeechCheck.IsChecked = S.SpeechEnabled;
        SpeechVolumeSlider.Value = S.SpeechVolume;
        SpeechVolumeText.Text = $"{S.SpeechVolume}";
        AutoStartCheck.IsChecked = S.AutoStart;
        ChimeIntervalCombo.SelectedIndex = S.ChimeIntervalMinutes switch { 15 => 0, 60 => 2, _ => 1 };
        VoiceCombo.SelectedIndex = Math.Max(0, ChimeVoices.All.ToList().FindIndex(v => v.Id == S.ChimeVoiceId));
        RefreshTexts();
        _loading = false;
    }

    /// <summary>パスや状態の表示文を更新する。</summary>
    private void RefreshTexts()
    {
        LayerStatusText.Text = $"現在の表示：{_owner.CurrentLayerStatus}";
        PositionText.Text = $"いまの位置：{_owner.Position.X}, {_owner.Position.Y}";
        BgKindCombo.SelectedIndex = S.BackgroundSourceValue switch
        {
            BackgroundSource.Pattern => 1 + Math.Max(0, BackgroundPatterns.All.ToList().FindIndex(p => p.Id == S.BackgroundPatternId)),
            BackgroundSource.Custom => BackgroundPatterns.All.Count + 1,
            _ => 0,
        };
        RefreshBg();
        SoundCommonText.Text = SoundLabel(S.ChimeSoundPath);
        SoundHourText.Text = SoundLabel(S.ChimeSoundPathHour);
        SoundHalfText.Text = SoundLabel(S.ChimeSoundPathHalf);
    }

    private static string SoundLabel(string? path)
        => path is null ? "標準の音（ミュー）" : $"自分の音：{Path.GetFileName(path)}";

    /// <summary>背景の状態表示を更新する。</summary>
    private void RefreshBg()
    {
        BgText.Text = S.BackgroundSourceValue switch
        {
            BackgroundSource.Pattern => $"同梱のパターン：{BackgroundPatterns.NameOf(S.BackgroundPatternId)}",
            BackgroundSource.Custom => S.BackgroundImagePath is { } bg
                ? $"自分の画像：{Path.GetFileName(bg)}"
                : "自分の画像：まだ選ばれていません",
            _ => "標準の背景です",
        };
    }

    /// <summary>変更を時計へ反映する（読み込み中は何もしない）。</summary>
    private void Apply()
    {
        if (_loading)
            return;
        _owner.ApplyAllFromSettings();
        RefreshTexts();
    }

    /// <summary>スライダー用の遅延反映。</summary>
    private void ApplySoon()
    {
        if (_loading)
            return;
        _applyTimer.Stop();
        _applyTimer.Start();
    }

    private void WireEvents()
    {
        ModeCombo.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            S.DisplayMode = ModeCombo.SelectedIndex switch
            {
                1 => nameof(DisplayMode.AnalogOnly),
                2 => nameof(DisplayMode.DigitalOnly),
                _ => nameof(DisplayMode.AnalogDigital),
            };
            Apply();
        };
        LayerCombo.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            S.Layer = LayerCombo.SelectedIndex switch
            {
                1 => nameof(LayerMode.Normal),
                2 => nameof(LayerMode.Bottom),
                3 => nameof(LayerMode.Desktop),
                _ => nameof(LayerMode.Topmost),
            };
            Apply();
        };
        SizeCombo.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            S.Size = SizeCombo.SelectedIndex switch { 0 => 240.0, 2 => 420.0, _ => 320.0 };
            Apply();
        };
        CenterButton.Click += (_, _) =>
        {
            _owner.CenterWindow();
            RefreshTexts();
        };
        OpacitySlider.ValueChanged += (_, e) =>
        {
            S.OpacityPercent = (int)Math.Round(e.NewValue);
            OpacityText.Text = $"{S.OpacityPercent}％";
            ApplySoon();
        };
        ClickThroughCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.ClickThrough = ClickThroughCheck.IsChecked == true;
            Apply();
        };
        CharacterCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.ShowCharacter = CharacterCheck.IsChecked == true;
            Apply();
        };
        BgKindCombo.SelectionChanged += (_, _) =>
        {
            if (_loading || BgKindCombo.SelectedIndex < 0) return;
            int idx = BgKindCombo.SelectedIndex;
            if (idx == 0)
                S.BackgroundKind = nameof(BackgroundSource.Standard);
            else if (idx <= BackgroundPatterns.All.Count)
            {
                S.BackgroundKind = nameof(BackgroundSource.Pattern);
                S.BackgroundPatternId = BackgroundPatterns.All[idx - 1].Id;
            }
            else
                S.BackgroundKind = nameof(BackgroundSource.Custom);
            RefreshBg();
            Apply();
        };
        BgPickButton.Click += async (_, _) =>
        {
            if (await MainWindow.PickImageFile(this) is { } path)
            {
                S.BackgroundImagePath = path;
                S.BackgroundKind = nameof(BackgroundSource.Custom);
                _loading = true;
                BgKindCombo.SelectedIndex = BackgroundPatterns.All.Count + 1;
                _loading = false;
                RefreshBg();
                Apply();
            }
        };
        RotationCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.ChimeRotation = RotationCheck.IsChecked == true;
            Apply();
        };
        SoundCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.ChimeSound = SoundCheck.IsChecked == true;
            Apply();
        };

        VoiceCombo.SelectionChanged += (_, _) =>
        {
            if (_loading || VoiceCombo.SelectedIndex < 0) return;
            S.ChimeVoiceId = ChimeVoices.All[VoiceCombo.SelectedIndex].Id;
            Apply();
            _owner.PreviewVoice(S.ChimeVoiceId); // 選んだら試しに1回鳴らす
        };
        VoicePlayButton.Click += (_, _) => _owner.PreviewVoice(S.ChimeVoiceId);

        SoundCommonPick.Click += async (_, _) => await PickSound(p => S.ChimeSoundPath = p);
        SoundHourPick.Click += async (_, _) => await PickSound(p => S.ChimeSoundPathHour = p);
        SoundHalfPick.Click += async (_, _) => await PickSound(p => S.ChimeSoundPathHalf = p);
        SoundCommonReset.Click += (_, _) => { S.ChimeSoundPath = null; Apply(); };
        SoundHourReset.Click += (_, _) => { S.ChimeSoundPathHour = null; Apply(); };
        SoundHalfReset.Click += (_, _) => { S.ChimeSoundPathHalf = null; Apply(); };
        SoundCommonPlay.Click += (_, _) => _owner.PreviewSound(S.ChimeSoundPath);
        SoundHourPlay.Click += (_, _) => _owner.PreviewSound(S.ChimeSoundPathHour ?? S.ChimeSoundPath);
        SoundHalfPlay.Click += (_, _) => _owner.PreviewSound(S.ChimeSoundPathHalf ?? S.ChimeSoundPath);

        SpeechCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.SpeechEnabled = SpeechCheck.IsChecked == true;
            Apply();
        };
        SpeechVolumeSlider.ValueChanged += (_, e) =>
        {
            S.SpeechVolume = (int)Math.Round(e.NewValue);
            SpeechVolumeText.Text = $"{S.SpeechVolume}";
            ApplySoon();
        };
        SpeechTestButton.Click += (_, _) => _owner.PreviewSpeech();

        ChimeIntervalCombo.SelectionChanged += (_, _) =>
        {
            if (_loading || ChimeIntervalCombo.SelectedIndex < 0) return;
            S.ChimeIntervalMinutes = ChimeIntervalCombo.SelectedIndex switch { 0 => 15, 2 => 60, _ => 30 };
            Apply();
        };
        ExportButton.Click += async (_, _) => await ExportSettings();
        ImportButton.Click += async (_, _) => await ImportSettings();
        AutoStartCheck.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            S.AutoStart = AutoStartCheck.IsChecked == true;
            Apply();
        };
        OpenFolderButton.Click += (_, _) =>
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsStore.Default().FilePath);
                if (dir is not null)
                    PlatformIntegration.OpenFolder(dir);
            }
            catch
            {
                // 開けなくても何もしない
            }
        };
        bool resetArmed = false;
        ResetAllButton.Click += (_, _) =>
        {
            if (!resetArmed)
            {
                resetArmed = true;
                ResetAllButton.Content = "本当に戻しますか？もう一度押してください";
                return;
            }
            resetArmed = false;
            ResetAllButton.Content = "初期設定に戻す";
            _owner.ResetToDefaults();
            LoadStates();
        };
        CloseButton.Click += (_, _) => Close();
    }

    private async Task ExportSettings()
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "設定を書き出す",
                SuggestedFileName = "museclock-settings.json",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("JSON ファイル") { Patterns = new[] { "*.json" } },
                },
            });
            if (file?.Path is { IsAbsoluteUri: true } uri)
            {
                bool ok = SettingsStore.Default().ExportTo(uri.LocalPath, S);
                TransferText.Text = ok
                    ? $"書き出しました：{Path.GetFileName(uri.LocalPath)}"
                    : "書き出しに失敗しました。保存場所を変えてお試しください。";
            }
        }
        catch
        {
            TransferText.Text = "書き出しに失敗しました。";
        }
    }

    private async Task ImportSettings()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "設定を読み込む",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("JSON ファイル") { Patterns = new[] { "*.json" } },
                },
            });
            if (files.Count == 0 || files[0].Path is not { IsAbsoluteUri: true } uri)
                return;
            if (SettingsStore.TryImportFrom(uri.LocalPath, out var imported) && imported is not null)
            {
                _owner.ImportSettings(imported);
                LoadStates();
                TransferText.Text = $"読み込みました：{Path.GetFileName(uri.LocalPath)}";
            }
            else
            {
                TransferText.Text = "読み込めませんでした。MUSE Clockの設定ファイルかご確認ください（いまの設定は変わっていません）。";
            }
        }
        catch
        {
            TransferText.Text = "読み込みに失敗しました（いまの設定は変わっていません）。";
        }
    }

    private async Task PickSound(Action<string> set)
    {
        if (await MainWindow.PickWavFile(this) is { } path)
        {
            set(path);
            Apply();
            _owner.PreviewSound(path);
        }
    }
}
