namespace ImageClassifier;

/// <summary>Uygulamanın kullandığı klasör ve dosya yollarını tek yerde toplar.</summary>
public static class AppPaths
{
    private const string ProjectFileName = "ImageClassifier.csproj";

    /// <summary>
    /// Model klasörü. Uygulama Visual Studio'dan (bin\Debug\... içinden) çalışırken üst klasörlerde
    /// proje dosyası aranır; bulunursa model deponun "Model" klasörüne yazılır/okunur ve böylece
    /// eğitilen model doğrudan GitHub'a eklenebilir. Bulunamazsa exe'nin yanındaki "Model" klasörü kullanılır.
    /// </summary>
    public static string ModelDirectory { get; } = ResolveModelDirectory();

    public static string DefaultModelFile => Path.Combine(ModelDirectory, "model.zip");

    /// <summary>Model dosyasının yanına yazılan sınıf adları listesi (model.zip -> model.classes.txt).</summary>
    public static string ClassNamesFileFor(string modelPath) => Path.ChangeExtension(modelPath, ".classes.txt");

    /// <summary>
    /// TensorFlow'un önceden eğitilmiş modeli ve ara dosyaları sakladığı klasör.
    /// Kullanıcı adında Türkçe karakter olabileceği için kullanıcı profili yerine ProgramData (ASCII yol) tercih edilir.
    /// </summary>
    public static string WorkspaceDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "YMH219-ImageClassifier",
            "workspace");

    private static string ResolveModelDirectory()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, ProjectFileName)))
            {
                return Path.Combine(directory.FullName, "Model");
            }

            directory = directory.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "Model");
    }
}
