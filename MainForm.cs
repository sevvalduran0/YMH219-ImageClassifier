using System.Drawing;
using System.Windows.Forms;
using ImageClassifier.Models;
using ImageClassifier.Services;

namespace ImageClassifier;

/// <summary>
/// Ana pencere. Arayüz tasarım ekranı yerine kodla oluşturulur (BuildUi), böylece Mac'te de derlenebilir.
/// İş mantığı (eğitim, tahmin) Services klasöründeki sınıflardadır; bu sınıf yalnızca arayüzü yönetir.
/// </summary>
public sealed class MainForm : Form
{
    private readonly ImageClassifierService _classifier = new();
    private readonly ModelTrainer _trainer = new();
    private bool _isBusy;

    private Button _btnTrain = null!;
    private Button _btnLoadModel = null!;
    private Button _btnPredict = null!;
    private PictureBox _pictureBox = null!;
    private Label _lblPrediction = null!;
    private Label _lblConfidence = null!;
    private ProgressBar _barConfidence = null!;
    private ListBox _lstScores = null!;
    private TextBox _txtLog = null!;
    private ToolStripStatusLabel _statusLabel = null!;
    private ToolStripProgressBar _busyBar = null!;

    public MainForm()
    {
        BuildUi();
        ResetResult();
    }

    // ---------------------------------------------------------------- Arayüzün oluşturulması

    private void BuildUi()
    {
        Text = "ML.NET Görüntü Sınıflandırıcı";
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1040, 660);
        MinimumSize = new Size(900, 600);

        // Üst düğmeler
        _btnTrain = CreateButton("1) Veri Seti Seç ve Modeli Eğit", 250, OnTrainClicked);
        _btnLoadModel = CreateButton("Model Yükle (.zip)", 160, OnLoadModelClicked);
        _btnPredict = CreateButton("2) Görüntü Seç ve Tahmin Et", 230, OnPredictClicked);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        toolbar.Controls.Add(_btnTrain);
        toolbar.Controls.Add(_btnLoadModel);
        toolbar.Controls.Add(_btnPredict);

        // Sol: seçilen görüntü
        _pictureBox = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.WhiteSmoke
        };
        var pictureGroup = new GroupBox { Text = "Seçilen Görüntü", Dock = DockStyle.Fill, Padding = new Padding(8) };
        pictureGroup.Controls.Add(_pictureBox);

        // Sağ üst: tahmin sonucu
        _lblPrediction = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _lblConfidence = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _barConfidence = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100 };
        var scoresCaption = new Label
        {
            Text = "Tüm sınıfların olasılıkları:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        };
        _lstScores = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            Font = new Font("Consolas", 10f)
        };

        var resultLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        resultLayout.Controls.Add(_lblPrediction, 0, 0);
        resultLayout.Controls.Add(_lblConfidence, 0, 1);
        resultLayout.Controls.Add(_barConfidence, 0, 2);
        resultLayout.Controls.Add(scoresCaption, 0, 3);
        resultLayout.Controls.Add(_lstScores, 0, 4);

        var resultGroup = new GroupBox { Text = "Tahmin Sonucu", Dock = DockStyle.Fill, Padding = new Padding(8) };
        resultGroup.Controls.Add(resultLayout);

        // Sağ alt: işlem kaydı
        _txtLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9f),
            MaxLength = int.MaxValue
        };
        var logGroup = new GroupBox { Text = "İşlem Kaydı", Dock = DockStyle.Fill, Padding = new Padding(8) };
        logGroup.Controls.Add(_txtLog);

        var rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightLayout.Controls.Add(resultGroup, 0, 0);
        rightLayout.Controls.Add(logGroup, 0, 1);

        // Gövde: sol görüntü, sağ sonuç + kayıt
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(pictureGroup, 0, 0);
        body.Controls.Add(rightLayout, 1, 0);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(body, 0, 1);

        // Alt durum çubuğu
        _statusLabel = new ToolStripStatusLabel("Hazır") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _busyBar = new ToolStripProgressBar { Style = ProgressBarStyle.Marquee, Visible = false, Width = 140 };
        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_statusLabel);
        statusStrip.Items.Add(_busyBar);

        // Dock sırası: önce Fill olan, sonra Bottom olan eklenir
        Controls.Add(root);
        Controls.Add(statusStrip);
    }

    private static Button CreateButton(string text, int width, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            Margin = new Padding(0, 0, 10, 0)
        };
        button.Click += onClick;
        return button;
    }

    // ---------------------------------------------------------------- Form olayları

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);

        string modelPath = AppPaths.DefaultModelFile;
        if (File.Exists(modelPath))
        {
            await LoadModelAsync(modelPath);
        }
        else
        {
            AppendLog("Kayıtlı model bulunamadı. '1) Veri Seti Seç ve Modeli Eğit' ile model oluşturun " +
                      "ya da 'Model Yükle' ile hazır bir model seçin.");
            SetBusy(false, "Model yok");
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_isBusy && e.CloseReason == CloseReason.UserClosing)
        {
            DialogResult answer = MessageBox.Show(this,
                "Bir işlem sürüyor. Yine de kapatmak istiyor musunuz?",
                "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes)
            {
                Environment.Exit(0);
            }
            else
            {
                e.Cancel = true;
            }
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _classifier.Dispose();
            _pictureBox?.Image?.Dispose();
        }

        base.Dispose(disposing);
    }

    // ---------------------------------------------------------------- Düğme işleyicileri

    private async void OnTrainClicked(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Veri seti klasörünü seçin. Her alt klasör bir sınıftır (örn. kediler\\, kopekler\\).",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string datasetFolder = dialog.SelectedPath;
        string modelPath = AppPaths.DefaultModelFile;

        if (File.Exists(modelPath))
        {
            DialogResult answer = MessageBox.Show(this,
                "Kayıtlı bir model zaten var. Yeni eğitim bunun üzerine yazacak. Devam edilsin mi?",
                "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
            {
                return;
            }
        }

        SetBusy(true, "Model eğitiliyor... (birkaç dakika sürebilir)");
        AppendLog($"Eğitim başlatıldı. Veri seti: {datasetFolder}");

        // Progress<T>, arka plan iş parçacığından gelen mesajları arayüz iş parçacığına taşır
        var progress = new Progress<string>(AppendLog);

        try
        {
            TrainingResult result = await Task.Run(() =>
            {
                TrainingResult trained = _trainer.Train(datasetFolder, modelPath, progress);
                _classifier.LoadModel(modelPath);
                return trained;
            });

            ResetResult();
            AppendLog($"Eğitim tamamlandı ({result.Duration.TotalMinutes:F1} dk). Model yüklendi.");
            ShowInfo(BuildTrainingSummary(result));
        }
        catch (ClassifierException ex)
        {
            AppendLog("HATA: " + ex.Message);
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            AppendLog("BEKLENMEYEN HATA: " + ex.Message);
            ShowError("Beklenmeyen bir hata oluştu: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnLoadModelClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "ML.NET model dosyasını seçin",
            Filter = "ML.NET modeli (*.zip)|*.zip|Tüm dosyalar (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await LoadModelAsync(dialog.FileName);
    }

    private async void OnPredictClicked(object? sender, EventArgs e)
    {
        if (!_classifier.IsModelLoaded)
        {
            ShowWarning("Henüz bir model yok. Önce '1) Veri Seti Seç ve Modeli Eğit' ile model oluşturun " +
                        "ya da 'Model Yükle' ile hazır bir model seçin.");
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Sınıflandırılacak görüntüyü seçin",
            Filter = "Görüntü dosyaları (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|Tüm dosyalar (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string imagePath = dialog.FileName;
        ResetResult();

        // Önce görüntüyü göster; açılamayan/bozuk dosya burada yakalanır
        if (!TryShowImage(imagePath))
        {
            return;
        }

        SetBusy(true, "Tahmin yapılıyor...");
        try
        {
            PredictionResult result = await Task.Run(() => _classifier.Predict(imagePath));
            ShowResult(result);
            AppendLog($"{Path.GetFileName(imagePath)} -> {result.Label} ({result.Confidence:P1})");
        }
        catch (ClassifierException ex)
        {
            AppendLog("HATA: " + ex.Message);
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            AppendLog("BEKLENMEYEN HATA: " + ex.Message);
            ShowError("Beklenmeyen bir hata oluştu: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------------------------------------------------------------- Yardımcı metotlar

    private async Task LoadModelAsync(string modelPath)
    {
        SetBusy(true, "Model yükleniyor...");
        try
        {
            await Task.Run(() => _classifier.LoadModel(modelPath));

            AppendLog($"Model yüklendi: {modelPath}");
            if (_classifier.ClassNames.Count > 0)
            {
                AppendLog("Sınıflar: " + string.Join(", ", _classifier.ClassNames));
            }
        }
        catch (ClassifierException ex)
        {
            AppendLog("HATA: " + ex.Message);
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            AppendLog("BEKLENMEYEN HATA: " + ex.Message);
            ShowError("Beklenmeyen bir hata oluştu: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Görüntüyü PictureBox'a yükler. Dosyayı kilitlememek için bellekteki bir kopya kullanılır.</summary>
    private bool TryShowImage(string imagePath)
    {
        try
        {
            using FileStream stream = File.OpenRead(imagePath);
            using Image original = Image.FromStream(stream);
            var copy = new Bitmap(original);

            Image? previous = _pictureBox.Image;
            _pictureBox.Image = copy;
            previous?.Dispose();
            return true;
        }
        catch (FileNotFoundException)
        {
            ShowError($"Görüntü dosyası bulunamadı: {imagePath}");
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException)
        {
            // GDI+ geçersiz görüntü verisinde bu iki istisnadan birini fırlatır
            ShowError("Seçilen dosya geçerli bir görüntü değil (JPG, PNG veya BMP seçin).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError($"Görüntü dosyası açılamadı: {ex.Message}");
        }

        return false;
    }

    private void ShowResult(PredictionResult result)
    {
        _lblPrediction.Text = $"Tahmin: {result.Label}";
        _lblConfidence.Text = $"Güven skoru: {result.Confidence:P1}   ({result.Duration.TotalMilliseconds:F0} ms)";
        _barConfidence.Value = Math.Clamp((int)Math.Round(result.Confidence * 100.0), 0, 100);

        _lstScores.Items.Clear();
        if (result.Scores.Count == 0)
        {
            _lstScores.Items.Add("(Sınıf bazlı olasılıklar alınamadı)");
        }
        else
        {
            foreach (ClassScore score in result.Scores)
            {
                _lstScores.Items.Add($"{score.ClassName}: {score.Probability:P1}");
            }
        }
    }

    private void ResetResult()
    {
        _lblPrediction.Text = "Tahmin: -";
        _lblConfidence.Text = "Güven skoru: -";
        _barConfidence.Value = 0;
        _lstScores.Items.Clear();
    }

    private static string BuildTrainingSummary(TrainingResult result)
    {
        string accuracy = result.TestCount > 0 && !double.IsNaN(result.TestAccuracy)
            ? $"%{result.TestAccuracy * 100:F1} ({result.TestCount} test görüntüsü)"
            : "ölçülemedi (test kümesi boş)";

        string classes = string.Join(", ", result.ClassCounts.Select(pair => $"{pair.Key} ({pair.Value})"));

        string summary =
            $"Eğitim tamamlandı.\n\n" +
            $"Sınıflar: {classes}\n" +
            $"Eğitim / doğrulama / test: {result.TrainCount} / {result.ValidationCount} / {result.TestCount}\n" +
            $"Test doğruluğu: {accuracy}\n" +
            $"Süre: {result.Duration.TotalMinutes:F1} dakika\n" +
            $"Model: {result.ModelPath}";

        if (result.SkippedImages > 0)
        {
            summary += $"\n\n{result.SkippedImages} bozuk görüntü atlandı.";
        }

        return summary;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _isBusy = busy;
        _btnTrain.Enabled = !busy;
        _btnLoadModel.Enabled = !busy;
        _btnPredict.Enabled = !busy;
        _busyBar.Visible = busy;
        UseWaitCursor = busy;
        _statusLabel.Text = status ?? (_classifier.IsModelLoaded ? "Model hazır" : "Model yok");
    }

    private void AppendLog(string message)
    {
        _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private void ShowInfo(string message) =>
        MessageBox.Show(this, message, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void ShowWarning(string message) =>
        MessageBox.Show(this, message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
