namespace ImageClassifier.Services;

/// <summary>
/// Uygulamanın beklediği hataları (dosya yok, model yok, veri seti uygunsuz vb.) arayüze
/// kullanıcıya gösterilebilir bir mesajla taşıyan özel istisna sınıfı.
/// </summary>
public class ClassifierException : Exception
{
    public ClassifierException(string message) : base(message)
    {
    }

    public ClassifierException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
