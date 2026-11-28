# YMH219-SpeechApp

Nesne Tabanlı Programlama (YMH 219) – Speech-to-Text ve Text-to-Speech uygulaması.


Windows Forms (C# / .NET 10) ile geliştirilmiş, **metni sesli okuyan (Text-to-Speech)** ve **mikrofondan alınan konuşmayı metne çeviren (Speech-to-Text)** çift yönlü bir masaüstü uygulamasıdır.

## Kullanılan Teknolojiler

| Teknoloji | Açıklama |
|---|---|
| C# / .NET 10 (`net10.0-windows`) | Dil ve çalışma zamanı |
| Windows Forms | Masaüstü arayüz |
| `System.Speech` 9.0.0 (NuGet) | Windows SAPI tabanlı konuşma sentezi (`SpeechSynthesizer`) ve konuşma tanıma (`SpeechRecognitionEngine`, `DictationGrammar`) |

## Kurulum ve Çalıştırma

Gereksinimler: **Windows 10/11**, **.NET 10 SDK** ve (isteğe bağlı) Visual Studio 2026. Konuşma tanıma için bir mikrofon, seslendirme için bir hoparlör/kulaklık gerekir.

**Visual Studio ile:** `YMH219-SpeechApp.sln` dosyasını açın ve `F5`'e basın (NuGet paketleri otomatik yüklenir).

**Komut satırı ile:**

```powershell
git clone https://github.com/<kullanici-adi>/YMH219-SpeechApp.git
cd YMH219-SpeechApp
dotnet run
```

### Windows ayarları
- Mikrofon izni: **Ayarlar → Gizlilik ve güvenlik → Mikrofon → "Masaüstü uygulamalarının mikrofonunuza erişmesine izin ver"** açık olmalıdır.
- Konuşma tanıma dili: Uygulama bilgisayarda kurulu tanıma dillerini listeler. Türkçe için **Ayarlar → Zaman ve dil → Dil ve bölge → Türkçe → Dil seçenekleri** bölümünden Türkçe'yi ve konuşma desteğini ekleyin. Hiç dil yoksa uygulama bunu bildirir.
- Seslendirme için de bilgisayarda yüklü sesler listelenir (Türkçe metin için Türkçe bir ses gerekir).

## Temel Özellikler

**Text-to-Speech**
- Metin kutusundaki metni seçilen sesle okuma; okunan kelime metin üzerinde vurgulanır.
- **Başlat**, **Duraklat / Devam Et**, **Durdur** ve **Temizle** işlevleri.
- Ses seçimi, konuşma hızı (−10…10) ve ses düzeyi ayarı.

**Speech-to-Text**
- Tanıma dili seçimi, **Dinlemeyi Başlat / Durdur**.
- Mikrofondan alınan konuşma metin alanına aktarılır; canlı mikrofon düzeyi ve geçici (hypothesis) sonuç gösterilir.
- Tanınan her cümle **zaman damgası ve güven değeriyle** listelenir.
- Dönüştürülen metni **.txt dosyasına kaydetme** ve **Temizle**.

**Genel**
- Üstteki renkli şerit hangi işlemin aktif olduğunu gösterir (Yok / Seslendiriliyor / Duraklatıldı / Dinleniyor).
- Aynı anda tek işlem çalışır (mikrofon hoparlör sesini yakalamasın diye).
- Mikrofon yok, izin yok, tanıma dili kurulu değil, ses cihazı yok gibi durumlar uygulama kapanmadan anlaşılır hata mesajıyla bildirilir.

## Proje Yapısı

```
SpeechApp.csproj
Program.cs                      Giriş noktası
MainForm.cs                     Arayüz ve olay yönetimi
Services/
  TextToSpeechService.cs        SpeechSynthesizer sarmalayıcısı (arayüzden bağımsız)
  SpeechToTextService.cs        SpeechRecognitionEngine sarmalayıcısı (arayüzden bağımsız)
  SpeechServiceException.cs     Kullanıcıya gösterilebilir hata türü
```

Servis sınıfları arayüzden bağımsızdır; olaylar arka plan iş parçacığında gelir ve `MainForm` içinde `BeginInvoke` ile arayüz iş parçacığına aktarılır.

## Ekran Görüntüleri

<img width="2212" height="1498" alt="Ekran Resmi 2026-11-28 22 18 21" src="https://github.com/user-attachments/assets/8334e921-231b-4bf2-8edd-49343fd92a3e" />


<img width="2212" height="1491" alt="Ekran Resmi 2026-11-28 22 10 12" src="https://github.com/user-attachments/assets/1ed0d3d5-d720-42ec-8d69-f9d60abd3e3d" />


## Bilinen Sınırlamalar / Geliştirme Notları

- Uygulama yalnızca **Windows**'ta çalışır (Windows SAPI'ye bağlıdır).
- `System.Speech` yalnızca bilgisayara kurulu SAPI sesleri ve tanıma dilleriyle çalışır; Türkçe için ilgili dil paketi kurulu olmalıdır.
- Tanıma doğruluğu mikrofon kalitesine ve ortam gürültüsüne bağlıdır.
- Olası geliştirmeler: tanınan metni seslendirme, noktalama komutları, farklı dosya biçimlerine kaydetme.

## Öğrenci Bilgileri

**Öğrenci:** Sıla Ağgül  
**Öğrenci No:** 250541020  
**Ders:** Nesne Tabanlı Programlama (YMH 219)
