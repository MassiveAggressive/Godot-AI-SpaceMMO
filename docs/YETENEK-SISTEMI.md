# Yetenek Sistemi: Kullandıkça Gelişme (plan taslağı)

Durum: taslak, birlikte incelenecek (2026-12-21). İstek: `Prompt.md`, 21 Aralık. Bütün sayılar taslaktır, ilk denemelerden sonra ayarlanır.

## 1. İstenen

- Oyundaki her şeyi satın almak ve kullanmak bir yetenek ya da o yeteneğin belli bir seviyesini ister: gemiler, silahlar, cephane, dronlar, pet ve modülleri, ekstralar, formasyonlar, özellikler. EVE Online'daki gibi.
- EVE'den farkı: yetenekler zamanla değil, **kullanarak** gelişir. Lazer kullanan Lazer'de, maden kazan Madencilik'te, bir gemiyle uçan o geminin hattında ilerler.
- Oyuncu her hattın en zayıf hâliyle başlar. Bir hattı kullandıkça o hattın üst modelleri ve daha iyi pasif ve aktif özellikler açılır.
- Aynı eşyayı sürekli kullanmak o eşyanın kendisini de geliştirir.
- Oyuncu yolunu donanımıyla seçer. Savaş için dizilen gemi savaştıkça silah ve savunma hatlarında ilerler. Madencilik için dizilen gemi kazdıkça madencilikte ilerler: farklı madenlere ve farklı madencilik türlerine özel eşyalar açılır, tek seferde kazılan miktar artar.
- Gemi hatları: başlangıç gemileriyle uçtukça aynı hattın üst gemileri ve özellikleri açılır.
- **Öncelik savaş.** Oyunun mantığı önce savaş yolunun üstüne kurulur, madencilik sonra gelir.

## 2. Bugün olan

- 6 yetenek ve 3 dal var (Savaş, Madencilik, Mühendislik; `Shared/Progression`). Dal puanı yaparak kazanılır: 25 yaratık, 100 birim hammadde ya da 3 yükseltme 1 puandır. Puanlar elle harcanır. Her yeteneğin 5 seviyesi var.
- Eşya, gemi, dron, cephane, pet ve formasyonlar yalnızca parayla alınır, hiçbir kilit yok.
- Eşya, dron, pet ve gemi yükseltmeleri kredi ya da Eter'le yapılır (eşyalar 5, pet 10 seviye).
- Her hatta 2–4 model var: LZ-1..3 ve EL-1, KJ-1..3 ve EK-1, HJ-1, HJ-2 ve EH-1, roketatarlar, mayın bırakıcılar, 2 dron. Gemiler hatlara ayrılmamış, fiyata göre sıralı (Çaylak → Amiral).
- Madencilik yalnızca 5-3'teki kristallerden ibaret: kristale basılır, üstünde beklenir, eşya gerekmez.
- Pilot seviyesi (XP) yalnızca gösterilir.

Yeni sistem bunların çoğunu değiştirir. Değişiklik büyük olduğu için kendi dalında yapılır (bkz. 14).

## 3. Temel fikir

Dört katman:

1. **Yetenekler (pilota ait).** Her hattın bir yeteneği var: Lazer, Kalkan, Roketatar, Dron, Madencilik… Hattın eşyaları kullanıldıkça yetenek deneyim toplar. Eşik geçilince kendiliğinden seviye atlar (0–5). Her seviye iki şey verir: hattın üst modellerinin kilidini açar ve hattın bütün eşyalarına küçük bir pasif bonus verir.
2. **Gemi yetenekleri (gemi türüne ait).** Her gemi türünün kendi yeteneği var: Çaylak, Mızrak, Kale… O gemiyle uçarken kazanılan deneyimin bir kısmı geminin yeteneğine de yazılır. Seviyeler hattaki sonraki gemiyi açar ve o gemiye özel bonus verir. EVE'deki gemi bonusları gibi: "Mızrak: seviye başına +%3 lazer hasarı".
3. **Eşya deneyimi (her eşyanın kendisine ait).** Takılı eşya kullanıldıkça kendi deneyimini toplar ve yükseltme seviyeleri bu deneyimle açılır. İstekteki "aynı eşyayı kullandıkça o eşya gelişir" kısmı budur.
4. **Aktif beceriler.** Belli seviyelerde açılır, hızlı erişim çubuğundan bekleme süresiyle kullanılır (ör. Lazer 3: Aşırı Yük).

Bunlara ek olarak **uzmanlıklar** var: bir hat en üst seviyeye (5) gelince o hatta ilerlemeye devam etmenin yolu, hattın "ikinci katı".
- **Hat 5. seviyeye gelince:** son pasif bonus gelir, hattın bugünkü en üst modeli (Eter eşyası, ör. EL-1) açılır ve uzmanlık yeteneği 0. seviyeden açılır (ör. Lazer 5 → Lazer Uzmanlığı).
- **İlerleme:** ayrı bir iş gerekmez. Hat 5 olduktan sonra o hattın eşyalarıyla kazanılan deneyim uzmanlığa yazılır. Zorluk 3 olduğu için temel yetenekten üç kat yavaştır (toplam eşikler kabaca 300, 1.800, 9.000, 45.000, 180.000).
- **Verdikleri:** katalog genişleyince (Adım 4) bugünkü Eter eşyalarının üstüne eklenecek modeller; daha güçlü pasif bonuslar (ör. seviye başına +%3 lazer hasarı); belki aktif becerinin güçlü bir hâli. İlk sürümde yeni model olmadığı için uzmanlık yalnızca bonus verir.
- **Tek uzmanlık mı, seçimli mi:** karar bekliyor (karar 12).

Kurallar:
- Yetenekler hiç düşmez. Eşya satmak ya da gemi değiştirmek yeteneği etkilemez.
- Kilit sunucuda iki yerde denetlenir: satın almada ve kullanımda. Kullanım şunlardır: eşyayı takmak, gemiyi etkin etmek, cephaneyi seçmek, pet modülünü seçmek. Gereksinimi karşılanmayan takılı bir eşya iş görmez, gemi değerlerine eklenmez. Göç (bkz. 11) bunun olmasını önler.
- Para kalır: yetenek kilidi açar, eşya yine kredi ya da Eter'le alınır.

## 4. Deneyim nereden gelir

Temel ilke: yetenek, o hattın eşyası **gerçekten iş gördüğünde** deneyim kazanır.

Hasarla kazanılan deneyim yaratığın gücüne göre ölçeklenir. Yaratığın toplam canının (gövde + kalkan) yüzde kaçını o hattın eşyasıyla aldıysan, yaratığın deneyim değerinin (`XpReward`) o oranının yüzde biri o yeteneğe yazılır. Örnekler:
- Ikarus'u yalnızca lazerle öldürmek Lazer'e 6, Spartakus 30, Attila 160 deneyim verir.
- Yarısını roketle aldıysan deneyim Lazer ile Roketatar arasında ikiye bölünür.
- Güçlü donanım daha hızlı öldürdüğü için deneyimi hızlandırır ama bir yaratıktan alınacak toplamı artırmaz.

| Yetenek | Deneyim kaynağı |
|---|---|
| Lazer | Lazerlerin yaratıklara verdiği hasar (yukarıdaki ölçekle) |
| Roketatar, Çoklu Roketatar | Kendi roketlerinin verdiği hasar |
| Mayın | Mayınların yaratıklara verdiği hasar; yavaşlatıcı mayında yavaşlatılan yaratıklardan küçük bir pay |
| Kalkan | Kalkanın yaratık vuruşlarından emdiği hasar. Her vuruş: vuran yaratığın değerinin binde biri × vuruşun kalkana giden payı |
| Motor (Hız) | Savaştayken (son 10 sn'de saldırdıysan ya da saldırıya uğradıysan) güvenli bölge dışında uçulan mesafe: 300 m başına 1 × haritanın kademesi |
| Dron | Dronlara takılı eşyalar kendi hatlarına (Lazer, Kalkan) deneyim verirken aynı miktar Dron'a da yazılır |
| Pet | Petin yaratıklara verdiği hasar (lazer ve kamikaze) ve topladığı birimler; petteki lazerler dronlardaki gibi Lazer'e de yazar |
| Navigasyon | Kapıdan atlamak (aynı kapı saatte en fazla 6 kez sayılır) ve bir haritaya o gün ilk kez girmek |
| Ganimet Toplama | Toplanan yaratık kutusu birimleri (bugünkü gibi) |
| Madencilik yetenekleri | Kazılan birimler × madenin kademe değeri |
| Mühendislik | Yükseltmeler (bugünkü gibi) |
| Gemi yetenekleri | O gemiyle uçarken kazanılan bütün yetenek deneyiminin yarısı. Gemi tek başına deneyim üretmez: boşta durmak ya da dönüp durmak işe yaramaz. |
| Serbest deneyim | Görev ödülleri. Oyuncu açık olan herhangi bir yeteneğe yatırır. |

**Sayılmayanlar.** Kötüye kullanmayı önler. Hepsi sunucuda tek bir kuralda durur:
- Oyunculara verilen hasar ilk sürümde sayılmaz (karar 8).
- Kendi petine ateş etmek, kendi mayınına basmak, radyasyon ve güvenli bölge sayılmaz.
- Bir yaratıktan alınan deneyim, yaratığın toplam canını geçemez. Kalkanı dolan bir yaratığı sonsuza kadar dövmek işe yaramaz.
- Gri yaratık kuralı (karar 11): yaratığın kademesi yeteneğin çok altındaysa deneyim azalır. Ör. seviye 3'ten sonra 1. ve 2. kademe yaratıklar yarım, seviye 5'te çeyrek deneyim verir.
- Mesafe yalnızca savaşta sayılır; güvenli bölgede dönüp durmak işe yaramaz.

## 5. Seviye eğrisi (taslak)

Her yeteneğin bir zorluk çarpanı var: temel yetenekler 1, gelişmiş yetenekler 2, uzmanlıklar 3. Gemilerin çarpanı kademelerine göredir. Toplam deneyim eşikleri (zorluk 1):

| Seviye | Toplam deneyim | Bir önceki seviyeden sonra, yalnızca lazerle |
|---|---|---|
| 1 | 100 | ~17 Ikarus (başlangıçta ~5 dk) |
| 2 | 600 | ~40 Hermes |
| 3 | 3.000 | ~80 Spartakus |
| 4 | 15.000 | ~160 Atalanta |
| 5 | 60.000 | ~280 Attila |

Bütün eşikler ve kaynak çarpanları tek bir yerde (`SkillCatalog`) durur. Ayar, sunucu kaydına yazılan "saatte kazanılan deneyim" ölçümleriyle yapılır. Test için `--dev` sunucuya bir deneyim çarpanı konur ve `TEST-NOTLARI.md`'ye yazılır.

## 6. Kilitler (taslak)

### Silahlar, savunma ve cephane

Cephanenin ayrı yeteneği yok, silahının yeteneğine bağlıdır (karar 6).

| Hat (yetenek) | 0 (başlangıç) | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Lazer | LZ-1, Standart | LZ-2, Yoğun | | LZ-3, Plazma | EL-1 |
| Kalkan | KJ-1 | KJ-2 | | KJ-3 | EK-1 |
| Motor | HJ-1 | | HJ-2 | | EH-1 |
| Roketatar | RA-1, R-1 | R-2 | RA-2 | R-3 | ER-1 |
| Çoklu Roketatar | ÇR-1, Ç-1 | Ç-2 | ÇR-2 | Ç-3 | EÇ-1 |
| Mayın | MB-1, Patlayıcı | Yavaşlatıcı | MB-2 | | |
| Navigasyon | | IŞ-1 Işınlayıcı | | | |

Bugün hatlarda az model olduğu için 1. ve 3. seviyelerin çoğu yalnızca pasif bonus veriyor. Katalog genişleyince (Adım 4) her seviye bir model açar; bugünkü Eter eşyalarının üstüne eklenecek modelleri uzmanlıklar açar.

### Dron, pet, formasyon

- **Dron:** Dron sayısının sınırı yeteneğe bağlıdır: 0. seviyede 2 dron, her seviye +2 (4. seviyede 10). 5. seviye dronlardaki eşyalara +%5 verir. Kıvılcım 0. seviyede, Nöbetçi 3. seviyede açılır. Standart formasyon herkesindir; öbür 12 formasyon Dron 1–5 arasına dağıtılır.
- **Pet:** Pet 0. seviyede açılır (başlangıç setinde var). Petin yükseltme seviyesi en fazla Pet yeteneğinin 2 katı olabilir (5'te 10). Modüller: Savunma 0, Toplama Pet 2, Kamikaze Pet 4.

## 7. Gemi hatları (taslak)

Üç hat. Her hattın ilk gemisi başlangıçta verilir:

```
Saldırı:    Çaylak ──(Çaylak 3)──► Mızrak ──(Mızrak 4)──► Şahin ──(Şahin 5 + Titan 3)──► Amiral
Savunma:    Kale ──(Kale 4)──► Titan ──► (ileride)
Madencilik: Kazıcı* ──(Kazıcı 3)──► Cevher* ──(Cevher 4)──► Rafineri*        (* yeni gemiler, adlar taslak)
```

- Kale bugün 50.000'lik orta bir gemi. Savunma hattının ilk gemisi olunca değerleri Çaylak düzeyine indirilir: daha yavaş, daha çok gövde ve jeneratör, daha az lazer.
- Amiral iki hattın ustalığını ister, EVE'deki ön koşul zinciri gibi.
- Gemi yeteneklerinin seviye bonusları geminin rolünü güçlendirir:
  - Çaylak: seviye başına +%2 lazer hasarı ve hız.
  - Mızrak, Şahin, Amiral: +%3 lazer hasarı.
  - Kale, Titan: +%4 kalkan ve gövde.
  - Madencilik gemileri: +%8 maden verimi, +%5 depo.
- Bugünkü gemi yükseltmesi (krediyle 5 seviye, seviye başına +%10 gövde, +%2 hız) gemi yeteneğine dönüşür (karar 4). Gemi parayla değil, uçarak gelişir.
- Yeni gemilerin modelleri gelene kadar geçici gövdeyle görünür.

## 8. Başlangıç seti

Yeni pilot her hattın en zayıf hâline sahip başlar (karar 5):
- Gemiler: Çaylak ve Kale. Kazıcı, madencilik adımında eklenir.
- Eşyalar: 2 LZ-1, 2 KJ-1, 1 HJ-1, RA-1, ÇR-1, MB-1. Madencilik gelince bir de ML-1 Maden Lazeri.
- Cephane: 10.000 Standart (bugünkü gibi), 100 R-1, 100 Ç-1, 10 Patlayıcı Mayın.
- 1 Kıvılcım dron ve pet (seviye 0, Savunma modülüyle).
- Bütün yetenekler 0.

Çaylak savaşa dizili gelir. Oyuncu Kale'yi (ve sonra Kazıcı'yı) kendi dizer.

## 9. Pasif ve aktif özellikler (taslak)

**Pasif bonuslar** (seviye başına):

| Yetenek | Seviye başına |
|---|---|
| Lazer | +%2 lazer hasarı; ıskaların beşte biri gider (bugünkü Lazer Hassasiyeti) |
| Roketatar | +%3 roket hasarı; ıskaların beşte biri gider (bugünkü Roket Hassasiyeti) |
| Çoklu Roketatar | Salvo %3 hızlı dolar |
| Mayın | +%5 mayın hasarı, bekleme %4 kısa |
| Kalkan | +%3 kalkan puanı |
| Motor | +%1 hız |
| Dron | +2 dron (bkz. 6) |
| Pet | +%5 pet gövdesi ve kalkanı |
| Navigasyon | Kapı beklemesi ve ışınlanma süresi %10 kısa |
| Ganimet Toplama | Kutulardan %10 fazla birim (bugünkü) |
| Eşya ve Gemi Mühendisliği | Yükseltmeler %8 ucuz (bugünkü) |
| Madencilik yetenekleri | +%10 verim (bugünkü Kristal Madenciliği gibi) |

**Aktif beceriler.** Hızlı erişim çubuğunda yeni bir "Yetenekler" kategorisinde durur. Bekleme süreleri sunucuda tutulur ve harita değişiminde `ShipCarry` ile taşınır.

| Açan | Beceri | Etki | Bekleme |
|---|---|---|---|
| Lazer 3 | Aşırı Yük | 8 sn lazer hasarı +%25 | 90 sn |
| Kalkan 3 | Kalkan Yenileme | Anında azami kalkanın %30'u | 120 sn |
| Motor 3 | Ani Hız | 5 sn hız +%50 | 60 sn |
| Roketatar 4 | Hızlı Dolum | Roketatarlar anında dolar | 120 sn |
| Dron 4 | Dron Odağı | 10 sn dronlardaki lazerler +%30 | 120 sn |
| Madencilik 3 | Derin Kazı | 20 sn maden verimi ×2 | 180 sn |

İleride: 3. ve 5. seviyede iki özellikten biri seçilir, böylece aynı hatta farklı oyun tarzları çıkar. İlk sürümde yok.

## 10. Madencilik (savaştan sonra)

Bugünkü kristal toplama (bas, üstünde bekle) madenciliğin yalnızca küçük bir parçası. İstenen madencilik donanımla yapılır:

- **Her kademede maden alanları.** f-1'den itibaren asteroit alanları olur. Her kademenin kendi cevherleri var; kademe yükseldikçe cevherler değerlenir. 5-3'teki korsan kristalleri kalır.
- **Madencilik türleri ve araçları.** Her türün kendi araç hattı ve yeteneği var:
  - Cevher kazısı (asteroitler): ML-1..ML-4 Maden Lazeri.
  - Kristal kesimi (kristaller): KK-1..KK-3 Kristal Kesici.
  - Gaz toplama (gaz bulutları, daha sonra): GT-1..GT-2 Gaz Toplayıcı.

  Her araç kendi türünde tam verimle çalışır; öbür türlerde ya yarım verimle çalışır ya da hiç çalışmaz. Üst modeller belli cevherlere özeldir (ör. "Ametist Kesici": Ametist'te +%50).
- **Araçlar lazer slotuna takılır.** Madencilik için dizilen gemi daha az silah taşır. Bu, savaş ile madencilik arasında gerçek bir seçim yaratır. İki konfigürasyon tam buna yarar: 1 savaş, 2 maden.
- **Kazma, savaşa benzer.** Asteroide basılır, gemi menzile girer, araçlar döngü döngü çalışır ve her döngüde birimler depoya gider. Asteroidin miktarı tükenir, alan yavaş yavaş yenilenir. Sunucuda asteroit, canı miktarı kadar olan bir hedef gibi işler; hedefleme ve ateş kodunun çoğu yeniden kullanılır.
- **Gelişme.** Madencilik yetenekleri verimi (tek döngüde daha çok birim) ve döngü hızını artırır, üst araçları ve maden gemilerini açar.
- **Ekonomideki yeri (karar 9).** Cevherler istasyonda krediye satılır. Bir kısmı rafine edilip güçlendirme hammaddelerine (Neon, Titanyum…) dönüşür. Böylece madenci savaşçının ihtiyacını karşılar.
- **Tehlike.** Alanlar yaratıklı haritalarda olur; madenci pet ve dronlarla korunur.

## 11. Bugünkü sistemle ilişki ve eski pilotlar

- 6 eski yetenek yenilerinin içine girer: Lazer Hassasiyeti Lazer'in pasifi olur, Kristal Madenciliği Madencilik'e katılır, öbürleri de böyle. Seviyeleri deneyime çevrilir.
- Dal puanları kalkar; harcanmamış puanlar serbest deneyim olur. Görev ödüllerindeki yetenek puanı da serbest deneyim olur.
- `SkillType` değerleri kayıtlarda adlarıyla durduğu için eski adlar silinmez; yalnızca okunup taşınır.
- Eşya ve dron yükseltmeleri kredi ister, ayrıca eşyanın kendi deneyimini de ister (karar 3).
- Pilot seviyesi (XP) bugünkü gibi kalır, kilitlerde kullanılmaz.
- **Eski pilotlar (karar 7).** Yüklenirken bir kez, sahip oldukları her şeyin gerektirdiği seviyeler verilir (o seviyenin eşiği kadar deneyim). Böylece hiçbir eşya ya da gemi kullanılamaz hâle gelmez. Gemi yükseltme seviyeleri gemi yeteneğine çevrilir.

## 12. Teknik tasarım

### Ortak kod (`Shared/Progression`)
- `SkillType`: yeni değerler eklenir, eskiler kalır.
- `SkillCatalog`: her yeteneğin şunları tutar:
  - adı ve grubu (Silahlar, Savunma, Destek, Madencilik, Mühendislik, Gemiler, Uzmanlıklar),
  - zorluğu ve ön koşulları (ör. Lazer Uzmanlığı ← Lazer 5),
  - seviye başına pasif etkileri ve açtığı aktif beceri.

  Seviye eşikleri de burada durur.
- `SkillState`: yetenek başına deneyim (`Xp`); seviye deneyimden hesaplanır. Serbest deneyim ve göç sürümü (`Version`) de burada.
- `SkillRules`: `AddXp` (seviye atlandıysa bunu döner), `SpendFreeXp`, `Meets`.
- `Requirements` (yeni): her şeyin gereksinimi tek tabloda.
  - `For(ItemType)`, `For(ShipType)`, `For(DroneType)`, `For(AmmoType)`, `For(PetModule)`, `For(FormationType)`; petin seviyesi ve dron sayısı.
  - Tersi: `Unlocks(yetenek, seviye)`. Arayüz "sonraki seviye neyi açar"ı buradan okur.
- `LoadoutMath`: pasif bonuslar gemi değerlerine burada eklenir; sunucu ve istemci aynı sonucu bulur.

### Sunucu
- `HangarRules` şunları denetler: satın alma, takma, gemiyi etkin etme, cephane, roket ve mayın seçme, pet modülü seçme. Yeni hata: `HangarError.SkillTooLow` ("Lazer 3 gerekir").
- `Map`, deneyim kaynaklarını ve "sayılmaz" kurallarını tek yerde tutar. Kaynaklar: lazer isabeti, roket isabeti, mayın, kalkanın emdiği hasar, savaşta uçuş, pet, toplama, kazı. Deneyim pilotun bellekteki hangarına yazılır; veritabanına bugünkü gibi 30 sn'de bir gider.
- Deneyim her atışta değişir; her değişikliği ayrı paketle yollamak trafiği boşa harcar. Bu yüzden deneyim pilot başına toplanır ve değişenler saniyede bir tek pakette gider. Seviye atlama hemen gider.
- Aktif becerilerin bekleme ve etki süreleri `ShipCarry`'ye (ve `ShipCarryTests`'e) eklenir.
- Seviye atlamalar ve dengeleme için saatlik deneyim ölçümü sunucu kaydına yazılır.

### İstemci
- **Yetenekler penceresi (V)** yeniden yapılır: gruplar, her yetenekte seviye ve deneyim çubuğu, sonraki seviyenin açtıkları. Serbest deneyim buradan yatırılır.
- **Mağaza:** kilitli kartta kilit ve gereksinim görünür ("Lazer 3 · 1.240 / 3.000"); Satın Al kapalıdır.
- **Hangar:** kilitli eşya takılmaz, ipucunda gereksinimi yazar. Gemiler sayfasında gemi yetenekleri ve hattaki sonraki gemi görünür.
- **Yükseltme penceresi:** eşya deneyimi çubuğu.
- **Kazanç satırı:** seviye atlamalar yazılır ("Lazer 3. seviye: LZ-3 açıldı"); Seyir Defteri'ne de geçer. Her küçük deneyim kazancı yazılmaz.
- **Hızlı erişim:** "Yetenekler" kategorisi (aktif beceriler).

### Protokol ve testler
- Yeni paketler gelir (deneyim güncellemesi, beceri kullanımı). `NetConfig.ProtocolVersion` artar, gidiş-dönüş testleri eklenir.
- Test edilecekler:
  - eşikler ve gereksinimler;
  - göç: eski bir kayıt doğru seviyelere çevrilmeli ve hiçbir eşya kilitlenmemeli;
  - "sayılmaz" kuralları (ör. kendi petine ateş deneyim vermez);
  - sunucu denetimleri;
  - `ShipCarry`.

## 13. Riskler

- **Kayıt bozulması.** 21 Aralık'ta `eve-fitting` dalının sunucusu tanımadığı her şeyi atıp pilot kayıtlarını bozmuştu. Bu değişiklik de hangarın neredeyse her yerine dokunuyor. Envanter koruması artık var (kayıt geçmişi, sürüm koruması): göç yanlış giderse her pilot paneldeki "Kayıt geçmişi"nden bir önceki kaydına döndürülebilir.
- **Fazla tekrar (grind).** Kilitler ilerlemeyi yavaşlatır; eşikler çok yüksekse oyun sıkıcı olur. Değerler tek yerde durur ve ölçümle ayarlanır.
- **Az model.** Hatlarda 2–4 model var, bu yüzden 1. ve 3. seviyeler yalnızca pasif bonus veriyor. Kilitlerin heyecanlı olması için hat başına ~5 model gerekir (Adım 4).
- **Anlaşılırlık.** Oyuncu neyin neyi açtığını görmezse sistem görünmez kalır. Mağaza ve Yetenekler penceresi bunu açıkça göstermeli.
- **Madencilik çok içerik ister:** harita içerikleri, gemiler, araçlar. Bu yüzden savaştan sonraya kalır.

## 14. Yol haritası

Her adımın sonunda oyun oynanabilir. Hepsi tek dalda (`yetenek-sistemi`) yapılır ve adım adım commit'lenir. Onaylanınca `main`'e birleştirilir.

0. **Hazırlık.** ✅ (2026-12-21)
   - `konfigurasyonlar` dalı `main`'e birleştirildi.
   - Envanter koruması yapıldı (kayıt geçmişi, sürüm koruması, bilinmeyen veriyi atmama).
   - Yeni dal, kod yazmaya başlanınca `main`'den açılır. Göç `HangarState.CurrentSchemaVersion`'ı artırır.
1. **Çekirdek: deneyim ve kilitler (savaş).** Sonunda yeni pilot zayıf başlar ve savaştıkça yeni şeyler açar. İçeriği:
   - Deneyim tutan `SkillState`.
   - Savaş hatlarının yetenekleri: Lazer, Kalkan, Motor, Roketatar, Çoklu Roketatar, Mayın, Dron, Pet, Navigasyon. Bugünkü gemilerin yetenekleri.
   - Bütün mevcut eşya, cephane, dron, pet, formasyon ve gemiler için `Requirements` tablosu ve sunucu denetimleri.
   - Deneyim kaynakları ve "sayılmaz" kuralları.
   - Başlangıç seti ve eski pilotların göçü.
   - Arayüz: Yetenekler penceresi, mağaza ve hangarda kilitler, seviye atlama yazısı.
2. **Pasif bonuslar ve gemi hatları.**
   - Seviye başına bonuslar (eski 6 yeteneğin etkileri dahil) ve gemi yeteneklerinin bonusları.
   - Gemi hattı ön koşulları (Amiral ← Şahin 5 + Titan 3).
   - Gemi yükseltmesinin gemi yeteneğine dönüşmesi.
   - Kale'nin savunma hattının ilk gemisi olarak yeniden dengelenmesi.
   - Sunucu kaydına dengeleme ölçümleri (saatte deneyim).
3. **Eşya deneyimi.** Her eşyanın kendi deneyimi olur; yükseltme seviyeleri deneyimle açılır. Yükseltme penceresinde deneyim çubuğu.
4. **Katalog genişletme.** Her hatta ~5 model ve uzmanlık yetenekleri (Lazer Uzmanlığı…); en üst modelleri uzmanlıklar açar. Boş kalan 1. ve 3. seviyeler de bir model açar.
5. **Aktif beceriler.** Altı beceri, hızlı erişimde "Yetenekler" kategorisi, `ShipCarry`.
6. **Madencilik.**
   - Asteroit alanları ve cevherler.
   - Maden Lazeri ve Kristal Kesici hatları, madencilik yetenekleri.
   - Madencilik gemileri hattı.
   - Cevherin satışı ve rafine edilmesi.
   - Gaz toplama ayrıca, sonra.
7. **Sonra:** oyuncu savaşından sınırlı deneyim, 3. ve 5. seviyede özellik seçimi, gaz toplama.

## 15. Karar bekleyenler

Her birinin yanında önerim var; uygun bulmadıklarını birlikte değiştiririz.

1. **Seviye nasıl atlanır?**
   - Öneri: deneyim dolunca kendiliğinden. İstekteki "kullandıkça"ya en yakını budur.
   - Seçenek: deneyim puana dönüşür, oyuncu puanı harcar (bugünkü gibi). Daha çok seçim verir ama "kullandıkça" hissi zayıflar.
2. **Kaç seviye?** Öneri: 5 seviye ve uzmanlıklar. Seçenek: 10 seviye; ödüller daha küçük ama daha sık gelir.
3. **Eşyanın kendi deneyimi olsun mu, yükseltmeler ona bağlansın mı?** Öneri: evet (Adım 3).
4. **Gemi yükseltmesi gemi yeteneğine dönüşsün mü?** Yani gemi parayla değil, uçarak gelişsin mi? Öneri: evet.
5. **Başlangıç seti:** her hattın en zayıfı (dron ve pet dahil), gemilerde her hattın ilk gemisi mi? Öneri: evet.
6. **Cephane kilidi silahın yeteneğine mi bağlı?** Ayrı bir cephane yeteneği olmaz. Öneri: evet.
7. **Eski pilotlar:** sahip olduklarına yetecek seviyeler mi verilsin, herkes sıfırdan mı başlasın? Öneri: seviyeler verilsin. Şu an yalnızca test pilotları olduğu için sıfırlamak da mümkün.
8. **Oyunculara verilen hasar deneyim versin mi?** Öneri: ilk sürümde hayır; sonra hedef başına sınırlı olarak.
9. **Madenciliğin ekonomideki yeri:** cevher krediye mi satılsın, güçlendirme hammaddesine mi dönüşsün, ileride üretimde (crafting) mi kullanılsın? Öneri: ilk ikisi; üretim sonra. Adım 6'da kesinleşir.
10. **Gemi hatları (bölüm 7) uygun mu?** Kale savunma hattının ilk gemisi olsun mu? Madencilik gemilerinin adları ne olsun?
11. **Gri yaratık kuralı olsun mu?** Yeteneğin çok altındaki yaratıklar daha az deneyim verir. Öneri: evet, yumuşak bir hâliyle.
12. **Her hatta tek uzmanlık mı, iki uzmanlıktan seçim mi?** (Kullanıcı sonra karar verecek.)
    - Tek uzmanlık: hat 5 olunca ör. Lazer Uzmanlığı açılır. Basit ve anlaşılır.
    - İki uzmanlık, biri seçilir: ör. Ağır Lazer (daha çok hasar, daha yavaş atış) ya da Hızlı Lazer (daha az hasar, hızlı atış, daha iyi isabet). Aynı hatta farklı oyun tarzları çıkar. İkisi de alınabilir ama ikincisi çok daha yavaş ilerler.
    - Öneri: ilk sürümde tek uzmanlık, seçimli uzmanlıklar katalog genişleyince.
