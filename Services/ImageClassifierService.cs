using System.Diagnostics;
using ImageClassifier.Models;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace ImageClassifier.Services;

/// <summary>Eğitilmiş modeli dosyadan yükler ve verilen görüntü için sınıf tahmini üretir.</summary>
public sealed class ImageClassifierService : IDisposable
{
    private readonly MLContext _mlContext = new(seed: 1);
    private PredictionEngine<ModelInput, ModelOutput>? _engine;
    private string[] _classNames = Array.Empty<string>();

    public bool IsModelLoaded => _engine != null;

    public string? LoadedModelPath { get; private set; }

    /// <summary>Modelin bildiği sınıflar (skor dizisindeki sırayla). Okunamadıysa boştur.</summary>
    public IReadOnlyList<string> ClassNames => _classNames;

    public void LoadModel(string modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
        {
            throw new ClassifierException($"Model dosyası bulunamadı: {modelPath}");
        }

        try
        {
            ITransformer model = _mlContext.Model.Load(modelPath, out DataViewSchema _);
            PredictionEngine<ModelInput, ModelOutput> engine =
                _mlContext.Model.CreatePredictionEngine<ModelInput, ModelOutput>(model);

            // Yeni model başarıyla yüklendikten sonra eskisinin yerine geçer
            _engine?.Dispose();
            _engine = engine;
            _classNames = ReadClassNames(engine, modelPath);
            LoadedModelPath = modelPath;
        }
        catch (Exception ex) when (ex is not ClassifierException)
        {
            throw new ClassifierException(
                $"Model yüklenemedi; dosya bozuk ya da bu uygulamayla uyumsuz olabilir. Ayrıntı: {ex.Message}{ErrorHints.For(ex)}", ex);
        }
    }

    public PredictionResult Predict(string imagePath)
    {
        if (_engine == null)
        {
            throw new ClassifierException(
                "Henüz bir model yüklenmedi. Önce modeli eğitin ya da 'Model Yükle' ile hazır bir model seçin.");
        }

        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            throw new ClassifierException($"Görüntü dosyası bulunamadı: {imagePath}");
        }

        var stopwatch = Stopwatch.StartNew();

        byte[] imageBytes;
        try
        {
            imageBytes = File.ReadAllBytes(imagePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ClassifierException($"Görüntü dosyası okunamadı: {ex.Message}", ex);
        }

        ModelOutput output;
        try
        {
            output = _engine.Predict(new ModelInput { Image = imageBytes });
        }
        catch (Exception ex)
        {
            throw new ClassifierException(
                $"Görüntü sınıflandırılamadı (dosya geçerli bir JPG/PNG/BMP olmayabilir). Ayrıntı: {ex.Message}", ex);
        }

        if (output.Score == null || output.Score.Length == 0)
        {
            throw new ClassifierException("Modelden skor alınamadı; model görüntü sınıflandırma modeli olmayabilir.");
        }

        float[] probabilities = NormalizeToProbabilities(output.Score);
        int bestIndex = ArgMax(probabilities);
        string label = !string.IsNullOrEmpty(output.PredictedLabel)
            ? output.PredictedLabel
            : (bestIndex < _classNames.Length ? _classNames[bestIndex] : $"Sınıf {bestIndex + 1}");

        stopwatch.Stop();
        return new PredictionResult(
            label,
            probabilities[bestIndex],
            BuildScores(output.PredictedLabel, probabilities, bestIndex),
            stopwatch.Elapsed);
    }

    public void Dispose()
    {
        _engine?.Dispose();
        _engine = null;
    }

    /// <summary>
    /// Sınıf adlarını önce modelin "Score" sütunundaki SlotNames bilgisinden, olmazsa eğitimde yazılan
    /// .classes.txt dosyasından okur.
    /// </summary>
    private static string[] ReadClassNames(PredictionEngine<ModelInput, ModelOutput> engine, string modelPath)
    {
        try
        {
            DataViewSchema.Column? scoreColumn = engine.OutputSchema.GetColumnOrNull("Score");
            if (scoreColumn.HasValue)
            {
                var slotNames = default(VBuffer<ReadOnlyMemory<char>>);
                scoreColumn.Value.Annotations.GetValue("SlotNames", ref slotNames);
                string[] fromModel = slotNames.DenseValues().Select(name => name.ToString()).ToArray();
                if (fromModel.Length > 0)
                {
                    return fromModel;
                }
            }
        }
        catch (Exception)
        {
            // SlotNames bilgisi yoksa dosyadan okunacak
        }

        string namesFile = AppPaths.ClassNamesFileFor(modelPath);
        if (File.Exists(namesFile))
        {
            try
            {
                return File.ReadAllLines(namesFile)
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .Select(line => line.Trim())
                    .ToArray();
            }
            catch (IOException)
            {
                // okunamadıysa sınıf listesi gösterilmez
            }
        }

        return Array.Empty<string>();
    }

    /// <summary>Skorlar zaten olasılık (0-1, toplamı 1) ise aynen döner; değilse softmax uygular.</summary>
    private static float[] NormalizeToProbabilities(float[] scores)
    {
        bool alreadyProbabilities = scores.All(s => s >= 0f && s <= 1f) && Math.Abs(scores.Sum() - 1f) < 0.01f;
        if (alreadyProbabilities)
        {
            return scores;
        }

        float max = scores.Max();
        float[] exps = scores.Select(s => MathF.Exp(s - max)).ToArray();
        float sum = exps.Sum();
        return exps.Select(e => e / sum).ToArray();
    }

    private static int ArgMax(float[] values)
    {
        int best = 0;
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > values[best])
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// Tüm sınıfların olasılıklarını adlarıyla eşleştirir. Eşleşmenin doğruluğundan emin olunamazsa
    /// (sınıf sayısı uyuşmuyor ya da en yüksek skorun sınıfı modelin tahminiyle aynı değil) boş liste döner.
    /// </summary>
    private IReadOnlyList<ClassScore> BuildScores(string predictedLabel, float[] probabilities, int bestIndex)
    {
        if (_classNames.Length != probabilities.Length)
        {
            return Array.Empty<ClassScore>();
        }

        if (!string.Equals(_classNames[bestIndex], predictedLabel, StringComparison.Ordinal))
        {
            return Array.Empty<ClassScore>();
        }

        return _classNames
            .Select((name, index) => new ClassScore(name, probabilities[index]))
            .OrderByDescending(score => score.Probability)
            .ToList();
    }
}
