# CHANGELOG i18n

## Sürüm: 1.0.0-i18n
## Tarih: 2026-03-30

### Eklenen Locale Dosyası
- `Localization/tr-TR.json`

### Eklenen Anahtarlar ve Türkçe Metinler

| Anahtar | Türkçe Metin |
|---|---|
| launcher.windowTitle | AO Kurulum Başlatıcı |
| launcher.title | AO Kurulum Başlatıcı |
| launcher.installerModeButton | Kurulum Modu |
| launcher.creatorModeButton | Kurulum Oluşturucu Modu |
| launcher.exitButton | Çıkış |
| app.packageReadError | Kurulum paketi açılırken gömülü içerik okunamadı. |
| app.reasonPrefix | Neden: |
| app.unknownError | Bilinmeyen hata |
| app.solutionHeader | Çözüm önerileri: |
| app.solution1 | - Dosyanın indirimi/kopyası bozuksa setup dosyasını yeniden oluşturun. |
| app.solution2 | - Setup dosyasını tek başına taşımak yerine aynı klasördeki gerekli dosyalarla birlikte kullanın. |
| app.solution3 | - Yönetici izniyle çalıştırmayı deneyin. |
| app.packageErrorTitle | AO Kurulum - Paket Hatası |
| creator.tab.packaging | Paketleme |
| creator.tab.designer | Arayüz Tasarımı |
| creator.tab.advanced | Gelişmiş Ayarlar |
| creator.subtab.window | Pencere |
| creator.subtab.component | Bileşen |
| creator.subtab.layers | Katmanlar |
| creator.subtab.align | Hizalama |
| creator.subtab.grid | Izgara ve Kılavuz |
| creator.subtab.crop | Kırpma |
| creator.subtab.json | JSON |
| creator.subtab.hints | İpuçları |
| creator.button.backLauncher | Başlatıcıya Dön |
| creator.button.preview | Kurulum Önizleme |
| creator.button.cancelBuild | İptal |
| creator.button.build | Paketi Oluştur |
| creator.tooltip.tab.packaging | Kaynak klasörleri, çıktı ve preflight ayarlarını yönetir. Kısayol: Yok. Yetkili olmayanlara sınırlı. |
| creator.tooltip.tab.designer | Kurulum ekranının yerleşim, katman ve hizalama ayarlarını düzenler. Kısayol: Yok. Dikkatle kaydedin. |
| creator.tooltip.tab.advanced | Metadata, imza, EULA, entegrasyon ve slayt ayarlarını yönetir. Kısayol: Yok. Sertifika bilgisi hassastır. |
| creator.tooltip.button.backLauncher | Başlatıcı ekranına döner. Kısayol: Yok. Kaydedilmemiş değişiklikleri önce profil olarak saklayın. |
| creator.tooltip.button.preview | Anlık kurulum görünümünü test eder. Kısayol: Yok. Kaydetmeden önce düzeni doğrulayın. |
| creator.tooltip.button.cancelBuild | Devam eden paket üretimini durdurur. Kısayol: Yok. Yarım kalan çıktı temizlenmelidir. |
| creator.tooltip.button.build | Seçili ayarlarla kurulum paketini üretir. Kısayol: Yok. Çıktı klasöründe yazma izni gerekir. |

## Sürüm: 1.0.1-i18n
## Tarih: 2026-03-30

### Güncellenen Türkçe Arayüz Metinleri
- `CreatorWindow.xaml` içinde kalan İngilizce etiket/metinler Türkçeleştirildi.
- `CreatorWindow.xaml.cs` içinde dosya filtresi, varsayılan adlar ve kullanıcıya gösterilen mesajlar Türkçeleştirildi.
- Çıktı kurulum dosyası varsayılan son eki `_Setup.exe` yerine `_Kurulum.exe` olarak güncellendi.

### Güncellenen Anahtar Metinleri (Anlam Düzeltmesi)

| Anahtar | Yeni Türkçe Metin |
|---|---|
| creator.tooltip.tab.packaging | Kaynak klasörleri, çıktı ve ön denetim ayarlarını yönetir. Kısayol: Yok. Yetkisi olmayanlara sınırlı. |
| creator.tooltip.tab.advanced | Üst veri, imza, lisans, entegrasyon ve slayt ayarlarını yönetir. Kısayol: Yok. Sertifika bilgisi hassastır. |

### Anahtar Dışı Metin Düzeltmeleri (Özet)
- Include/Exclude Pattern → Dahil Etme Deseni / Hariç Tutma Deseni
- Self-Contained → Bağımsız Çalışan
- Preflight → Ön denetim
- Width/Height/Left/Top → Genişlik/Yükseklik/Sol/Üst
- Company/Product/Description/Version/Publisher/Support URL → Şirket/Ürün/Açıklama/Sürüm/Yayımcı/Destek Adresi
- App Icon/Readme/SignTool/Timestamp → Uygulama Simgesi/Benioku/İmzalama Aracı/Zaman Damgası
