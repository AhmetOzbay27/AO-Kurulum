# AO Kurulum Arayüz Navigasyon Analizi ve Sadeleştirme Planı

## 1) Mevcut Yapı Analizi

### Üst Düzey Sekmeler
- Paketleme
- Görsel Düzenleyici
- Metadata / İmza

### Görsel Düzenleyici Alt Sekmeleri
- Pencere
- Bileşen
- Katmanlar
- Hizalama
- Izgara & Kılavuz
- Kırpma
- JSON
- İpuçları

### İşlevsel Olarak Birbirine Yakın Düğme Grupları
- Dosya/klasör seçimi: Oyun, Belgeler, Arka Plan, Müzik, Çıktı, EULA, Readme, Icon, App Icon, RcEdit, 7z, SignTool, PFX
- Düzen yönetimi: Uygula, Sıfırla, Geri Al, İleri Al
- Katman yönetimi: Üste Al, Alta Al, Kilidi Aç/Kapat, Gizle/Göster
- Hizalama: Sola/Sağa/Üste/Alta, Yatay/Dikey Ortala, Yatay/Dikey Dağıt
- Ölçek: Seçimi Ölçekle, Tümü Ölçekle
- Slayt yönetimi: Resim Ekle, Temizle
- Üretim akışı: Önizleme, İptal, Paket Oluştur

## 2) Sadeleştirilmiş Navigasyon Tasarımı

### Hedef
- Sekme sayısını azaltmadan bilgi yükünü azaltmak
- Benzer işlevleri aynı zihinsel modelde toplamak
- Kritik üretim düğmelerini sabit ve görünür tutmak

### Uygulanan Basitleştirme
- Üst sekme adları sadeleştirildi:
  - Görsel Düzenleyici → Arayüz Tasarımı
  - Metadata / İmza → Gelişmiş Ayarlar
- Bu adlandırma, kullanıcıya “nerede ne var?” bilgisini daha hızlı verir.

### Önerilen Nihai Yapı (Kademeli Geçiş)
- Kurulum Paketi
  - Kaynaklar, Çıktı, Profil, Filtre, Preflight
- Arayüz Tasarımı
  - Yerleşim, Katman, Hizalama, Izgara, Kırpma
- Gelişmiş
  - Metadata, İmza, EULA, Entegrasyon, Splash/Slayt

## 3) Göz Kararı İskelet Çizim

```text
AO Kurulum Oluşturucu
├─ Kurulum Paketi
│  ├─ Kaynaklar (oyun/belge/arka plan/müzik)
│  ├─ Çıktı ve Sıkıştırma
│  ├─ Profil ve Filtre
│  └─ Preflight + Durum + Günlük
├─ Arayüz Tasarımı
│  ├─ Tuval (arka plan + bileşen kutuları)
│  ├─ Yerleşim (pencere/bileşen)
│  ├─ Katmanlar ve Hizalama
│  └─ Izgara/Kırpma/JSON
└─ Gelişmiş Ayarlar
   ├─ EXE Metadata
   ├─ İmza
   ├─ UI ve EULA
   ├─ Sistem Entegrasyonu
   └─ Splash/Slayt
```

## 4) İşlev Matrisi

| Bölüm | Birleşen İşlevler | Kullanıcı Kazanımı |
|---|---|---|
| Kurulum Paketi | Kaynak seçimi + çıktı + profil + preflight | Tek akışta paket hazırlama |
| Arayüz Tasarımı | Bileşen konumu + katman + hizalama + kırpma | Tasarım sırasında bağlam kaybı azalır |
| Gelişmiş Ayarlar | Metadata + imza + EULA + entegrasyon + slayt | Teknik ayarları tek yerde yönetme |
| Alt Komut Satırı | Önizleme + İptal + Oluştur | Üretim komutlarına sürekli erişim |

## 5) UX Koruma Kriterleri
- Mevcut kontrol adları ve event akışı korunur.
- Üretim düğmeleri görünür kalır.
- Kritik teknik alanlar (imza, sertifika) ayrı bölümde tutulur.
- Geri/ileri düzen mantığı değiştirilmez.
