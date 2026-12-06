namespace ImageClassifier.Models;

/// <summary>Test kümesinde gerçek etiket ile tahmin edilen etiketi karşılaştırmak için kullanılır.</summary>
public class EvaluationRow
{
    public string Label { get; set; } = string.Empty;

    public string PredictedLabel { get; set; } = string.Empty;
}
