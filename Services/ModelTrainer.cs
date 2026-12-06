using System.Diagnostics;
using ImageClassifier.Models;
using Microsoft.ML;
using Microsoft.ML.Vision;

namespace ImageClassifier.Services;

/// <summary>
/// ML.NET ile görüntü sınıflandırma modeli eğitir (transfer öğrenme: önceden eğitilmiş MobileNetV2
/// ağının üzerine kendi sınıflarımız için son katman eğitilir) ve modeli dosyaya kaydeder.
/// </summary>
public sealed class ModelTrainer
{
    private const int RandomSeed = 1;
    private const int MaxEpochs = 50;
    private const int BatchSize = 10;
    private const float LearningRate = 0.01f;

    // Veri hattındaki sütun adları
    private const string ImagePathColumn = "ImagePath";   // ImageData.ImagePath
    private const string LabelColumn = "Label";           // ImageData.Label (metin)
    private const string LabelKeyColumn = "LabelAsKey";   // etiketin sayısal (key) karşılığı
    private const string ImageColumn = "Image";           // görüntünün ham baytları
    private const string PredictedLabelColumn = "PredictedLabel";

    public TrainingResult Train(string datasetFolder, string modelPath, IProgress<string>? progress = null)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            // 1) Veri setini tara ve doğrula
            progress?.Report("Veri seti taranıyor ve görüntüler doğrulanıyor...");
            DatasetInfo dataset = DatasetLoader.Load(datasetFolder);

            string classSummary = string.Join(", ", dataset.ClassCounts.Select(pair => $"{pair.Key} ({pair.Value})"));
            progress?.Report($"{dataset.Images.Count} görüntü, {dataset.ClassCounts.Count} sınıf bulundu: {classSummary}");
            if (dataset.SkippedCount > 0)
            {
                progress?.Report($"Uyarı: {dataset.SkippedCount} bozuk/okunamayan görüntü atlandı.");
            }

            // 2) Veriyi ML.NET'e yükle ve karıştır
            var mlContext = new MLContext(seed: RandomSeed);
            IDataView rawData = mlContext.Data.LoadFromEnumerable(dataset.Images);
            IDataView shuffledData = mlContext.Data.ShuffleRows(rawData, seed: RandomSeed);

            // 3) Ön işleme: etiket metnini sayıya çevir ve görüntü dosyalarını ham bayt olarak oku.
            //    ML.NET sınıfları ilk göründükleri sırayla numaralandırır. Numaralamanın alfabetik olması için
            //    eşleme, etikete göre sıralı veriyle öğrenilir; sonra aynı eşleme karıştırılmış veriye uygulanır.
            //    Böylece skor dizisindeki sıra, kaydedilen sınıf listesiyle (alfabetik) her zaman aynı olur.
            IDataView sortedData = mlContext.Data.LoadFromEnumerable(
                dataset.Images.OrderBy(image => image.Label, StringComparer.Ordinal).ToList());

            var preprocessingPipeline = mlContext.Transforms.Conversion
                .MapValueToKey(outputColumnName: LabelKeyColumn, inputColumnName: LabelColumn)
                .Append(mlContext.Transforms.LoadRawImageBytes(
                    outputColumnName: ImageColumn,
                    imageFolder: datasetFolder,
                    inputColumnName: ImagePathColumn));

            var preprocessor = preprocessingPipeline.Fit(sortedData);
            IDataView preprocessedData = preprocessor.Transform(shuffledData);

            // 4) Eğitim (%70) / doğrulama (%15) / test (%15) olarak böl
            var firstSplit = mlContext.Data.TrainTestSplit(preprocessedData, testFraction: 0.3, seed: RandomSeed);
            var secondSplit = mlContext.Data.TrainTestSplit(firstSplit.TestSet, testFraction: 0.5, seed: RandomSeed);
            IDataView trainSet = firstSplit.TrainSet;
            IDataView validationSet = secondSplit.TrainSet;
            IDataView testSet = secondSplit.TestSet;

            int trainCount = CountRows(mlContext, trainSet);
            int validationCount = CountRows(mlContext, validationSet);
            int testCount = CountRows(mlContext, testSet);
            progress?.Report($"Veri bölündü: eğitim {trainCount}, doğrulama {validationCount}, test {testCount}.");

            // 5) Eğitici ayarları
            int bottleneckLogCounter = 0;
            var options = new ImageClassificationTrainer.Options
            {
                FeatureColumnName = ImageColumn,
                LabelColumnName = LabelKeyColumn,
                ValidationSet = validationSet,
                Arch = ImageClassificationTrainer.Architecture.MobilenetV2,
                Epoch = MaxEpochs,
                BatchSize = BatchSize,
                LearningRate = LearningRate,
                TestOnTrainSet = false,
                // Her eğitimde önbelleği yeniden üret: farklı bir veri setiyle eski önbellek karışmasın
                ReuseTrainSetBottleneckCachedValues = false,
                ReuseValidationSetBottleneckCachedValues = false,
                WorkspacePath = EnsureWorkspace(),
                MetricsCallback = metrics =>
                {
                    string text = metrics.ToString() ?? string.Empty;

                    // "Bottleneck" satırları görüntü başına gelir; günlüğü boğmamak için seyreltilir
                    if (text.Contains("Bottleneck", StringComparison.OrdinalIgnoreCase))
                    {
                        bottleneckLogCounter++;
                        if (bottleneckLogCounter % 25 != 1)
                        {
                            return;
                        }
                    }

                    progress?.Report(text);
                }
            };

            // 6) Eğitim hattı: sınıflandırıcı + tahmin edilen etiketi tekrar metne çevir
            var trainingPipeline = mlContext.MulticlassClassification.Trainers
                .ImageClassification(options)
                .Append(mlContext.Transforms.Conversion.MapKeyToValue(PredictedLabelColumn));

            progress?.Report("Eğitim başlıyor (ilk çalıştırmada önceden eğitilmiş model internetten indirilir, birkaç dakika sürebilir)...");
            ITransformer trainedModel = trainingPipeline.Fit(trainSet);

            // 7) Test kümesinde doğruluğu ölç
            progress?.Report("Test kümesi üzerinde doğruluk ölçülüyor...");
            double accuracy = MeasureAccuracy(mlContext, trainedModel, testSet, out int evaluated);
            progress?.Report(evaluated > 0
                ? $"Test doğruluğu: %{accuracy * 100:F1} ({evaluated} görüntü)"
                : "Test kümesi boş olduğu için doğruluk ölçülemedi.");

            // 8) Modeli ve sınıf listesini kaydet
            string? modelDirectory = Path.GetDirectoryName(modelPath);
            if (!string.IsNullOrEmpty(modelDirectory))
            {
                Directory.CreateDirectory(modelDirectory);
            }

            mlContext.Model.Save(trainedModel, trainSet.Schema, modelPath);
            File.WriteAllLines(AppPaths.ClassNamesFileFor(modelPath), dataset.ClassCounts.Keys);
            progress?.Report($"Model kaydedildi: {modelPath}");

            stopwatch.Stop();
            return new TrainingResult(
                dataset.ClassCounts,
                dataset.SkippedCount,
                trainCount,
                validationCount,
                testCount,
                evaluated > 0 ? accuracy : double.NaN,
                stopwatch.Elapsed,
                modelPath);
        }
        catch (ClassifierException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ClassifierException($"Model eğitimi başarısız oldu: {ex.Message}{ErrorHints.For(ex)}", ex);
        }
    }

    private static int CountRows(MLContext mlContext, IDataView data)
    {
        // Yalnızca ImagePath ve Label sütunları okunur; görüntü baytları bu sırada yüklenmez.
        return mlContext.Data.CreateEnumerable<ImageData>(data, reuseRowObject: true).Count();
    }

    private static double MeasureAccuracy(MLContext mlContext, ITransformer model, IDataView testSet, out int total)
    {
        IDataView predictions = model.Transform(testSet);
        int correct = 0;
        total = 0;

        foreach (EvaluationRow row in mlContext.Data.CreateEnumerable<EvaluationRow>(predictions, reuseRowObject: false))
        {
            total++;
            if (string.Equals(row.Label, row.PredictedLabel, StringComparison.Ordinal))
            {
                correct++;
            }
        }

        return total == 0 ? 0 : (double)correct / total;
    }

    private static string EnsureWorkspace()
    {
        string[] candidates =
        {
            AppPaths.WorkspaceDirectory,
            Path.Combine(Path.GetTempPath(), "YMH219-ImageClassifier-workspace")
        };

        foreach (string candidate in candidates)
        {
            try
            {
                Directory.CreateDirectory(candidate);
                return candidate;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // sıradaki adayı dene
            }
        }

        throw new ClassifierException("TensorFlow çalışma klasörü oluşturulamadı (yazma izni yok).");
    }
}
