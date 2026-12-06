# YMH219-ImageClassifier — ML.NET ile Görüntü Sınıflandırma

Nesne Tabanlı Programlama (YMH 219) ek uygulama ödevi. ML.NET kullanılarak, seçilen bir görüntünün hangi kategoriye
ait olduğunu tahmin eden bir **Windows Forms** uygulamasıdır. Model, uygulamanın içinden **kodla** (ML.NET API) eğitilir;
eğitilen model dosyaya kaydedilir ve tahminler bu modelden alınır.

## Kullanılan Teknolojiler / NuGet Paketleri

| Teknoloji / Paket | Sürüm | Kullanım amacı |
|---|---|---|
| C# / .NET (Windows Forms) | net8.0-windows | Uygulama ve arayüz |
| `Microsoft.ML` | 3.0.1 | ML.NET çekirdeği (veri hattı, model kaydetme/yükleme, tahmin motoru) |
| `Microsoft.ML.ImageAnalytics` | 3.0.1 | Görüntü dosyalarını ham bayt olarak okuma |
| `Microsoft.ML.Vision` | 3.0.1 | `ImageClassificationTrainer` ile görüntü sınıflandırma (transfer öğrenme, MobileNetV2) |
| `SciSharp.TensorFlow.Redist` | 2.16.0 | `Microsoft.ML.Vision`'ın ihtiyaç duyduğu TensorFlow yerel kütüphanesi (Windows x64, CPU) |

## Temel Özellikler

- Etiketli görüntü klasöründen (her alt klasör bir sınıf) model eğitimi; eğitim / doğrulama / test (%70 / %15 / %15) ayrımı ve test doğruluğunun gösterilmesi
- Eğitilen modelin `Model/model.zip` dosyasına kaydedilmesi, uygulama açılışında otomatik yüklenmesi; isteğe bağlı olarak başka bir model dosyasının yüklenebilmesi
- Kullanıcının bir görüntü seçmesi; görüntünün `PictureBox` içinde gösterilmesi
- Tahmin edilen kategorinin ve **güven skorunun (olasılık)** arayüzde gösterilmesi
- **İsteğe bağlı geliştirmeler:** üç veya daha fazla sınıf desteği (sınıf sayısı veri setinden otomatik belirlenir) ve tüm sınıfların olasılıklarının listelenmesi
- Hata yönetimi: bulunamayan / bozuk görüntü, bulunamayan veya yüklenemeyen model, uygunsuz veri seti (2'den az sınıf, sınıf başına 10'dan az görüntü), bozuk görüntülerin eğitimde atlanması, eğitim sırasında oluşan hatalar

## Veri Seti ve Eğitim Ortamı

> **DOLDURULACAK:** Aşağıdaki bilgileri kendi eğitiminize göre güncelleyin.

- **Veri seti:** ... (adı / kaynağı / bağlantısı)
- **Kategori (sınıf) sayısı ve adları:** ...
- **Sınıf başına görüntü sayısı:** ...
- **Ağ mimarisi:** MobileNetV2 (önceden eğitilmiş, transfer öğrenme)
- **Eğitim ortamı:** CPU (GPU kullanılmadı) — işlemci: ..., RAM: ..., işletim sistemi: Windows ...
- **Eğitim süresi:** ... dakika
- **Test doğruluğu:** %...

Veri seti depoya eklenmemiştir (`.gitignore` ile dışarıda bırakılmıştır).

## Kurulum ve Çalıştırma Adımları

**Gereksinimler:** Windows 10/11 (x64), Visual Studio 2022 (".NET masaüstü geliştirme" iş yükü) ve .NET 8 SDK, internet bağlantısı (NuGet paketleri ve ilk eğitimde önceden eğitilmiş ağın indirilmesi için).

1. Depoyu klonlayın: `git clone https://github.com/sevvalduran0/YMH219-ImageClassifier.git`
2. `ImageClassifier.csproj` dosyasını Visual Studio ile açın (NuGet paketleri otomatik geri yüklenir).
3. `F5` ile çalıştırın. Depodaki `Model/model.zip` uygulama açılırken otomatik yüklenir.
4. **Görüntü Seç ve Tahmin Et** düğmesiyle bir görüntü seçin; tahmin edilen sınıf ve güven skoru sağ tarafta görünür.

**Modeli kendi veri setinizle yeniden eğitmek için:**

1. Veri setini şu yapıda hazırlayın (klasör adları sınıf adı olur; her sınıfta en az 10, tercihen 50+ görüntü):

   ```
   Dataset/
   ├─ sinif1/   resim1.jpg, resim2.jpg, ...
   ├─ sinif2/   ...
   └─ sinif3/   ...
   ```
2. **Veri Seti Seç ve Modeli Eğit** düğmesine basıp `Dataset` klasörünü seçin. İlk çalıştırmada MobileNetV2 ağı internetten indirilir.
3. Eğitim bitince model `Model/model.zip` olarak kaydedilir ve hemen kullanıma hazır olur.

**Mac/Linux'ta yalnızca derleme denemesi:** `dotnet build` (proje dosyasında `EnableWindowsTargeting` açıktır). Uygulama yalnızca Windows'ta çalışır.

## Proje Yapısı

| Dosya / Klasör | Görevi |
|---|---|
| `MainForm.cs` | Arayüz (kodla oluşturulur) ve olay işleyicileri; iş mantığını `Services` sınıflarına yaptırır |
| `Services/DatasetLoader.cs` | Veri seti klasörünü okur, sınıfları ve görüntüleri doğrular |
| `Services/ModelTrainer.cs` | ML.NET veri hattı + `ImageClassificationTrainer` ile eğitim, test doğruluğu ölçümü, model kaydı |
| `Services/ImageClassifierService.cs` | Modeli yükler ve `PredictionEngine` ile tahmin üretir |
| `Services/ClassifierException.cs`, `ErrorHints.cs` | Kullanıcıya gösterilecek hata mesajları |
| `Models/` | Veri sınıfları: `ImageData`, `ModelInput`, `ModelOutput`, sonuç kayıtları |
| `AppPaths.cs` | Model ve çalışma klasörü yolları |
| `Model/` | Eğitilmiş model (`model.zip`) ve sınıf listesi (`model.classes.txt`) |

**Akış (özet):** `DatasetLoader` klasörü tarar → görüntüler karıştırılıp eğitim/doğrulama/test olarak bölünür →
etiketler sayıya çevrilir, görüntüler bayt olarak okunur → `ImageClassificationTrainer` (MobileNetV2) son katmanı eğitir →
model `model.zip` olarak kaydedilir → tahminde seçilen görüntünün baytları modele verilir, çıkan skorlar olasılığa çevrilip
en yüksek olasılıklı sınıf ve güven skoru gösterilir.

## Ekran Görüntüleri

<img width="1032" height="691" alt="ek7-2" src="https://github.com/user-attachments/assets/a5a74163-8b50-4228-b5af-054816ac90fc" />
<img width="1031" height="691" alt="ek7" src="https://github.com/user-attachments/assets/85a54ce5-e0ee-4c83-94a5-77e83789902f" />



## Bilinen Sınırlamalar / Geliştirme Notları

- Uygulama yalnızca Windows x64'te çalışır (TensorFlow yerel kütüphanesi nedeniyle); Mac üzerinde yalnızca derlenebilir.
- Desteklenen görüntü biçimleri: JPG, PNG, BMP. Çok küçük veri setlerinde doğruluk düşük/oynak olabilir (test kümesi birkaç görüntüden oluşur).
- Eğitim sırasında iptal düğmesi yoktur; eğitim bitene kadar arayüz düğmeleri devre dışıdır.
- İlk eğitimde önceden eğitilmiş ağın indirilmesi için internet gerekir.
- Geliştirme fikirleri: bir klasördeki tüm görüntüleri toplu tahmin etme ve sonuçları dosyaya kaydetme.

## Öğrenci Bilgileri

- **Ad Soyad:** Şevval Duran
- **Öğrenci No:** 240541088
- **Ders:** Nesne Tabanlı Programlama (YMH 219)
