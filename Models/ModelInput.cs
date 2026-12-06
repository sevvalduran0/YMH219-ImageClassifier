namespace ImageClassifier.Models;

/// <summary>Eğitilmiş modele verilen girdi: görüntü dosyasının ham (JPG/PNG/BMP) baytları.</summary>
public class ModelInput
{
    // Sütun adı, eğitimdeki "Image" sütunuyla aynı olmak zorundadır.
    public byte[] Image { get; set; } = Array.Empty<byte>();
}
