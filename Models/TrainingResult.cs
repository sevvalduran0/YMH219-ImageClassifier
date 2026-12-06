namespace ImageClassifier.Models;

/// <summary>Eğitim bittiğinde arayüze dönen özet bilgiler.</summary>
public sealed record TrainingResult(
    IReadOnlyDictionary<string, int> ClassCounts,
    int SkippedImages,
    int TrainCount,
    int ValidationCount,
    int TestCount,
    double TestAccuracy,
    TimeSpan Duration,
    string ModelPath);
