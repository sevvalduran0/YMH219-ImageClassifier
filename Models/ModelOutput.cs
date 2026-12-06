using Microsoft.ML.Data;

namespace ImageClassifier.Models;

/// <summary>Modelin ürettiği çıktı: tahmin edilen sınıf ve her sınıf için skor.</summary>
public class ModelOutput
{
    [ColumnName("PredictedLabel")]
    public string PredictedLabel { get; set; } = string.Empty;

    [ColumnName("Score")]
    public float[] Score { get; set; } = Array.Empty<float>();
}
