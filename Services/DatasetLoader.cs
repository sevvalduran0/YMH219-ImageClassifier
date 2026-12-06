using System.Drawing;
using ImageClassifier.Models;

namespace ImageClassifier.Services;

/// <summary>
/// Veri seti klasörünü okur. Beklenen yapı: ana klasörün her alt klasörü bir sınıftır
/// ve görüntüleri içerir (örn. Dataset\kediler\1.jpg, Dataset\kopekler\1.jpg).
/// </summary>
public static class DatasetLoader
{
    /// <summary>Eğitim/doğrulama/test ayrımı yapılabilmesi için her sınıfta bulunması gereken en az görüntü sayısı.</summary>
    public const int MinImagesPerClass = 10;

    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".bmp" };

    public static DatasetInfo Load(string datasetFolder)
    {
        if (string.IsNullOrWhiteSpace(datasetFolder) || !Directory.Exists(datasetFolder))
        {
            throw new ClassifierException($"Veri seti klasörü bulunamadı: {datasetFolder}");
        }

        var images = new List<ImageData>();
        var classCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int skipped = 0;

        string[] classFolders = Directory.GetDirectories(datasetFolder);
        foreach (string classFolder in classFolders)
        {
            string label = Path.GetFileName(classFolder);
            int count = 0;

            foreach (string file in Directory.EnumerateFiles(classFolder))
            {
                if (!SupportedExtensions.Contains(Path.GetExtension(file)))
                {
                    continue;
                }

                if (!IsReadableImage(file))
                {
                    skipped++;
                    continue;
                }

                images.Add(new ImageData { ImagePath = file, Label = label });
                count++;
            }

            if (count > 0)
            {
                classCounts[label] = count;
            }
        }

        Validate(datasetFolder, classCounts);
        return new DatasetInfo(images, classCounts, skipped);
    }

    private static void Validate(string datasetFolder, SortedDictionary<string, int> classCounts)
    {
        if (classCounts.Count < 2)
        {
            throw new ClassifierException(
                $"Eğitim için en az iki sınıf (alt klasör) gerekir; bulunan sınıf sayısı: {classCounts.Count}. " +
                $"Seçilen klasör: {datasetFolder}. Her alt klasör bir sınıfı temsil etmeli ve JPG/PNG/BMP görüntüler içermelidir.");
        }

        var tooSmall = classCounts
            .Where(pair => pair.Value < MinImagesPerClass)
            .Select(pair => $"{pair.Key} ({pair.Value})")
            .ToList();

        if (tooSmall.Count > 0)
        {
            throw new ClassifierException(
                $"Her sınıfta en az {MinImagesPerClass} görüntü olmalı. Yetersiz sınıflar: {string.Join(", ", tooSmall)}.");
        }
    }

    /// <summary>Bozuk dosyaların eğitimi yarıda kesmemesi için görüntünün gerçekten açılabildiğini denetler.</summary>
    private static bool IsReadableImage(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            using Image image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return image.Width > 0 && image.Height > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
