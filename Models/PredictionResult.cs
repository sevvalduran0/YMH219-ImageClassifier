namespace ImageClassifier.Models;

/// <summary>Bir sınıfın adı ve modelin o sınıf için verdiği olasılık (0-1 arası).</summary>
public readonly record struct ClassScore(string ClassName, float Probability);

/// <summary>Arayüzde gösterilecek tahmin sonucu.</summary>
/// <param name="Label">Tahmin edilen sınıf.</param>
/// <param name="Confidence">Tahmin edilen sınıfın olasılığı (güven skoru, 0-1).</param>
/// <param name="Scores">Tüm sınıfların olasılıkları (büyükten küçüğe). Sınıf adları okunamadıysa boştur.</param>
/// <param name="Duration">Tahminin süresi.</param>
public sealed record PredictionResult(
    string Label,
    float Confidence,
    IReadOnlyList<ClassScore> Scores,
    TimeSpan Duration);
