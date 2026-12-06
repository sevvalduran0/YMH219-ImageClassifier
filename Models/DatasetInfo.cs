namespace ImageClassifier.Models;

/// <summary>Taranan veri setinin özeti: kullanılacak görüntüler, sınıf başına görüntü sayısı ve atlanan dosyalar.</summary>
public sealed class DatasetInfo
{
    public DatasetInfo(List<ImageData> images, SortedDictionary<string, int> classCounts, int skippedCount)
    {
        Images = images;
        ClassCounts = classCounts;
        SkippedCount = skippedCount;
    }

    public IReadOnlyList<ImageData> Images { get; }

    public IReadOnlyDictionary<string, int> ClassCounts { get; }

    /// <summary>Bozuk ya da okunamayan olduğu için atlanan görüntü sayısı.</summary>
    public int SkippedCount { get; }
}
