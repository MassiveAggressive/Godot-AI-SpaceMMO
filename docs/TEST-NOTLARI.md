# Test için bırakılanlar

Oyunun son hâlinden önce kaldırılacak ya da geri alınacak şeyler. Yeni bir test kolaylığı eklenince buraya da yazılır.

## Oyunu değiştirenler (son hâlde mutlaka geri alınacak)

- **Işınlayıcının bekleme süreleri sıfır.** `HangarRules.TeleportDelayMs` (asıl değer 5000: kullanınca 5 sn sonra ışınlar) ve `ItemCatalog`'da IŞ-1 Işınlayıcı'nın `ReloadMs`'i (asıl değer 120 000: 120 sn'de bir kullanılır) şimdilik 0. Geri alınınca `MapExtraTests` bekleme sürelerini de kendiliğinden sınar.
- **Pet modeli olarak piranha.** Petin kendi modeli yok. Yalnızca editörden çalışırken showroom'daki `piranha.glb` kullanılıyor (`ShipView.DevPetModel`). Pete model yapılınca bu kısım ve `DevPetModelScale` silinir.

## Yalnızca geliştirmede çalışanlar (çıktıda kapalı, istenirse tamamen silinir)

- **Model showroom** (`Core/Dev/ModelShowroom`) ve modelleri (`Assets/_Reference/Showroom/`, git'e girmez): yalnızca editörden çalışırken açılır.
- **Debug argümanları** (`--name`, `--open-*`, `--zoom`, `--maximize`; `Hud`, `LoginScreen`, `SpaceCamera`, `ShopWindow`): yalnızca debug derlemede çalışır.
- **Otopilot** (`Core/Dev/Autopilot`, `--autopilot`, `--autopilot=jump`, `--autopilot=teleport`), **FPS testi** (`Core/Dev/DroneBenchmark`), **formasyon editörü** (`Core/Dev/FormationEditor` ve yardımcıları).
- **Sunucunun `--dev` bayrağı**: test kredisi verir. Canlı sunucu bu bayrak olmadan çalıştırılır.
- **Test ışınlanması**: debug derlemede Yıldız Sistemi penceresinin (Y) alt çubuğunda "Test: Işınla" düğmesi var; seçilen haritaya (korsan haritaları dahil) ışınlayıcısız, beklemesiz götürür (`StarSystemWindow.DevTeleport`, `HangarActionType.DevTeleport`). Sunucu bunu yalnızca `--dev` ile kabul eder (`ZoneServer.DevTeleport`).
- **API'nin `/dev/bot-tickets` ucu** (`AccountApi/Dev`): yalnızca `ASPNETCORE_ENVIRONMENT=Development` iken açılır. Yük botları (`tools/SpaceMMO.Bots`) bunu kullanır.
- **Editör paneli** (`client/addons/DevLauncher`): yalnızca editörde çalışır.
