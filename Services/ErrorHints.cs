using System.Net;

namespace ImageClassifier.Services;

/// <summary>Yaygın hata nedenlerini tanıyıp kullanıcıya kısa bir ipucu üretir.</summary>
internal static class ErrorHints
{
    public static string For(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is DllNotFoundException or BadImageFormatException)
            {
                return " İpucu: TensorFlow yerel kütüphanesi yüklenemedi; uygulama Windows x64 üzerinde çalıştırılmalıdır.";
            }

            if (current is HttpRequestException or WebException)
            {
                return " İpucu: Önceden eğitilmiş model internetten indirilemedi; internet bağlantınızı kontrol edin.";
            }
        }

        return string.Empty;
    }
}
