# Envanter sistemi planı

Her eşyanın oyunda bir yeri olur: ya bir istasyonda ya da bir gemide. İstasyondaki eşya yalnızca o istasyondayken kullanılır, başka yere ancak gemiyle taşınır.

Durum (2026-12-27): **üç adımın hepsi kodlandı** (dal `claude/project-thread-0c0z7v`, `main`'de değil; protokol 63, kayıt sürümü 19). Sayıların hepsi ilk tahmindir, denenince ayarlanır. Okunması kolay hâli: [Claude Doc](https://claude.ai/artifact/UcRTVuEM9PHP2qnkdieK2i).

## 1. Kararlar

**Kullanıcının kararları (2026-12-26):**

- EVE Online'daki gibi, bir istasyondaki eşyayı kullanmak için o istasyonda bulunmak gerekir.
- Envanter ikiye ayrılır: gemi envanteri ve istasyon envanteri.
- Her eşya, dron ve pet tek yerde durur: aynı silah iki gemiye birden takılı kalamaz. İkinci gemiyi donatmak ikinci takım ister.
- Cephane geminin deposunda taşınır, az yer tutar. Gemi yalnızca deposundaki cephaneyle ateş eder. Hızlı cephane satın alma yalnızca istasyonda çalışır.
- Hangi istasyonda hangi gemi ve eşya olduğunu gösteren ayrı bir **Varlıklar** penceresi olur.
- Envanter hem ayrı bir penceredir hem de Ekipman penceresinin içinde görünür (EVE'nin fitting ekranı gibi).
- Sistem EVE Online'dakinin aynısı olur. Bu yüzden EVE'nin kuralı olan yerde o alınır; ayrıldığımız yerler ve nedenleri 11. bölümdedir.
- Gemi kaybı da EVE'deki gibi olur: eşyaların yaklaşık yarısı enkazda kalır ve onu alanın olur, öbür yarısı yok olur; sigorta yalnızca gemiyi öder.

Bunların dışındaki kurallar ve bütün sayılar Claude'un önerisidir, değişebilir.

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
- **Her geminin kendi deposu var ve içindekiler gemide kalır.** Gemi istasyonda bırakılınca deposu boşalmaz; o istasyondayken bırakılan geminin deposu da açılır, eşya alınıp konur. Envanter ve Varlıklar dolu depoları gösterdiği için eşya unutulmaz.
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

**Uzayda** uçulan geminin deposunun içi görülür, hammaddeyle güçlendirme yapılır ve petle hammadde aktarılır. Silah takılıp çıkarılmaz.

**Üsler arasında taşıma.** x-1'den x-10'a yol warp ve portalla Çaylak'ta bile yaklaşık 1 dakikadır (2 sn hazırlık, 24 sn portala uçuş, 3 sn geçiş, 2 sn hazırlık, 24 sn istasyona uçuş). Bu yüzden ücretli bir nakliye hizmeti şimdilik gerekmez.

**Gemi değiştirme** yalnızca o istasyonda duran gemiler arasındadır. x-10'daki gemiye geçmek için oraya uçulur. Üste duran bir Çaylak'ı yoksa pilot Hangar'daki **"Çaylak Al"** düğmesiyle bedava bir tane alır (EVE'deki "Board my Corvette"): gemisini bırakıp öbür üsse Çaylak'la gidebilir. Bedava verilen Çaylak'ın silahları satılmaz, sökülmez ve ölünce enkaza düşmez; yoksa bedava kredi üretirdi.

**Satın alma.** Mağaza her yerde açılır ve bakılır; Satın Al yalnızca istasyonda çalışır. Eşya istasyon envanterine gelir. Hızlı erişimdeki cephane satın alma doğrudan geminin deposuna koyar, sığmayan istasyonda kalır. Formasyonların yeri olmadığı için her yerde alınır.

**Kendiliğinden doldurma.** Her gemi için "istasyona gelince cephaneyi şu kadara tamamla" ayarı olur (ör. 10.000 Plazma). İstasyondaki cephaneden alır, para harcamaz.

- Ayar Ekipman'ın Gemi sekmesindeki "Cephane" bölümündedir. Başta otomatiktir: seçili lazer cephanesinden 10.000, roketatar takılıysa seçili roketten 1.000. Seçilinden hiç yoksa istasyondaki başka bir lazer cephanesi yüklenir.
- Gemi değiştirilince otomatik ayardaki geminin cephanesi istasyona iner, yeni gemi oradan yüklenir. Elle ayarlanan geminin cephanesi içinde kalır.

## 5. Gemi kaybı

- Gemi yok olur. Takılı silahların, dronların, petin, modüllerin ve **o geminin deposundaki** her şeyin her yığını ya da parçası %50 olasılıkla enkazda kalır, öbürleri yok olur.
- **Enkaz** geminin yok olduğu yerde durur ve onu ilk alana aittir: yok eden, sahibi ya da yoldan geçen. Alan, deposunda yer olduğu kadarını alır. 10 dakika durur ki sahibi dönebilsin; haritadaki herkes görür, küçük haritada çarpıyla gösterilir.
- Yaratık ya da radyasyon öldürse de enkaz kalır. Yaratık kutuları bugünkü gibi yalnızca öldürenindir.
- **Sigorta yalnızca gemiyi öder**, silahları, dronları, peti ve yükü ödemez. Bugünkü sigorta takılı eşyaları da ödüyor; enkazla birlikte öyle kalsaydı eşyanın %80'i sigortadan, yarısı enkazdan geri gelir, gemi patlatmak para kazandırırdı. Oranlar bugünkü gibi kalır (ilk 100.000 kredinin %80'i, kalanın %50'si).
- "Yeniden Al" kalır, ama mağaza fiyatına kaybedilenleri bulunulan üsse alır ve takar. EVE'deki "eksikleri al" düğmesinin karşılığıdır.
- Bu, ölmeyi bugünkünden pahalı yapar: `ShipLossTests` ölçtü (ideal avla, enkaz alınınca / alınmayınca): Mızrak 4 / 7, Kale 3 / 6, Şahin 5 / 11, Titan 8 / 16, Amiral 4 / 7 dakika.
- Pilot bugünkü yerde doğar (x-1 ya da x-10), **yalnızca o istasyonda duran** en pahalı silahlı gemisiyle; yoksa Çaylak verilir.
- **Cephanesiz kalma önlenir:** pilot en az 1.000 lazer mermisiyle çıkar. Cephane istasyonda varsa ondan yüklenir, eksiği Standart olarak verilir.

## 6. Üretim

- Rafineri, sökme ve üretim bulunulan üssün envanterinden alır ve oraya koyar.
- İş, başlatıldığı üste sürer ve orada teslim alınır. İş sayısı sınırı pilot başınadır, üs başına değil.
- Planların da yeri vardır: araştırılmış LZ-5 planı x-1'deyse x-10'da kullanılmaz. Özgün plan da gemiyle taşınabilir, ama gemiyle kaybolur ya da enkaza düşer.
- Özgün planlar yalnızca üste alınır ve oraya gelir. Aynı planın bir özgünü başka üste de alınabilir. Düşen kopya planlar geminin deposuna girer; yer yoksa kutuda kalır.
- İş başlayınca kullanılan plan üssün envanterine iner ve iş bitene kadar taşınmaz. Başka üsteki iş oradan alınır ya da iptal edilir.
- Üretim yol haritasının sırası değişmez. Oyuncu pazarı gelince mallar istasyonlarda satılır; bu sistem onun da altyapısıdır.

## 7. Pencereler

Üç pencere birlikte çalışır: **Envanter** bulunduğun yerde eşya taşır, **Ekipman** gemiyi donatır ve envanteri içinde gösterir, **Varlıklar** her istasyondaki her şeyi listeler.

### Envanter (R)

Solda yerlerin ağacı, sağda seçilen yerin içi:

```
┌ Envanter ─────────────────────────────────────────┐
│ ▾ Kale (uçtuğun)     │ 1-1 › Eşyalar    [ara…] ▽  │
│    Depo     640/1200 │ Silahlar   ▣ ▣ ▣ ▣         │
│    Pet      120/1000 │ Dronlar    ▣ ▣             │
│ ▾ 1-1 İstasyonu      │ Cephane    ▣ ▣ ▣           │
│    Eşyalar           │ Hammadde   ▣ ▣ ▣ ▣ ▣       │
│    ▾ Gemiler         │                            │
│       Mamut   0/50000│ 34 eşya · değeri 412.000   │
└───────────────────────────────────────────────────┘
```

- Yalnızca ulaşılabilen yerleri gösterir: istasyonda gemi, istasyon ve orada duran gemilerin depoları; uzayda yalnızca uçulan gemi ve peti.
- Eşya ağaçtaki bir yerin üstüne bırakılarak taşınır. Shift ile bir yere basınca ya da onu dışarı sürükleyince kendi penceresinde açılır; iki pencere arasında da sürüklenir.
- Üstte depo çubuğu, ad araması ve tür filtresi; altta seçilenlerin (seçim yoksa hepsinin) adedi ve tahmini değeri. Çoklu seçim ve miktar kutusu bugünkü gibi çalışır.

### Ekipman (E)

EVE'nin fitting ekranı gibi üç sütun: solda envanter, ortada gemi, sağda değerler.

```
┌ Ekipman: Kale ────────────────────────────────────┐
│[Envanter][Dizilimler]│ Gemi │ Dronlar │ Pet │ Değerler │
│ [ara…]  ▽ tür        │ Silahlar           │ Güç 224/250│
│ ☑ İstasyon ☑ Depo    │  ▣ ▣ ▣ ▣ ▣ □ □     │ CPU 210/250│
│ LZ-3   ▣ ▣ ▣         │                    │ Hasar …    │
│ RA-2   ▣             │ Depo  640/1200     │ Kalkan …   │
│ Nöbetçi ▣ ▣          │ [Deneme] [Kaydet]  │ Hız …      │
└───────────────────────────────────────────────────┘
```

- Soldaki **Envanter** sekmesi, Envanter penceresinin aynı parçasıdır ve aynı veriyi gösterir. Biri değişince öbürü de değişir; ikisi aynı anda açık olabilir.
- Soldaki liste yalnızca açık sekmeye (Gemi, Dronlar, Pet) takılabilenleri öne alır; istasyondakiler ve geminin deposundakiler ayrı ayrı açılıp kapatılır.
- Eşya soldan slota sürüklenir ya da çift basılır; slottan sola sürüklenince iner. Ortadaki Depo çubuğunun üstüne bırakılan, geminin deposuna gider.
- **Dizilimler** sekmesi kayıtlı dizilimleri gösterir (aşağıda). Sol sütun bir düğmeyle gizlenir.
- Yalnızca bulunulan üsteki gemiler donatılır. Uzayda pencere açılır, ama yalnızca bakılır ve denenir.
- **Deneme modu** (EVE'deki simülasyon, "Dene" düğmesi): her yerde, sahip olunmayan eşyalarla ve istenen gemi modeliyle donatılır; solda envanterin yerinde mağazadaki her şeyin kataloğu durur. Değerler, güç ve CPU görünür, gerçek gemi değişmez. Denenen donanım dizilim olarak kaydedilebilir.

### Kayıtlı dizilimler

- Dizilim ada ve gemi modeline göre kaydedilir: hangi modelden kaç tane, nerede. Belirli eşyalara değil modellere bağlıdır, bu yüzden her istasyonda ve o modelden her gemide kullanılır.
- "Tak" istasyondaki ve depodaki eşyalardan takar, dizilimde olmayanlar istasyona iner. Eksikler kırmızı listelenir; "Eksikleri al ve tak" hepsini mağazadan alıp takar (hepsi alınamıyorsa hiçbiri alınmaz).
- Kaydetmek, ad değiştirmek, silmek ve denemek her yerde, takmak yalnızca üste olur. En çok 50 dizilim tutulur.
- Bugünkü Kaydet ve Geri Yükle'nin yerini alır.

### Varlıklar (A)

Her istasyonda ne olduğunu gösterir. Her yerden açılır ve yalnızca bakmak içindir.

```
┌ Varlıklar ────────────────────────────────────────┐
│ [ara: LZ-5…]                 [Hepsi][Gemiler]     │
│ ▾ 1-1 Aurelia · buradasın        3 gemi, 34 eşya  │
│    ▾ Titan   11 silah, 6 dron, depo 210/1800      │
│    ▸ Köstebek                                     │
│    LZ-3 Lazer  ×8                                 │
│    Titanyum    ×4.200                             │
│ ▸ 1-10 Halkyon · 1 geçiş          1 gemi, 12 eşya │
│ ▸ 5-4 Kızıl Pus · 3 geçiş               2 eşya    │
│ Toplam değer 3.140.000              [Haritada göster]│
└───────────────────────────────────────────────────┘
```

- İstasyonlar açılır liste hâlindedir; yakın olan üsttedir ve kaç sistem geçişi uzakta olduğu yazar.
- Gemi açılınca takılı eşyaları, dronları, peti ve deposu görünür. Uçtuğun gemi de en üstte durur.
- Arama bütün istasyonlara, gemilerin içine ve depolarına bakar ("LZ-5 nerede?").
- "Haritada göster" Yıldız Sistemi penceresinde o gezegeni seçer; oradan warp yapılır.
- Süren üretim işleri de üslerinin altında, kalan süreleriyle durur.

### Öbür pencereler

- **Hammaddeler (K)** kalkar: depo ve pet aktarması Envanter'e geçer, hammadde satışı istasyonda Envanter'den yapılır. Güçlendirme penceresi (T) kalır.
- **Hangar (H)** yalnızca bu istasyondaki gemileri gösterir (EVE'deki gemi hangarı); öbürleri Varlıklar'dadır.
- **Üretim (U):** Depo sekmesi kalkar, yerini Envanter alır. Öbür sekmeler bulunulan üssü gösterir, işlerin yanında üssü yazar.

## 8. Bugünkü eşyalar nasıl taşınır

Kimsenin eşyası silinmez; pilot ilk girişinde kendiliğinden taşınır. Önce kaydın eski hâli `hangar_history`'ye kopyalanır.

1. **Tek istasyon seçilir:** pilotun o an ölse doğacağı üs (`MapCatalog.RespawnMapFor`): ilk sistemindeyse x-1, daha dışarıdaysa x-10, kendi üssündeyse o üs.
2. **Uçulan gemi** takılı eşyaları, dronları ve petiyle pilotta kalır. Deposundaki hammadde de kalır.
3. **Birden çok gemiye takılı eşyalar** önce uçulan gemide, sonra en pahalı gemide kalır; öbür gemilerde o slotlar boşalır. Eşya sayısı değişmez, ama bazı gemiler silahsız kalabilir. İlk girişte bir pencere hangi gemilerde slot boşaldığını söyler.
4. **Cephaneden** uçulan gemiye seçili lazer cephanesinden 10.000, seçili roketten 1.000 yüklenir (varsa). Kalanı istasyona iner.
5. Geri kalan her şey (gemiler, silahlar, dronlar, petler, modüller, depo, parçalar, planlar, süren işler) o istasyona yazılır.
6. Eski kayıtlı dizilim ("Kaydet") her gemi için adlı bir dizilime çevrilir: modeller ve sayıları.

## 9. Teknik tasarım

- **Yer bilgisi.** `OwnedItem.Fits` (gemi başına liste) kalkar, yerine tek `Place` gelir: istasyonda (harita kimliği), gemide takılı (gemi, dron ya da pet, sıra) ya da geminin deposunda. `OwnedDrone`, `OwnedPet`, `OwnedBlueprint` ve `OwnedShip` de yer taşır. `IndustryJob` üssünü tutar.
- **Sayılan mallar.** `Materials`, `Ammo`, `Parts` ve `PetModules` için ortak bir `Store` sınıfı: her geminin deposu bir `Store` (`OwnedShip.Hold`), her istasyon bir `Store` (`HangarState.Stations`, harita kimliğiyle).
- **Kurallar.** Bulunulan istasyon `HangarState.Station`'dadır (kaydedilmez; sunucu her komuttan önce geminin konumundan, istemci kendi konumundan yazar), `HangarRules`, `LoadoutRules` ve `IndustryRules` oradan okur. Yeni `StorageRules` taşımayı ve yer hesabını yapar; yerler `ItemStats.Volume`, `AmmoStats` ve `DroneStats`'ta durur.
- **Sunucu.** Hangi istasyonda olunduğunu istemci söylemez; sunucu geminin konumundan bulur (`MapDefinition.IsAtStation`). Bugün istasyon işlemlerinin hepsi tek yerde (`ZoneServer`) denetlendiği için değişiklik orada toplanır.
- **Enkaz.** Yeni `World/Wreck`: `Loot` gibi haritada durur, ama sahibi yoktur ve içinde eşya, dron, pet ve sayılan mallar bulunur. Eşya başka pilotun hangarına geçince o hangarda yeni kimlik alır. Kutularla aynı numaraları ve toplama paketini kullanır (`WreckPacket`, `CollectLootPacket`). Enkaz yalnızca bellektedir; sunucu kapanırsa içindekiler kaybolur. Kim ne aldı, `pilot_transactions`'a yazılır.
- **İstemci.** Envanterin içi tek bir `InventoryView` bileşenidir; Envanter penceresi, ondan ayrılan pencereler ve Ekipman'ın sol sütunu aynısını kullanır. Varlıklar (`AssetsWindow`) sunucudan ek bir şey istemez, çünkü bütün hangar zaten istemcidedir.
- **Dizilimler.** `HangarState.SavedLayout` yerine `Fittings` listesi (`SavedFitting`: ad, gemi modeli, yerleriyle modeller; `SavedFittingRules`, `SaveFittingPacket`). Deneme modu (`FittingTrial`) istemcide, kendi `HangarState`'i ve aynı `LoadoutRules` ile `LoadoutMath`'le çalışır; sunucuya gitmez.
- **Savaş.** `Map` cephaneyi geminin deposundan harcar. Bitince ateş bugünkü gibi kesilir.
- **Paketler.** `StoragePacket` (kimlikler, sayılan mallar, kaynak, hedef; hammadde satışı da) eklendi. `DepotStore`, `DepotTake` artık kullanılmaz, numaraları yeniden verilmez. Protokol sürümü artar.
- **Kayıt.** Her şey `pilots.hangar` içinde kalır, yeni tablo gerekmez. `CurrentSchemaVersion` 1. adımda 17, 2. adımda 18, 3. adımda 19 oldu. Yalnızca yer değiştirmek sahipliği değiştirmediği için `hangar_history`'ye kopya yazdırmaz (`HangarJson.SameOwnership`).
- **Sunucular arası geçiş.** Yerler veritabanında durduğundan `ShipCarry`'ye bir şey eklenmez.
- **Araçlar.** Gelir simülasyonu ve yük botları cephaneyi depodan kullanacak şekilde uyarlanır, gelir yeniden ölçülür. `ShipLossTests` depodaki cephaneyi de sayar.

**Testler:** eşya hiçbir işlemde çoğalmaz ve kaybolmaz (rastgele işlem dizileriyle, toplam sayı sabit); başka istasyondaki eşya takılamaz, satılamaz, sökülemez; dolu depoya sığmayan yerinde kalır; ölümde yalnızca gemidekiler gider; eski sürüm kayıtlar eksiksiz taşınır.

## 10. Yol haritası

Büyük ve geri alınması zor bir değişiklik olduğu için ayrı dalda yapılır. Her adımın sonunda oyun panelden denenebilir, ama `main`'e üçü bitince birlikte girmesi önerilir; yoksa eski kayıtlar iki kez taşınır.

1. **Yerler ve pencereler.** ✅ (dalda) Her şeyin tek yeri, istasyon envanterleri, her geminin kendi deposu, eşyanın taşınması, kayıtların taşınması; Envanter, Hangar, Varlıklar ve içinde envanter olan Ekipman penceresi.
2. **Cephane ve gemi kaybı.** ✅ (dalda) Cephane depoda, kendiliğinden doldurma, satın almanın istasyona bağlanması, bedava Çaylak, enkaz, sigorta ve Yeniden Al.
3. **Dizilimler ve üretim.** ✅ (dalda) Adlı dizilimler, eksikleri alma, deneme modu; parça, plan ve işlerin üslere bağlanması; gelir ölçümü.

Test kolaylığı olarak `--dev` sunucusunda Envanter'e "Test: her şeyi buraya getir" düğmesi konur (`TEST-NOTLARI.md`).

## 11. EVE ile karşılaştırma

**Aynısı olanlar:**

| EVE Online'da | Bizde |
| --- | --- |
| [Eşya taşımak ve gemiyi donatmak için istasyonda olmak gerekir](https://wiki.eveuniversity.org/Managing_Your_Assets) | Aynısı |
| [Tek envanter penceresi, solda yerlerin ağacı; yerler Shift ile ayrı pencerede açılır](https://eveonline.com/article/unified-inventory) | Envanter (R) |
| [Ad araması, filtre, tahmini değer](https://eveonline.com/article/unified-inventory), [depo çubuğu](https://eveonline.com/news/view/improvements-to-the-inventory) | Aynısı |
| [Varlıklar penceresi her şeyin nerede olduğunu gösterir](https://wiki.eveuniversity.org/Neocom) | Varlıklar (A) |
| [Fitting ekranının solunda gemiler, dizilimler ve donanım; simülasyon modu](https://www.eveonline.com/news/view/fitting-simulation-virtual-ship-fitting-in-eve-online) | Ekipman (E), solunda envanter ve dizilimler, deneme modu |
| [Eksik modüller tek düğmeyle alınır](https://www.eveonline.com/news/view/fitting-simulation-virtual-ship-fitting-in-eve-online) | Kayıtlı dizilimde aynısı |
| [İstasyonda bedava başlangıç gemisi alınır](https://wiki.eveuniversity.org/Corvettes) | "Çaylak Al" |
| [Yok olan geminin eşyaları %50 olasılıkla düşer](https://forums.eveonline.com/t/ship-inventory-dropped-after-death/283084) | Enkaz |
| [Sigorta yalnızca gemiyi öder, modül ve yükü ödemez](https://wiki.eveuniversity.org/Insuring_your_ship) | Aynısı |

**Ayrılanlar ve nedenleri:**

| EVE Online'da | Bizde | Neden |
| --- | --- | --- |
| İstasyona girilir (dock) | 70 m'lik güvenli bölgede durmak yeter | Oyunda kenetlenme yok |
| [Varlıklar'dan uzaktan satış emri verilir](https://wiki.eveuniversity.org/Managing_Your_Assets) | Satış yalnızca bulunulan istasyonda | Oyuncu pazarı gelince birlikte düşünülür |
| [Depo m³ ile ölçülür](https://wiki.eveuniversity.org/Hauling) | Birimle | Hammadde ve depolar zaten birimle |
| Sigorta parayla alınır | Bedava ve kendiliğinden | Bugünkü oyun kuralı |
| [Nakliye oyunculara sözleşmeyle yaptırılır](https://wiki.eveuniversity.org/Moving_your_items) | Şimdilik yok | Üsler arası yol ~1 dakika; oyuncu pazarıyla birlikte gelebilir |
