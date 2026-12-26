# Envanter sistemi planı

Her eşyanın oyunda bir yeri olur: ya bir istasyonda ya da bir gemide. İstasyondaki eşya yalnızca o istasyondayken kullanılır, başka yere ancak gemiyle taşınır.

Durum (2026-12-26): plan, kodlanmadı. Sayıların hepsi ilk tahmindir, denenince ayarlanır. Okunması kolay hâli: [Claude Doc](https://claude.ai/artifact/UcRTVuEM9PHP2qnkdieK2i).

## 1. Kararlar

**Kullanıcının kararları (2026-12-26):**

- EVE Online'daki gibi, bir istasyondaki eşyayı kullanmak için o istasyonda bulunmak gerekir.
- Envanter ikiye ayrılır: gemi envanteri ve istasyon envanteri.
- Her eşya, dron ve pet tek yerde durur: aynı silah iki gemiye birden takılı kalamaz. İkinci gemiyi donatmak ikinci takım ister.
- Cephane geminin deposunda taşınır, az yer tutar. Gemi yalnızca deposundaki cephaneyle ateş eder. Hızlı cephane satın alma yalnızca istasyonda çalışır.

Bunların dışındaki bütün kurallar Claude'un önerisidir ve değişebilir.

## 2. Bugün ve sonra

| | Bugün | Sonra |
| --- | --- | --- |
| Silah, dron, pet, pet modülü | Tek ortak havuz, her üste kullanılır | Bir istasyonda, bir gemide takılı ya da deposunda |
| Aynı silah iki gemide | Olur | Olmaz |
| Uçmayan gemiler | Her üste seçilir | Bırakıldıkları istasyonda durur |
| Hammadde | Geminin deposu ve iki üste ortak depo | Geminin deposu ve her istasyonun ayrı envanteri |
| Cephane | Yer tutmaz, gemiyle kaybolmaz | Geminin deposunda ya da istasyonda |
| Parça, plan, üretim işi | İki üste ortak | Bulundukları istasyonda |
| Satın alma | Her yerde | İstasyonda; mal o istasyona gelir |
| Eşya ve dron satışı, sökme | Satış her yerde, sökme üslerde | Yalnızca bulunulan istasyondaki ve gemideki eşyalar |
| Kredi, Eter, Enerji, yetenek, ustalık, görev, formasyon, süren güçlendirme | Pilotta | Değişmez, yeri yoktur |

## 3. İki envanter

### İstasyon envanteri

- **Her istasyonun envanteri ayrı ve sınırsızdır.** Yedi istasyon var: üç fraksiyonun x-1 ve x-10 üsleri ile 5-4'teki karakol. Bugün başka fraksiyonun üssünde de işlem yapılabiliyor, bu değişmez: orada da kendi envanterin olur.
- Bugünkü istasyon deposu bunun içine girer. Üretim planındaki "depo iki üste ortaktır" kuralının yerini bu alır.
- İçindekiler yalnızca sahibinindir, çalınmaz ve gemi kaybından etkilenmez.
- Başka istasyondakiler uzaktan görülür, ama kullanılamaz, satılamaz ve taşınamaz.
- **Karakolda** envanter olur ama hangar olmaz: eşya, hammadde ve cephane bırakılır; gemi bırakılmaz, donanım değiştirilmez, üretim yapılmaz.

### Gemi envanteri

- Bugünkü depo (`Cargo`) büyür: hammaddenin yanına takılı olmayan silah, dron, pet, modül, parça, cephane ve kopya plan da girer. Hepsi aynı yeri paylaşır.
- Takılı silahlar, gemiye ekli dronlar ve pet depoda yer tutmaz.
- Petin deposu bugünkü gibi ayrı kalır ve yalnızca hammadde taşır.
- Depo yalnızca uçulan geminindir. Gemi istasyonda bırakılınca deposu o istasyonun envanterine boşalır; bırakılan gemilerde eşya unutulmaz.
- Gemi başka geminin deposunda taşınmaz. Başka üsse götürmek için uçurulur.

### Ne kadar yer tutar

Hammadde bugünkü gibi adet başına 1 birimdir; depo boyları değişmez.

| Eşya | Yer (birim) |
| --- | --- |
| Lazer LZ-1 … EL-1 | 10, 15, 20, 25, 30, 35 |
| Roketatar RA-1 … ER-1 | 15, 20, 25, 30, 40 |
| Maden aracı | 10–35 |
| Dron: Kıvılcım, Nöbetçi, Muhafız | 40, 70, 100 |
| Pet / pet modülü | 200 / 10 |
| Lazer cephanesi | 1.000 mermi 1 birim |
| Roket | 100 roket 1 birim |
| Parça / kopya plan | 1 / 1 |

- Tam donanımlı Amiral saatte en çok yaklaşık 155.000 mermi atar (43 lazer, saniyede bir atış). Bu 155 birimdir; 2.400 birimlik deposunun %6'sı.
- Kale için 7 yedek LZ-3 140 birim tutar; 1.200 birimlik deposuna rahat sığar.
- 10 Muhafız 1.000 birimdir. Büyük taşımalar için madencilik gemileri işe yarar (Köstebek 8.000, Mamut 50.000), yani nakliye gemisi olurlar.

## 4. Nasıl oynanır

**İstasyonda** (70 m'lik güvenli bölgede) eşyalar iki envanter arasında sürüklenir. Donanım oradaki gemilerde değişir; takılacak eşya istasyondan ya da geminin deposundan gelir, çıkarılan istasyona iner.

**Uzayda** deponun içi görülür, hammaddeyle güçlendirme yapılır ve petle hammadde aktarılır. Silah takılıp çıkarılmaz.

**Üsler arasında taşıma.** x-1'den x-10'a yol warp ve portalla Çaylak'ta bile yaklaşık 1 dakikadır (2 sn hazırlık, 24 sn portala uçuş, 3 sn geçiş, 2 sn hazırlık, 24 sn istasyona uçuş). Bu yüzden ücretli bir nakliye hizmeti şimdilik gerekmez.

**Gemi değiştirme** yalnızca o istasyonda duran gemiler arasındadır. Pilot hep bir gemiyle geldiği için gemisiz kalmaz. x-10'daki gemiye geçmek için oraya uçulur.

**Satın alma.** Mağaza her yerde açılır ve bakılır; Satın Al yalnızca istasyonda çalışır. Eşya istasyon envanterine gelir. Hızlı erişimdeki cephane satın alma doğrudan geminin deposuna koyar, sığmayan istasyonda kalır. Formasyonların yeri olmadığı için her yerde alınır.

**Kendiliğinden doldurma.** Her gemi için "istasyona gelince cephaneyi şu kadara tamamla" ayarı olur (ör. 10.000 Plazma). İstasyondaki cephaneden alır, para harcamaz.

## 5. Gemi kaybı

- Kaybolanlar: gemi, takılı her şey, ekli dronlar ve pet, bugünkü gibi hammaddeler ve artık depodaki eşya, cephane ve kopya planlar.
- Ekli olup uçmayan dronlar bugün hangara dönüyor. Artık gemide oldukları için onlar da kaybolur.
- Sigorta takılı olanları öder, depodakileri ödemez. Değerli yük taşımak böylece risk olur.
- Pilot bugünkü yerde doğar (x-1 ya da x-10). **Yalnızca o istasyonda duran** en pahalı silahlı gemiyle çıkar, yoksa Çaylak verilir. x-1'de yedek gemi tutmanın anlamı olur.
- **Cephanesiz kalma önlenir:** doğulan istasyonda cephanesi olmayan pilota 1.000 Standart verilir. Bu olmazsa parası da biten pilot ateş edemezdi. Cephane istasyonda varsa gemiye ondan yüklenir.
- "Yeniden Al" herhangi bir üste çalışır; gemi ve donanımı o üste gelir. EVE'de böyle bir düğme yok, oyunda kalması önerilir.

Ganimetin enkazda kalması ayrı bir fikirdir (`FIKIRLER.md`). Bu sistem ona hazır olur, ama bu plana dahil değildir.

## 6. Üretim

- Rafineri, sökme ve üretim bulunulan üssün envanterinden alır ve oraya koyar.
- İş, başlatıldığı üste sürer ve orada teslim alınır. İş sayısı sınırı pilot başınadır, üs başına değil.
- Planların da yeri vardır: araştırılmış LZ-5 planı x-1'deyse x-10'da kullanılmaz. Özgün plan da gemiyle taşınabilir, ama gemiyle kaybolur; pencere bunu uyarır.
- Özgün planlar yalnızca üste alınır. Düşen kopya planlar geminin deposuna girer.
- Üretim yol haritasının sırası değişmez. Oyuncu pazarı gelince mallar istasyonlarda satılır; bu sistem onun da altyapısıdır.

## 7. Pencereler

**Envanter (R)** tek pencerede iki envanteri gösterir. Solda yerler, sağda seçilen yerin içi:

```
┌ Envanter ─────────────────────────────────────────┐
│ GEMİ                 │ 1-1 İstasyonu     [ara…]   │
│ ▸ Kale     640/1200  │ Silahlar   ▣ ▣ ▣ ▣         │
│ ▸ Pet      120/1000  │ Dronlar    ▣ ▣             │
│ İSTASYON             │ Cephane    ▣ ▣ ▣           │
│ ▸ 1-1 (buradasın)    │ Hammadde   ▣ ▣ ▣ ▣ ▣       │
│ BAŞKA YERDE          │                            │
│ ▸ 1-10     34 eşya   │                            │
│ ▸ 5-4       2 eşya   │ [Gemiye al]  [Sat]         │
└───────────────────────────────────────────────────┘
```

- Eşyalar soldaki yerin üstüne ya da ikinci bir Envanter panelinin içine sürüklenir. Çoklu seçim ve miktar kutusu bugünkü gibi çalışır.
- Başka yerdekiler soluktur, "Rota" düğmesi Yıldız Sistemi penceresinde o gezegeni gösterir.
- Arama bütün istasyonlara bakar: "LZ-5 nerede?" sorusunun cevabı oradadır.

**Öbür pencereler:**

- **Hammaddeler (K)** kalkar: depo ve pet aktarması Envanter'e, satış da istasyon sayfasına geçer. K tuşu Envanter'i geminin deposuyla açar. Güçlendirme penceresi (T) kalır.
- **Hangar (H):** buradaki gemiler üstte; başka yerdekiler altta soluk, yanlarında haritanın kodu ("1-10'da").
- **Ekipman (E):** yalnızca buradaki gemileri düzenler. Uzayda ve uzaktaki gemilerde salt okunurdur.
- **Kaydet / Geri Yükle:** dizilim gemi başına "hangi modelden kaç tane, nerede" diye saklanır. Geri yükleme istasyonda ve depoda bulduklarını takar, eksikleri listeler.
- **Üretim (U):** Depo sekmesi kalkar, yerini Envanter alır. Öbür sekmeler bulunulan üssü gösterir, işlerin yanında üssü yazar.

## 8. Bugünkü eşyalar nasıl taşınır

Kimsenin eşyası silinmez; pilot ilk girişinde kendiliğinden taşınır. Önce kaydın eski hâli `hangar_history`'ye kopyalanır.

1. **Tek istasyon seçilir:** pilotun o an ölse doğacağı üs (`MapCatalog.RespawnMapFor`): ilk sistemindeyse x-1, daha dışarıdaysa x-10, kendi üssündeyse o üs.
2. **Uçulan gemi** takılı eşyaları, dronları ve petiyle pilotta kalır. Deposundaki hammadde de kalır.
3. **Birden çok gemiye takılı eşyalar** önce uçulan gemide, sonra en pahalı gemide kalır; öbür gemilerde o slotlar boşalır. Eşya sayısı değişmez, ama bazı gemiler silahsız kalabilir. İlk girişte bir pencere hangi gemilerde slot boşaldığını söyler.
4. **Cephaneden** uçulan gemiye seçili lazer cephanesinden 10.000, seçili roketten 1.000 yüklenir (varsa). Kalanı istasyona iner.
5. Geri kalan her şey (gemiler, silahlar, dronlar, petler, modüller, depo, parçalar, planlar, süren işler) o istasyona yazılır.
6. Eski kayıtlı dizilim ("Kaydet") yeni biçime çevrilir: her gemi için modeller ve sayıları.

## 9. Teknik tasarım

- **Yer bilgisi.** `OwnedItem.Fits` (gemi başına liste) kalkar, yerine tek `Place` gelir: istasyonda (harita kimliği), gemide takılı (gemi, dron ya da pet, sıra) ya da geminin deposunda. `OwnedDrone`, `OwnedPet`, `OwnedBlueprint` ve `OwnedShip` de yer taşır. `IndustryJob` üssünü tutar.
- **Sayılan mallar.** `Materials`, `Ammo`, `Parts` ve `PetModules` için ortak bir `Store` sınıfı: geminin deposu bir `Store`, her istasyon bir `Store` (`HangarState.Stations`, harita kimliğiyle).
- **Kurallar.** `HangarRules`, `LoadoutRules` ve `IndustryRules`'un istasyon isteyen her metodu bulunulan istasyonu parametre alır. Yeni `StorageRules` taşımayı ve yer hesabını yapar; yerler `ItemStats.Volume`, `AmmoStats` ve `DroneStats`'ta durur.
- **Sunucu.** Hangi istasyonda olunduğunu istemci söylemez; sunucu geminin konumundan bulur (`MapDefinition.IsAtStation`). Bugün istasyon işlemlerinin hepsi tek yerde (`ZoneServer`) denetlendiği için değişiklik orada toplanır.
- **Savaş.** `Map` cephaneyi geminin deposundan harcar. Bitince ateş bugünkü gibi kesilir.
- **Paketler.** `HangarActionType.MoveItems` (kimlikler, sayılan mallar, kaynak, hedef) eklenir. `DepotStore`, `DepotTake` artık kullanılmaz, numaraları yeniden verilmez. Protokol sürümü artar.
- **Kayıt.** Her şey `pilots.hangar` içinde kalır, yeni tablo gerekmez. `CurrentSchemaVersion` 17 olur. Yalnızca yer değiştirmek sahipliği değiştirmediği için `hangar_history`'ye kopya yazdırmaz (`HangarJson.SameOwnership`).
- **Sunucular arası geçiş.** Yerler veritabanında durduğundan `ShipCarry`'ye bir şey eklenmez.
- **Araçlar.** Gelir simülasyonu ve yük botları cephaneyi depodan kullanacak şekilde uyarlanır, gelir yeniden ölçülür. `ShipLossTests` depodaki cephaneyi de sayar.

**Testler:** eşya hiçbir işlemde çoğalmaz ve kaybolmaz (rastgele işlem dizileriyle, toplam sayı sabit); başka istasyondaki eşya takılamaz, satılamaz, sökülemez; dolu depoya sığmayan yerinde kalır; ölümde yalnızca gemidekiler gider; eski sürüm kayıtlar eksiksiz taşınır.

## 10. Yol haritası

Büyük ve geri alınması zor bir değişiklik olduğu için ayrı dalda yapılır. Her adımın sonunda oyun panelden denenebilir, ama `main`'e üçü bitince birlikte girmesi önerilir; yoksa eski kayıtlar iki kez taşınır.

1. **Yerler ve taşıma.** Her şeyin tek yeri, istasyon envanterleri, eşyanın depoda taşınması, gemilerin istasyonda durması, kayıtların taşınması, yeni Envanter ve Hangar pencereleri.
2. **Cephane ve gemi kaybı.** Cephane depoda, kendiliğinden doldurma, satın almanın istasyona bağlanması, ölüm ve Yeniden Al kuralları.
3. **Üretim ve kolaylıklar.** Parça, plan ve işlerin üslere bağlanması, yeni dizilim kaydı, bütün istasyonlarda arama, gelir ölçümü.

Test kolaylığı olarak `--dev` sunucusunda Envanter'e "Test: her şeyi buraya getir" düğmesi konur (`TEST-NOTLARI.md`).

## 11. EVE ile karşılaştırma

| EVE Online'da | Bizde |
| --- | --- |
| [Eşya taşımak ve gemiyi soymak için istasyonda olmak gerekir](https://wiki.eveuniversity.org/Managing_Your_Assets) | Aynısı |
| [Varlıklar penceresi uzaktaki eşyaları gösterir](https://wiki.eveuniversity.org/Managing_Your_Assets) | Envanter'de "Başka yerde" bölümü ve arama |
| [Uzaktan satış emri verilebilir](https://wiki.eveuniversity.org/Managing_Your_Assets) (yetenekle) | Yok; oyuncu pazarıyla birlikte düşünülür |
| [Depolar m³ ile ölçülür, taşıma için ayrı gemiler var](https://wiki.eveuniversity.org/Hauling) | Birimle; madencilik gemileri nakliye işini görür |
| [İstasyonda bedava başlangıç gemisi alınır](https://wiki.eveuniversity.org/Corvettes) | Yalnızca ölünce, o üste gemi yoksa Çaylak verilir |
| [Nakliye oyunculara sözleşmeyle yaptırılır](https://wiki.eveuniversity.org/Moving_your_items) | Şimdilik yok |
