<div align="center">

# EVA Kontrol

**Wraith EVA kablosuz kulaklık için eksik olan kontrol programı.**
Ekolayzır, yapay zekâ gürültü engellemeli mikrofon ayarları, tuş atama, pil, sanal 7.1 ve daha fazlası,
tek bir küçük Windows uygulamasında.

[English](README.md) · **Türkçe**

![EVA Kontrol: durum sayfası](docs/screenshots/tr-home.png)

</div>

> **Resmî değildir.** EVA Kontrol bir topluluk projesidir; Wraith tarafından yapılmamış, onaylanmamış ve
> desteklenmemektedir. "Wraith" ve "EVA" adları yalnızca hangi kulaklıkla çalıştığını belirtmek için kullanılır.

## Neden

Wraith EVA'nın resmî bir yazılımı yok. EVA Kontrol bu boşluğu, kulaklığın kendisine dokunmadan doldurur:
**kulaklığa ya da dongle'a hiçbir komut gönderilmez**. Her şey Windows tarafında olur; bu yüzden kulaklığına
zarar veremez, kaldırdığında da Windows tam olarak eski hâline döner.

## Özellikler

| | |
|---|---|
| **Durum** | Bağlantı modu (2.4G / Bluetooth / USB-C) kulaklığın LED rengiyle; pil, geçmiş ve kalan süre (pil Bluetooth'ta bildirilir); mod değiştirince Windows ses cihazını otomatik değiştirme. |
| **Ekolayzır** | Canlı eğri üzerinde sürüklenen 10 bant; bas / orta / tiz, sol-sağ denge, seviye. Hazır profiller (Oyun, Müzik, Müzik enerjik, FPS ayak sesleri, Film, Bas, Konuşma, Düz) ve sınırsız kendi profilin, içe / dışa aktarma, her yerde "varsayılana döndür". Bozulmaya karşı otomatik koruma. |
| **Mikrofon** | Ses yükseltme, uğultu kesme, kalınlık, netlik (stüdyo tarzı), parlaklık, arka plan sesi kapısı, **yapay zekâ gürültü engelleme (RNNoise)**, anlaşılır hazır ayarlar, kaydet-dinle testi, canlı seviye göstergesi. **Discord** ve tüm uygulamalarda çalışır (Discord'un ses modu dahil). |
| **Cızırtı koruması** | Kulaklıkta ve mikrofonda gecikmesiz sınırlayıcı: yükseltmeler asla bozulmaz. |
| **Sessize alma** | Tek tıkla (ya da bir kulaklık tuşuyla) mikrofon her uygulamada kapanır; istersen Discord'un sessiz simgesi de açılır. Mikrofon **kulaklığın kendisinden** kapatıldığında da gösterir. |
| **Tuşlar** | Kulaklığın her tuşuna yeni görev ver ya da kapat: tek, çift, üç kez basış ve basılı tutma (aşağıda). |
| **Akıllı özellikler** | Ses sınırı (kulak koruma), oyun / sohbet dengesi, oyuna göre ekolayzır profili, sanal 7.1 surround (Windows Sonic / Dolby Atmos) ve surround test sesi. |
| **Uygulama** | Türkçe ve İngilizce, pil ve sessiz durumunu gösteren tepsi simgesi, Windows ile başlatma, koyu modern pencere. Pencere açıkken yaklaşık 80 MB, tepsideyken yaklaşık 6 MB bellek. |

<table>
<tr>
<td><img src="docs/screenshots/tr-eq.png" alt="Ekolayzır"></td>
<td><img src="docs/screenshots/tr-mic.png" alt="Mikrofon"></td>
</tr>
<tr>
<td><img src="docs/screenshots/tr-features.png" alt="Akıllı özellikler"></td>
<td><img src="docs/screenshots/tr-buttons.png" alt="Tuşlar"></td>
</tr>
</table>

## İndirme ve kurulum

En yeni dosyaları [**Releases**](../../releases) sayfasından indir:

| Dosya | Kimin için |
|---|---|
| `EVAControl-x.y.z-Setup.exe` | **Çoğu kişi için.** Uygulamayı ve ses modülünü kurar, Başlat menüsüne ekler; Windows Ayarlar → Uygulamalar'dan temizce kaldırılır. |
| `EVAControl-x.y.z-Portable-win-x64.zip` | Kurulumsuz: aç ve çalıştır. Ekolayzır / mikrofon işleme istediğinde ses modülünü uygulamadaki Ayarlar'dan kur. |
| `SHA256SUMS.txt` | İndirilen dosyaları doğrulamak için sağlama değerleri. |

**Gereksinimler:** Windows 10 (1809 veya daha yeni) ya da Windows 11, 64 bit. Microsoft Edge WebView2 (Windows 11'de
ve güncel Windows 10'da zaten var). Başka bir şey gerekmez: .NET programın içinde.

**"Windows bilgisayarınızı korudu" uyarısı mı?** Program kod imzalı değil (ücretsiz bir proje için imza sertifikası
pahalı), bu yüzden SmartScreen ilk seferde uyarabilir. **Ek bilgi → Yine de çalıştır**'a tıkla. Dosyayı
`SHA256SUMS.txt` ile doğrulayabilir ya da bu kaynak koddan kendin derleyebilirsin.

Kurulumda Windows bir kez yönetici izni ister: ses modülünü Windows'un ses motoruna eklemek için gerekir.
Ses hizmeti yeniden başlarken ses kısa bir süre kesilir.

## Nasıl çalışır (ve neden güvenli)

* **Ses modülü.** Ekolayzır, mikrofon işleme, gürültü engelleme ve sınırlayıcı, Windows'un kendi ses motoruna
  yalnızca EVA cihazları için yüklenen küçük bir ses işleme modülünde (`EvaApo.dll`) çalışır. Bu yüzden Discord'un
  ses modunda da çalışır ve **gecikme eklemez** (isteğe bağlı yapay zekâ gürültü engelleme yalnızca mikrofona
  10 ms ekler).
* **Yedek.** Kurulum, herhangi bir Windows ses ayarını değiştirmeden önce özgün değeri yedekler. Kaldırma
  (ya da `eva-engine-setup.ps1 -Action uninstall`) hepsini geri yükler.
* **Kulaklığa karşı salt okunur.** Tuşlar kulaklığın standart medya tuşu kanalından okunur; ona hiçbir şey yazılmaz.
  Kulaklığın üreticiye özel kanalı hiç kullanılmaz.
* **Gizli.** Hesap yok, telemetri yok, reklam yok. EVA Kontrol kendiliğinden internete bağlanmaz (pencere, Windows'un yerleşik WebView2 bileşenini kullanır; onu Microsoft günceller). Ayarların `%APPDATA%\EVAControl`,
  ses modülününkiler `C:\ProgramData\EVAControl` klasöründe durur. Canlı mikrofon göstergesi ve kaydet-dinle testi
  sesini asla saklamaz ya da göndermez.

## Tuşlar: neler değiştirilebilir

EVA'da 5 yönlü bir kontrol var: orta tuş ve yukarı / aşağı / sol / sağ.

| Tuş | Tek | Çift | Üç kez | Basılı tutma |
|---|:-:|:-:|:-:|:-:|
| Orta | ✅ | ✅ (yavaş) | ✅ (yavaş) | – |
| Yukarı / Aşağı | ✅ | ✅ | ✅ | ✅ |
| Sol / Sağ | ✅ | ✅ | ✅ | – |

Atanabilen görevler: normal işi, hiçbir şey, oynat / duraklat, sonraki, önceki, ses ±, mikrofonu kapat (Discord dahil),
kulaklık sesini kapat, ekolayzırı aç / kapat, sonraki ses profili, EVA Kontrol'ü aç.

Bazı hareketler **kulaklığın içinde** işlenir ve bilgisayara hiç ulaşmaz; bu yüzden hiçbir program onları değiştiremez:
orta tuşa hızlı çift basış (kulaklığın kendi mikrofon kapatması), 3× sesli asistan, 5× Bluetooth bağlantısını kesme,
orta tuşu basılı tutma (dil / güç), sol / sağı 2 sn basılı tutma (oyun-müzik modu / 2.4G-Bluetooth). Aynı nedenle
orta tuştaki çift ve üç kez basışlar *yavaş* basışlardır (arada yarım saniye). Tuş atama 2.4G ve USB-C'de çalışır;
Bluetooth modunda tuşlar Windows'a başka yoldan gelir.

## Bağlantılar

| | 2.4G dongle | USB-C kablo | Bluetooth |
|---|:-:|:-:|:-:|
| Ses cihazını otomatik değiştirme | ✅ | ✅ | ✅ |
| Ekolayzır, oyuna göre EQ, mikrofon işleme, sınırlayıcı, yapay zekâ gürültü engelleme | ✅ | ✅ | henüz yok |
| Tuş atama | ✅ | ✅ | – |
| Pil seviyesi | son bilinen | son bilinen | ✅ canlı |
| Sessize alma, oyun / sohbet dengesi, sanal 7.1 | ✅ | ✅ | ✅ |

## Sorun giderme

* **Ekolayzır / mikrofon ayarları etki etmiyor:** *Ayarlar*'ı aç. "Ses modülü" *Kurulu* değilse **Kur** ya da **Onar**'a
  bas (örneğin USB-C kabloyu ilk kez kullandığında). Ayrıntılar `C:\ProgramData\EVAControl\setup.log` dosyasına yazılır.
* **Equalizer APO kurulu:** ses modülü onun üstüne kurulmaz. Equalizer APO'yu kaldır, bilgisayarı yeniden başlat,
  sonra Kur'a bas.
* **Discord'da:** Gürültü Engelleme'yi *Yok* yap ve Otomatik Kazanç Kontrolü'nü kapat; EVA Kontrol ikisini de zaten yapıyor.
* **Sanal 7.1 aynı geliyor:** surround yalnızca surround olan sesi değiştirir. Oyunun ses ayarından 7.1 / surround seç
  ve *Test sesini etrafımda dolaştır*'ı dene. Müzik ve Discord stereo olduğu için değişmez.

## Kendin derle

EVA Kontrol bir Windows programıdır: çekirdeği (ses işleme modülü, cihaz değiştirme, tuşlar, Windows Sonic)
işletim sisteminin yalnızca Windows'ta olan parçalarına dayanır; bu yüzden **Linux ya da macOS sürümü yoktur**.
Kaynak kodun tamamı burada ve herkes Windows'ta derleyebilir:

1. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), *C++ ile masaüstü geliştirme* seçili
   [Visual Studio 2022 Build Tools](https://visualstudio.microsoft.com/downloads/) (Windows SDK dahil) ve
   kurulum EXE'si için [Inno Setup 6](https://jrsoftware.org/isinfo.php) kur.
2. Bu klasörde PowerShell'de:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1            # ya da sonuna -SkipInstaller ekle
   ```
3. Sonuçlar `dist\` klasöründe. Derleme bilgisayarına hiçbir şey kurmaz ya da değiştirmez. Ses modülünün 41 çevrimdışı
   testi derleme sırasında hiçbir ses cihazına dokunmadan çalışır.

```
app/         program (C#, .NET 8, Windows Forms + WebView2)
ui/          pencere (HTML / CSS / JS); tanıtım için ui/index.html'i tarayıcıda aç
engine/      ses modülü (C++ ses işleme nesnesi), çevrimdışı testleri, RNNoise
installer/   ses modülü kurulum betiği (kur / kaldır / onar) ve Inno Setup betiği
tools/       simge ve kulaklık görseli üreticileri, kaynak görsel
docs/        ekran görüntüleri
```

## Lisans

[MIT](LICENSE) © EVA Control contributors. Üçüncü taraf bileşenler (RNNoise, WebView2 SDK, .NET, Geist yazı tipi)
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasında listelenmiştir.
