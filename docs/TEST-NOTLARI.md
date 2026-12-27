# Test için bırakılanlar

Oyunun son hâlinden önce kaldırılacak ya da geri alınacak şeyler. Yeni bir test kolaylığı eklenince buraya da yazılır.

## Oyunu değiştirenler (son hâlde mutlaka geri alınacak)

- **Pet modeli olarak piranha.** Petin kendi modeli yok. Yalnızca editörden çalışırken showroom'daki `piranha.glb` kullanılıyor (`ShipView.DevPetModel`). Pete model yapılınca bu kısım ve `DevPetModelScale` silinir.

- **21 deneme gemisi** (yalnızca test dalında, `main`'de yok). Eskizlerden modellenen gemiler `client/Assets/Ships/<Ad>/` altında; model showroom'un listesinde (`ModelShowroom.TestShips`) sırayla durur. Yalnızca oyuncunun kendi ekranındaki görünüşü değiştirir. Hangi gemi türünün hangi modeli kullanacağı kararlaştırılınca modeller `ShipView`'e bağlanır, kalanlar ve liste silinir.

## Yalnızca geliştirmede çalışanlar (çıktıda kapalı, istenirse tamamen silinir)

- **Model showroom** (`Core/Dev/ModelShowroom`) ve yerel modelleri (`Assets/_Reference/Showroom/`, git'e girmez): yalnızca editörden çalışırken açılır.
- **Debug argümanları** (`--name`, `--open-*`, `--zoom`, `--maximize`; `Hud`, `LoginScreen`, `SpaceCamera`, `ShopWindow`): yalnızca debug derlemede çalışır.
- **Otopilot** (`Core/Dev/Autopilot`, `--autopilot`, `--autopilot=jump`, `--autopilot=mine`, `--autopilot=rockets`), **FPS testi** (`Core/Dev/DroneBenchmark`), **formasyon editörü** (`Core/Dev/FormationEditor` ve yardımcıları).
- **Sunucunun `--dev` bayrağı**: test kredisi verir. Canlı sunucu bu bayrak olmadan çalıştırılır.
- **Kapalı yetenek hatları açık**: `--dev` sunucusunda roketatar, dron, pet ve madencilik hatları açık gelir (`SkillState.AllLinesOpen`; kaydedilmez). Yetenekler penceresindeki (V) "Test: kapalı hatları kapat" düğmesi gerçek oyundaki hâli gösterir; aynı düğme yeniden açar.
- **Test deneyimi**: aynı pencerede "Test: +100.000" serbest deneyim verir, "Test: −100.000" siler (`HangarActionType.DevGrantXp`). Seçili yeteneğin altındaki "Test: verilen deneyimi geri al" o yetenekten, "Test: hepsini geri al" bütün yeteneklerden deneyimi serbest deneyime geri alır (`DevTakeBackXp`; kullanarak kazanılan da geri alınır, ikisi ayrı tutulmuyor; ustalıklara dokunmaz). Sunucu hepsini yalnızca `--dev` ile kabul eder.
- **10 kat hızlı yetenek deneyimi**: panel sunucuları `--xp-factor 10` ile açar (`DevProcesses`). Dengeleme denenirken kaldırılır; canlı sunucuda etkisizdir (`--dev` ister).
- **60 kat hızlı üretim**: panel sunucuları `--job-speed 60` ile açar (`DevProcesses`; bir saatlik üretim, araştırma ya da kopyalama bir dakika sürer, penceredeki süreler de öyle görünür). Canlı sunucuda etkisizdir (`--dev` ister).
- **Test hammaddesi**: Üretim penceresinde (U) "Test: depoya her hammaddeden +10.000" (`HangarActionType.DevGrantMaterials`; yalnızca debug derlemede görünür, sunucu yalnızca `--dev` ile kabul eder).
- **Test ışınlanması**: debug derlemede Yıldız Sistemi penceresinin (Y) alt çubuğunda "Test: Işınla" düğmesi var; seçilen haritaya (korsan haritaları dahil) beklemesiz götürür (`StarSystemWindow`, `HangarActionType.DevTeleport`). Sunucu bunu yalnızca `--dev` ile kabul eder (`ZoneServer.DevTeleport`).
- **API'nin `/dev/bot-tickets` ucu** (`AccountApi/Dev`): yalnızca `ASPNETCORE_ENVIRONMENT=Development` iken açılır. Yük botları (`tools/SpaceMMO.Bots`) bunu kullanır.
- **Editör paneli** (`client/addons/DevLauncher`): yalnızca editörde çalışır.
