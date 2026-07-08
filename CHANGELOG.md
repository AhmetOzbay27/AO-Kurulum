# Changelog

## 2026-07-08

### Repo Hygiene and Version Tracking
- Git repository initialized at the workspace root so ignore rules can function.
- Build artifacts like `.dll`, `.exe`, `.deps.json`, and `.runtimeconfig.json` are now ignored at the root and nested project levels.
- `installer-config.json` now carries the tracked setup version under `Branding.Version`.
- `VERSIONING.md` was added as the source-of-truth guide for future agents.

## 2026-03-28

### Altyapı ve Kurulum Akışı
- Proje `net8.0-windows` hedefine taşındı ve SDK yapısı güncellendi.
- COM tabanlı `IWshRuntimeLibrary` bağımlılığı kaldırıldı.
- Kurulum akışı klasör/zip kaynaklarını destekleyecek şekilde güçlendirildi.
- Fallout 3 kurulum yolu otomatik tespit (registry, Steam, bilinen dizinler) eklendi.
- `Fallout3.exe` yoksa uyarı verip kuruluma devam etme davranışı eklendi.

### Setup Creator ve Launcher
- Uygulamaya launcher eklendi: Installer modu ve Creator modu.
- Install Creator eklendi: kaynak klasör seçimi, tema görseli/müzik seçimi, paket üretimi.
- Creator profili kaydet/yükle ve otomatik profil geri yükleme eklendi.
- Asenkron paketleme, ilerleme çubuğu, detay metni ve işlem günlüğü eklendi.
- Paket önizleme penceresi eklendi.

### Medya ve Tema
- Kurulum müziğinde `.wav` yanında `.mp3` desteği eklendi.
- Theme görseli ve müzik config üzerinden yönetilebilir hale getirildi.
- Arka plan crop modeli eklendi ve installer tarafında crop uygulaması eklendi.

### Tek EXE Çıktı
- Tek dosya setup üretimi eklendi: payload exe içine gömülüp çalışırken açılıyor.
- Runtime’da embedded package tespiti ve temp extract ile doğrudan kurulum akışı eklendi.

### Metadata, İkon ve İmzalama
- Creator’a EXE metadata alanları eklendi: Company, Product, Description, Version.
- RcEdit entegrasyonu eklendi (ikon ve version string yazımı).
- Signtool + PFX ile isteğe bağlı dijital imza adımı eklendi.
- İkon alanında `.png/.jpg/.bmp/.webp` seçildiğinde otomatik `.ico` üretimi eklendi.

### Görsel Düzenleyici (WYSIWYG)
- Creator arayüzü sekmeli yapıya taşındı: Paketleme, Görsel Düzenleyici, Metadata/İmza.
- Tasarım canvas’ında sürükle-bırak yerleşim düzenleme eklendi.
- Grid snap ve kılavuz çizgileri eklendi.
- Çoklu seçim (Ctrl) eklendi.
- Hizalama araçları eklendi: sola/sağa/üste/alta, yatay/dikey ortala.
- Dağıtım araçları eklendi: yatay/dikey distribute.
- 8 yönlü resize handle sistemi eklendi.
- Canvas üstünde fareyle crop alanı çizme eklendi.
- Pencere ölçüsü (yatay/dikey kurulum çerçevesi) arayüzden düzenlenebilir hale getirildi.

### Repo Düzeni
- `.gitignore` kuralları genişletildi (build/artifact/cache dosyaları).
- Geçici build/artifact klasör temizliği yapıldı.

### Son Güncellemeler
- Preview penceresinde `Cancel` artık tüm uygulamayı kapatmıyor, sadece preview kapanıyor.
- Preview için ayrı `✕` kapatma butonu eklendi.
- Görsel editöre toplu seçim, toplu ölçekleme ve pencere boyutu değişiminde orantılı büyütme/küçültme eklendi.
- Setup pencere ölçüsü (dikey/yatay) Creator’dan serbest ayarlanabilir hale getirildi.
- Splash screen ve slayt gösterimi ayarları Creator’a eklendi ve installer runtime’a entegre edildi.
- Metadata ikon alanında görsellerin (`png/jpg/bmp/webp`) otomatik `.ico` dönüştürülmesi güçlendirildi.
- Splash akışı güncellendi: splash ekranı kurulum arayüzünden önce gösteriliyor, kapanınca installer açılıyor.
- Slayt gösterimi kurulum arayüzünün arka plan katmanına alındı; arayüz bileşenleriyle çakışma engellendi.
- Slayt için görüntüleme modları eklendi: `Fullscreen` ve `CustomSize` (özel genişlik/yükseklik).
- Paketli EXE’nin açılmama senaryosu düzeltildi: payload footer okuma daha toleranslı hale getirildi.
- Paket oluşturma sırasında runtime bağımlılıkları (`.dll`, `.deps.json`, `.runtimeconfig.json`) çıktı klasörüne otomatik kopyalanıyor.
- Branding/ikon uygulama sırası düzenlendi: metadata ve ikon önce template kopyasına uygulanıp sonra paketleniyor.
- Proje adlandırmaları güncellendi: namespace `AOKurulum`, ürün adı `Ahmet Özbay Kurulum`, başlık `AO Kurulum`, assembly adı `AO`.
- Self-contained akışı güçlendirildi: Creator içinden `dotnet publish` ile `win-x64`, `PublishSingleFile`, `SelfContained` ve single-file sıkıştırma parametreleri zorunlu uygulanıyor.
- `AO Kurulum.csproj` release publish varsayılanları tek dosya self-contained üretime göre ayarlandı.
- Paketleyici kalite katmanı genişletildi: çıktı EXE varlık/boyut kontrolü ve self-contained kapalı modda runtime companion zorunluluğu log’lanarak doğrulanıyor.
- İkon pipeline güçlendirildi: kaynak görselden `.ico` üretimi sonrası dosya doğrulaması, EXE ikonunun kaynakla piksel-hash karşılaştırması ve başarısızlıkta anlaşılır hata üretimi eklendi.
- RcEdit bulunamadığında paketleme kesilmiyor; işlem günlüğüne anlaşılır fallback uyarısı yazılıyor.
- Runtime açılışında payload bulunamazsa setup sessiz kapanmak yerine neden/çözüm önerili hata penceresi gösteriyor.

### Release Build ve Paketleme Kullanımı
- Derleme: `dotnet build "AO Kurulum.sln" -c Release`
- Tek dosya publish doğrulama: `dotnet publish "AO Kurulum.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`
- Önerilen kullanım: Creator içinde `Tek Dosya (Self-Contained)` açık bırakıp `Paketi Oluştur` akışını kullanın.
- İmza/ikon için RcEdit veya SignTool eksikse paketleme durmaz, log ekranındaki uyarıları kontrol edin.
