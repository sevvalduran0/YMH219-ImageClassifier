namespace ImageClassifier.Models;

/// <summary>Eğitim verisindeki tek bir satır: görüntü dosyasının yolu ve ait olduğu sınıf (etiket).</summary>
public class ImageData
{
    public string ImagePath { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;
}
