# Tema Geliştirici Kılavuzu

## Mimari Özeti
- `ThemeModels.cs`: `ThemeToken`, `ThemeDefinition`, `ThemeVariant`, `ThemeState`, `RuntimeThemePalette`.
- `ThemeManager.cs`: tema yükleme, alias çözümleme, palette çözümleme, built-in + dış katalog merge.
- `ThemeCatalogValidator.cs`: token bütünlüğü, hex doğrulaması, Light/Dark varyant doğrulaması.
- `ThemeAuditService.cs`: kontrast oranı hesaplama ve bileşen bazlı denetim.
- `CreatorWindow.xaml.cs`: creator editöründen token override üretimi ve profil persist akışı.

## Token Sözlüğü (zorunlu çekirdek)
- `button.secondary.background`
- `button.secondary.border`
- `button.primary.background`
- `button.primary.border`
- `button.common.foreground`
- `surface.input.background`
- `surface.input.border`
- `text.input`
- `text.primary`
- `text.muted`
- `text.accent`
- `status.success`
- `status.warning`
- `status.error`

## Veri Akışı
1. `ThemeManager.Load(catalogPath)` dış kataloğu okur.
2. `ThemeCatalogValidator.TryValidate(...)` geçerse dış katalog built-in ile merge edilir.
3. Geçmezse built-in katalog kullanılır.
4. Runtime/creator tarafı `ResolvePalette(theme, mode)` ile temel palette alır.
5. `ThemeTokenOverrides` mevcutsa overlay uygulanır.

## Genişletme Rehberi
- Yeni tema eklemek için `theme-catalog.json` içine `ThemeDefinition + Variants` yapısı ekleyin.
- Yeni token eklenirse:
  - `ThemeCatalogValidator.RequiredTokens` güncellenmeli.
  - `RuntimeThemePalette` alanı eklenmeli.
  - `ThemeManager.ResolveToken(...)` ve override map güncellenmeli.
  - İlgili UI binding/uygulama noktaları güncellenmeli.

## Migration / Geriye Dönük Uyumluluk
- Eski profillerde `ThemeMode` yoksa fallback `Dark`.
- Eski profillerde `ThemeTokenOverrides` yoksa boş sözlük.
- Dış katalog eksik/hatalıysa uygulama built-in temalara döner.

## Audit ve Raporlama
- Komut: `dotnet run --project "tools/ThemeAuditCli/ThemeAuditCli.csproj"`
- Çıktılar:
  - `docs/theme/theme-audit-results.json`
  - `docs/theme/theme-audit-matrix.csv`

## Teknik Borç / Sonraki Adımlar
- XAML sabit renklerini token tabanlı `DynamicResource` yapısına kademeli taşıma.
- Theme editor için token seviyesinde toplu düzenleme (`pattern/group`) komutları.
- CI aşamasına JSON Schema doğrulaması + tema audit eşiği ekleme.
