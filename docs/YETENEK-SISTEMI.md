# Yetenek Sistemi: Kullandıkça Gelişme (plan taslağı)

Durum: taslak, dördüncü tur (2026-12-22). Sisteme geçince **ilk yapılacak işler bölüm 22'de**. İstekler ve kararlar: `Prompt.md`, 21 ve 22 Aralık. Yol haritasının bütün adımları (0–8) yapıldı (bölüm 19). Bütün sayılar taslaktır, ilk denemelerden sonra ayarlanır.

## 1. İstenen

- Oyundaki her şeyi satın almak ve kullanmak bir yetenek ya da o yeteneğin belli bir seviyesini ister: gemiler, silahlar, cephane, dronlar, pet ve modülleri, formasyonlar. EVE Online'daki gibi.
- EVE'den farkı: yetenekler zamanla değil, **kullanarak** gelişir. Lazer kullanan Lazer'de, kalkanı vurulan Kalkan'da, bir gemiyle uçan o geminin yeteneğinde ilerler.
- Oyuncu her hattın en zayıf hâliyle başlar. Bir hattı kullandıkça o hattın üst modelleri açılır. Aynı eşyayı sürekli kullanmak o eşyanın modelini de geliştirir.
- Deneyim dolunca yetenek kendiliğinden seviye atlar. Her yeteneğin 5 seviyesi var.
- **Aktif yetenek ve tetiklenen özellik yok.** Yetenekler yalnızca sürekli işleyen pasif bonuslar verir.
- **Eşyayı parayla yükseltme kalkar.** Eşyalar kullanıldıkça güçlenir (model ustalığı).
- **Silah düzeni değişir.** Roketatarın ayrı yuvası olmaz: lazer gibi silah yuvalarına istenildiği kadar takılır. Dolan roketler hepsi birden, kendiliğinden atılır. Çoklu roketatar ve mayın bırakıcı kalkar. Space boşa çıkar.
- **Sadeleşen donanım:** iki konfigürasyon, jeneratörler ve ekstra yuvaları kalkar. Can, kalkan ve hız geminin kendi değeridir (bölüm 22).
- **Daha büyük dünya:** 42 harita (fraksiyon başına 10, 6 tarafsız, 6 korsan), dallanan bağlantılar, tarafsız madencilik haritaları (bölüm 22).
- **Dronlar gemiler gibi:** kullandıkça gelişir, yeni modelleri açılır. Kullanılabilen dron sayısı ve modellerin yuva sayısı da artar.
- **Başta kapalı olanlar:** Roketatar, dronlar, pet ve madencilik oyunda durur ama şimdilik açılmaz. İlk açılışlarının nasıl olacağına kullanıcı sonra karar verecek (bölüm 8).
- **Gemilerde şimdilik savunma hattı yok.** Tek savaş zinciri var.
- Öncelik savaş. Madencilik sonra gelir.
- Sistem baştan başlar: şu an oyunda gerçek oyuncu yok.

## 2. Bugün olan

- 6 yetenek ve 3 dal var (Savaş, Madencilik, Mühendislik; `Shared/Progression`). Dal puanı yaparak kazanılır ve elle harcanır. Her yeteneğin 5 seviyesi var.
- Eşya, gemi, dron, cephane, pet ve formasyonlar yalnızca parayla alınır, hiçbir kilit yok.
- Eşya, dron, pet ve gemi parayla yükseltilir (Yükseltme penceresi, U). Mühendislik yetenekleri bu yükseltmeleri ucuzlatır.
- Gemilerde lazer, jeneratör, roketatar, çoklu roketatar, mayın bırakıcı ve ekstra yuvaları var. Roketatar, çoklu roketatar ve mayın bırakıcıdan birer tane takılır.
- Madencilik yalnızca 5-3'teki kristallerden ibaret: kristale basılır, üstünde beklenir, eşya gerekmez.
- Kalkan son hasardan 5 sn sonra saniyede %10, gövde 10 sn sonra saniyede %2 yenilenir.

## 3. Başka oyunlardan alınanlar

| Oyun | Nasıl çalışıyor | Bizim aldığımız |
|---|---|---|
| **EVE Online** | Yüzlerce yetenek, gruplara ayrılmış: Silahlar (Gunnery), Füzeler, Dronlar, Kalkan, Zırh, Navigasyon, Gemi Komutası, Elektronik, Mühendislik, Kaynak İşleme (madencilik)… Her grupta **ana yetenekler** (silahı açar: "Small Energy Turret") ve **destek yetenekleri** var (aynı silahın tek bir yönünü güçlendirir: atış hızı, menzil, isabet, hasar). Yeteneklerin ön koşulları var; zorluk çarpanı (rank) yeteneğin ne kadar uzun sürdüğünü belirler. Gemi yeteneklerinin seviye başına bonusları var. | Grup → ana yetenek → destek yeteneği yapısı, ön koşullar, zorluk çarpanı, gemi bonusları. Zamanla değil kullanarak öğrenme. |
| **Albion Online** | Yaparak öğrenme: bir eşyayı kullandıkça "şöhret" toplanır. Bu şöhret hattın üst kademesini açar (T4 → T5) ve **o eşya modelinin ustalığını** artırır: o modelin bütün kopyaları güçlenir. Aynı hattın modelleri birbirinin ustalığına biraz katkı verir. | **Model ustalığı:** parayla yükseltmenin yerini alır (bölüm 13). Bizim isteğimize en yakın oyun bu. |
| **World of Tanks** | Bir tankla oynamak o tankın deneyimini verir; deneyim, ağaçtaki sonraki tankı açar. Kazanılanın bir kısmı her şeye harcanabilen "serbest deneyim" olur. | Gemi ve dron modeli yetenekleri: uçtukça sonraki model açılır. Görev ödülleri serbest deneyim olur. |
| **Skyrim, RuneScape** | Bir şeyi yaptıkça o yetenek artar (kılıç sallamak kılıcı, büyü yapmak büyüyü). | Yeteneği nasıl kullandığın hangi destek yeteneğinin gelişeceğini belirler (bölüm 5). |

## 4. Yapı

Yetenekler **gruplara** ayrılır (Silahlar, Savunma, Navigasyon, Dronlar, Pet, Gemi Komutası, Toplama; sonra Madencilik). Bir grupta dört tür şey var:

1. **Ana yetenek (hat yeteneği).** Ör. Lazer, Roketatar, Kalkan. Hattın eşyaları iş gördükçe deneyim toplar ve eşik geçilince kendiliğinden seviye atlar (0–5). Hattın üst modellerini ve cephanesini açar, hattın bütün eşyalarına küçük bir pasif bonus verir. Kalkan, Motor ve Navigasyon'un eşyası yok: geminin kendi değerleri iş gördükçe gelişir ve yalnızca pasif bonus verirler.
2. **Destek yetenekleri.** Aynı hattın tek bir yönünü güçlendirir: menzil, isabet, dolum hızı, yenilenme… Hattı **nasıl** kullandığından öğrenir. Ör. uzaktan vuran Keskin Nişancı'yı, hareketli hedefi vuran Atış Kontrolü'nü geliştirir. Böylece iki lazerci farklı oynayınca farklı gelişir. Ana yeteneğin belli bir seviyesiyle açılır.
3. **Model yetenekleri (gemiler ve dronlar).** Her gemi ve dron modelinin kendi yeteneği var (Çaylak, Mızrak…; Kıvılcım, Nöbetçi…). O modelle iş gördükçe gelişir, hattaki sonraki modeli açar ve o modele bonus verir.
4. **Model ustalığı (eşyalar).** Her eşya modelinin pilota ait bir ustalığı var (LZ-1 ustalığı, RA-2 ustalığı…). O model kullanıldıkça gelişir ve o modelin bütün kopyalarını güçlendirir. Parayla yükseltmenin yerini alır (bölüm 13).

Kurallar:
- Her yetenek ve ustalık 0'dan 5'e çıkar. 5 en üst seviyedir; ötesi (uzmanlık) sonraya bırakılan fikirlerde (bölüm 21).
- Deneyim eşiği geçince seviye kendiliğinden atlar; elle puan harcanmaz.
- Yetenekler hiç düşmez. Eşya satmak ya da gemi değiştirmek yeteneği etkilemez.
- Kilit sunucuda iki yerde denetlenir: satın almada ve kullanımda (takmak, gemiyi etkin etmek, cephaneyi seçmek, pet modülünü seçmek). Gereksinimi karşılanmayan takılı bir eşya iş görmez.
- Para kalır: yetenek kilidi açar, eşya yine kredi ya da Eter'le alınır. Para artık yükseltmeye gitmez (bölüm 13).
- Bir **hattın açılması**: yetenek görünür olur ve 0. seviyeden başlar; hattın ilk modeli satın alınabilir. Açılmamış hatlar Yetenekler penceresinde kilitli görünür.

## 5. Yetenek listesi (ilk sürüm)

| Grup | Yetenek | Tür | Açılma | Deneyimi nereden | Ne verir |
|---|---|---|---|---|---|
| Silahlar | **Lazer** | ana | başta açık | Lazerlerin verdiği hasar | Lazer modelleri ve cephanesi; seviye başına +%2 lazer hasarı |
| Silahlar | Atış Kontrolü | destek | Lazer 1 | Hareket eden hedefe isabet eden lazer atışları | Lazer ıskalarının beşte biri gider (bugünkü Lazer Hassasiyeti) |
| Silahlar | Keskin Nişancı | destek | Lazer 2 | Menzilin %70'inden uzaktaki hedefe isabetler | +%3 lazer menzili |
| Silahlar | **Roketatar** | ana | ertelendi | Roketlerin verdiği hasar | Roketatar modelleri ve roketler; +%3 roket hasarı |
| Silahlar | Güdüm | destek | Roketatar 1 | Hedefe çarpan roketler | Roket ıskalarının beşte biri gider (bugünkü Roket Hassasiyeti) |
| Silahlar | Hızlı Dolum | destek | Roketatar 2 | Atılan roketler | Roketatarlar %3 hızlı dolar |
| Savunma | **Kalkan** | ana | başta açık | Kalkanın emdiği hasar | Geminin kalkanına +%3 |
| Savunma | Kalkan Yönetimi | destek | Kalkan 2 | Kalkanın kendiliğinden yenilediği puan | Kalkan %5 hızlı yenilenir, yenilenme %5 erken başlar |
| Savunma | Gövde Dayanımı | destek | Kalkan 1 | Gövdeye gelen hasar | +%2 gövde |
| Navigasyon | **Motor** | ana | başta açık | Savaştayken uçulan mesafe | Geminin hızına +%1 |
| Navigasyon | Navigasyon | ana | başta açık | Kapı atlayışları | Kapı beklemesi %10 kısa |
| Dronlar | **Dron Kontrolü** | ana | ertelendi | Dronlardaki eşyaların işi | Kullanılabilen dron sayısı (bölüm 10) |
| Dronlar | Kıvılcım, Nöbetçi, Muhafız | model | sırayla (bölüm 10) | O modeldeki dronların eşyalarının işi | Sonraki model; o modelin eşyalarına +%2 |
| Pet | **Pet Kontrolü** | ana | ertelendi | Petin hasarı ve topladıkları | Petin seviyesi, yuvaları ve modülleri (bölüm 11) |
| Gemi Komutası | Çaylak, Mızrak, Kale, Şahin, Titan, Amiral | model | sırayla (bölüm 9) | O gemiyle uçarken kazanılan bütün deneyimin yarısı | Sonraki gemi; o gemiye bonus |
| Toplama | Ganimet Toplama | ana | başta açık | Toplanan yaratık kutusu birimleri | Kutulardan %10 fazla birim |

**Sayılar:**
- 8 ana yetenek: Lazer, Roketatar, Kalkan, Motor, Navigasyon, Dron Kontrolü, Pet Kontrolü, Ganimet Toplama. Madencilik gelince 9 olur.
- 6 destek yeteneği.
- 6 gemi yeteneği ve 3 dron modeli yeteneği (Muhafız yeni bir dron; katalogla gelir).
- Toplam **23 yetenek**; Yetenekler penceresinde görünürler, ertelenenler kilitli.

Bunlara ek olarak her eşya modelinin ustalığı var: 7 model (4 lazer, 3 roketatar). Ustalık eşyanın bilgi kutusunda ve hangarda görünür. Madencilik yetenekleri madencilikle gelir (bölüm 15).

**Gruplara sonra eklenebilecek destek yetenekleri:**
- Silahlar: Ağır Atış (aynı hedefe uzun süre ateş), Cephane Tasarrufu (atışların bir kısmı cephane harcamaz).
- Navigasyon: Radyasyon Direnci (harita dışında daha geç hasar).
- Toplama: Depo Yönetimi (+depo).
- Oyunculara ya da yaratıklara karşı özel yetenekler: sonraya bırakılan fikirlerde (bölüm 21).

Bugünkü Mühendislik dalı kalkar: yükseltme olmayınca anlamı kalmıyor.

## 6. Deneyim nereden gelir

Temel ilke: yetenek, o hattın eşyası **gerçekten iş gördüğünde** deneyim kazanır. Verilen hasar, kime verildiğinden bağımsız olarak deneyim verir: yaratığa da, oyuncuya da, başka bir oyuncunun petine de.

**Hasarın değeri:** Hedefin toplam canının (gövde + kalkan) yüzde kaçını o hattın eşyasıyla aldıysan, hedefin deneyim değerinin o oranının yüzde biri o yeteneğe yazılır.
- Yaratıklarda deneyim değeri bugünkü `XpReward`'dır.
- Oyuncu gemilerinde ve petlerde gemi türünün bir deneyim değeri olur (`ShipCatalog`'da; taslak: geminin kademesine denk yaratıkların değeri kadar, Çaylak ≈ Hermes, Amiral ≈ Fenrir).

| Yaratık | Yalnızca lazerle öldürmek Lazer'e |
|---|---|
| Ikarus | 6 |
| Hermes | 12,5 |
| Spartakus | 30 |
| Atalanta | 75 |
| Attila | 160 |
| Fenrir | 300 |
| Ymir | 2.500 |

Boss 4 kat, uber 8 kat verir. Hasarın yarısını roketle aldıysan deneyim Lazer ile Roketatar arasında ikiye bölünür. Güçlü donanım daha hızlı öldürdüğü için deneyimi hızlandırır ama bir hedeften alınacak toplamı artırmaz.

Öbür kaynaklar:
- **Kalkan:** her vuruş (yaratıktan ya da oyuncudan), vuranın deneyim değerinin binde biri × vuruşun kalkana giden payı.
- **Motor:** savaştayken (son 10 sn'de saldırdıysan ya da saldırıya uğradıysan) güvenli bölge dışında uçulan her 300 m, 1 × haritanın kademesi.
- **Navigasyon:** her kapı atlayışı 5. Aynı kapı saatte en fazla 6 kez sayılır.
- **Destek yetenekleri:** deneyimi, ana yeteneğin kazandığının bir payı olarak alır; gemiye ayrıca pay yazılmaz. Hızlı Dolum atılan roketin isabet etse kazandıracağı kadar, Kalkan Yönetimi de geri dolan kalkan kaybedilirken Kalkan'a ne yazıldıysa o kadar alır. Pay yalnızca o yönden gelir: Keskin Nişancı, uzaktan isabet eden atışların Lazer deneyimine eşit deneyim alır.
- **Dronlar ve pet:** dronlara ve pete takılı silahlar kendi hatlarına (ör. Lazer) deneyim verirken aynı miktar Dron Kontrolü'ne (ya da Pet Kontrolü'ne) ve dronun model yeteneğine de yazılır.
- **Gemi yetenekleri:** o gemiyle uçarken kazanılan bütün yetenek deneyiminin yarısı. Gemi tek başına deneyim üretmez. Her olay bir kez sayılır: aynı hasarın Dron ya da Pet Kontrolü'ne de yazılması geminin payını artırmaz.
- **Model ustalığı:** o model ne kadar deneyim kazandırdıysa o kadar.
- **Serbest deneyim:** görev ödülleri. Oyuncu istediği açık yeteneğe yatırır.

**Sayılmayanlar** (kötüye kullanmaya karşı; hepsi sunucuda tek bir kuralda):
- Kendi petine ateş etmek, radyasyon ve güvenli bölge sayılmaz.
- Bir hedeften alınan deneyim hedefin toplam canını geçemez. Kalkanı dolan bir yaratığı ya da oyuncuyu sonsuza kadar dövmek işe yaramaz.
- Aynı oyuncudan (ve petinden) alınan deneyimin saatlik bir tavanı var (taslak: onu bir kez öldürmenin değerinin 3 katı). İki hesabın birbirini dövüp deneyim kasması böyle sınırlanır.
- Mesafe yalnızca savaşta sayılır.

## 7. Seviye eğrisi ve süreler

Her yeteneğin bir zorluk çarpanı var:
- ana yetenekler 1,
- destek yetenekleri 0,5,
- gemiler kademelerine göre (Çaylak 0,5, Mızrak 1, Kale 2, Şahin 3, Titan 5, Amiral 8),
- dron modelleri 1, 2, 3.

Eşikler, **hedef sürelerden** geri hesaplandı. Hedef süre, savaş odaklı bir pilotun, çoğunlukla o hattı kullanarak, kendi seviyesine uygun haritada aktif oynadığı süredir. Güçlü donanım ve güçlü yaratık deneyimi hızlandırdığı için eşikler her seviyede kabaca 5 katına çıkar.

| Seviye | Toplam deneyim (zorluk 1) | Hedef süre (ana yetenek) | Kabaca nerede |
|---|---|---|---|
| 1 | 250 | 15 dk | f-1, Ikarus |
| 2 | 1.500 | 1 sa | f-1/f-2, Hermes |
| 3 | 12.000 | 4 sa | f-3/f-4, Spartakus |
| 4 | 75.000 | 12 sa | f-4/4-1, Atalanta, Attila |
| 5 | 400.000 | 30 sa | f-5 ve ötesi |

Örnek hesap: Çaylak, 3 LZ-1 ve Standart cephaneyle saniyede ~140 hasar verir. Bir Ikarus'u (950 can) ~7 sn'de öldürür. Uçuşla birlikte dakikada ~3–4 Ikarus, Lazer'e dakikada ~20 deneyim eder, yani Lazer 1 ~15 dk'da gelir. Lazer 4 civarında Şahin, 9 LZ-3 ve Plazmayla Attila avlayan pilot dakikada ~300 deneyim alır. Süreler bu hızların ortalamasıdır.

Bütün eşikler ve kaynak çarpanları tek bir yerde (`SkillCatalog`) durur. Sunucu kaydına "saatte kazanılan deneyim" ölçümü yazılır ve ayar ona göre yapılır. Test için `--dev` sunucuya bir deneyim çarpanı konur (`TEST-NOTLARI.md`).

## 8. Kilitler ve açılma sırası

```
Başlangıç (açık): Lazer · Kalkan · Motor · Navigasyon · Ganimet Toplama · Çaylak
│
├─ Lazer 1 ──────► Atış Kontrolü
├─ Lazer 2 ──────► Keskin Nişancı
├─ Kalkan 1 ─────► Gövde Dayanımı
├─ Kalkan 2 ─────► Kalkan Yönetimi
└─ Çaylak 2 ─────► Mızrak ─► … (bölüm 9)

Ertelenen (oyunda var, şimdilik açılmaz): Roketatar · Dronlar (formasyonlar dahil) · Pet · Madencilik
```

- Başta açık hatlarda her şey o hattı kullandıkça açılır: modeller ve cephane hattın seviyesiyle, destek yetenekleri ana yeteneğin seviyesiyle, gemiler bir önceki geminin yeteneğiyle.
- **Ertelenen hatlar:** bu hatların ilk açılışı (neyle açılacakları ve nasıl kullanılmaya başlanacakları) kullanıcı sonra karar verince belirlenir. O zamana kadar oyunda durur, mağazada kilitli görünür ve alınamaz. Kodları yine yapılır (Adım 3'teki roketatarlar gibi) ve test sunucusunda (`--dev`) açık gelir ki denenebilsin.
- Açılınca hattın içindeki ilerleme bu plandaki gibidir: Roketatar seviyeleri modelleri, Dron Kontrolü dron sayısını (bölüm 10), Pet Kontrolü petin seviyesini (bölüm 11) belirler.
- Açılış hediyesi yok: yeni açılan model satın alınır.
- Hat ya da model açılınca ekranda ve Seyir Defteri'nde yazar ("Yeni model açıldı: LZ-2").

**Eşyaların kilitleri:**

| Hat (yetenek) | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Lazer | LZ-1, Standart | LZ-2 | LZ-3, Yoğun | LZ-4 | LZ-5, Plazma | EL-1 |
| Roketatar (açılınca) | RA-1, R-1 | RA-2 | R-2 | RA-3 | RA-4, R-3 | ER-1 |

- Cephanenin ayrı yeteneği yok, silahının yeteneğine bağlı.
- Harita adları bu belgenin süre ve senaryo tablolarında bugünkü dünyaya göredir; yeni haritalarla (bölüm 22) güncellenir.
- Adım 7'den beri silah hatlarının her seviyesi bir model ya da mühimmat açar. Bunun için LZ-2 ve LZ-3'ün kilidi 2 ve 4'ten 1 ve 2'ye, RA-2'ninki 3'ten 1'e indi.
- Formasyonlar: Standart herkesin. Öbür 12 formasyon, dronlar açılınca Dron Kontrolü 1–5 arasına dağıtılır.

## 9. Gemiler

Şimdilik tek hat var, savaş gemileri. Savunma hattı kurulmaz. Madencilik hattı madencilikle gelir (bölüm 15).

```
Çaylak ─(Çaylak 2)─► Mızrak ─(Mızrak 3)─► Kale ─(Kale 3)─► Şahin ─(Şahin 4)─► Titan ─(Titan 4)─► Amiral
```

- Bugünkü altı gemi fiyat sırasıyla tek zincire dizilir. Kale ve Titan zincirde ara basamaktır; değerleri zincirdeki yerlerine göre dengelenir, yalnızca savunma gemisi olarak kalmazlar.
- Her gemi yeteneği o gemiye seviye başına bonus verir: Çaylak ve Mızrak +%2 lazer hasarı ve hız; Kale ve Titan +%3 kalkan ve gövde; Şahin ve Amiral +%3 lazer ve roket hasarı.
- Gemiyi parayla yükseltmek kalkar: gemi, kendi yeteneği geliştikçe güçlenir.
- Hedef süreler: Mızrak ~1 sa, Kale ~4 sa, Şahin ~12 sa, Titan ~30 sa, Amiral ~60 sa (aktif oyun).

## 10. Dronlar

- **Açılma:** ertelendi (bölüm 8). Açılınca Kıvılcım satın alınabilir.
- **Dron sayısı Dron Kontrolü'ne bağlı:**

  | Dron Kontrolü | 0 | 1 | 2 | 3 | 4 | 5 |
  |---|---|---|---|---|---|---|
  | Kullanılabilen dron | 2 | 3 | 4 | 6 | 8 | 10 |

  İlk seviyeler yavaş artar ki dronlar gemiyi bir anda ikiye katlamasın. Sınırdan fazla dron alınabilir ama yalnızca sınır kadarı uçar.
- **Modeller ve yuvaları** (gemiler gibi, her modelin kendi yeteneği):

  | Model | Yuva | Açılma |
  |---|---|---|
  | Kıvılcım | 1 | Dron Kontrolü açılınca |
  | Nöbetçi | 2 | Kıvılcım 3 |
  | Muhafız | 3 | Nöbetçi 4 + Dron Kontrolü 3 |

- Bir modelin yeteneği o modeldeki dronlar iş gördükçe gelişir; o modelin eşyalarına seviye başına +%2 verir.
- Dronu parayla yükseltmek kalkar.

## 11. Pet

- **Açılma:** ertelendi (bölüm 8). Açılınca pet satın alınır (bugün 50.000 kredi).
- **Petin seviyesi Pet Kontrolü'nden gelir:** pet seviyesi = 2 × Pet Kontrolü (0–10). Gövde ve kalkan seviyeyle artar; lazer ve modül yuvaları bugünkü gibi seviyeyle açılır. Parayla yükseltme kalkar.
- **Modüller:** Savunma (Pet Kontrolü 0), Toplama (2), Kamikaze (4). Modüller yine satın alınır.

## 12. Silah düzeni

- **Silah yuvaları:** bütün gemilerde lazer yuvası 1 artar ve adı silah yuvası olur. Eski ayrı roketatar yuvası kalkar, onun yerine bu fazla yuva gelir. Silah yuvasına lazer de roketatar da takılır, istenen karışımda. Silah yuvaları: Çaylak 3, Mızrak 5, Kale 7, Şahin 9, Titan 11, Amiral 13 (bugün 2, 4, 6, 8, 10, 12 lazer yuvası).
- **Roketatarlar birlikte çalışır:** takılı bütün roketatarlar birlikte dolar; dolunca hepsi birden, kendiliğinden atılır (5 roketatar varsa 5 roketlik salvo).
  - Kilitli hedefe saldırırken atılırlar. Saldırı dışında da dolar ve dolu bekler; saldırı başlayınca hemen atılır.
  - Dolum süresi takılı roketatarların en yavaşınınki (taslak). Farklı modeller karışıksa hepsi onu bekler.
  - Hepsi seçili roket türünü kullanır; seçili roket bitince elde olan en zayıf rokete geçilir (bugünkü gibi). Her roketin isabeti ayrı hesaplanır.
  - Elle atış yok: **Space boşa çıkar** (Kısayollar'da atanmamış görünür, istenirse başka bir işe verilir). Hızlı erişim çubuğundaki roket slotu yalnızca roket türünü seçer. Slotun kutuları takılı roketatar sayısı kadardır, dolunca dolu görünür.
  - Otomasyon anahtarı roketleri açıp kapatan anahtar olarak kalır: kapalıyken roket atılmaz, cephane harcanmaz.
- **Kaldırılanlar:** çoklu roketatar ve onun Ç-1..Ç-3 roketleri; mayın bırakıcılar, mayınlar ve onlarla ilgili her şey (yavaşlatma, mayın görünüşü, hızlı erişim kategorileri, otomasyondaki salvo anahtarı); Space ile roket atma (`LaunchRocketsPacket`).
- Jeneratör ve ekstra yuvaları da kalkar (bölüm 22): gemide yalnızca silah yuvaları kalır.

## 13. Parayla yükseltmenin kalkması ve model ustalığı

- Yükseltme penceresi (U), eşya, dron, pet ve gemi yükseltmeleri ve Mühendislik yetenekleri kalkar.
- Eşyanın gücü **model ustalığından** gelir. Her eşya modelinin pilota ait bir ustalığı var (0–5). O model kullanıldıkça gelişir ve o modelin **bütün kopyalarını** seviye başına %4 güçlendirir: lazerde hasar, roketatarda roket hasarı. 5. seviyede +%20 eder.
- Ör. LZ-1 ustalığı 3 olunca pilotun bütün LZ-1'leri 3. seviyededir; sonradan alınan LZ-1 de 3. seviyede gelir.
- Eşikler ana yeteneğinkilerin yarısı (125 / 750 / 6.000 / 37.500 / 200.000).
- Ustalık eşyanın değil pilotundur: satılan eşya ustalığı götürmez.
- Hattın üst modeline geçince alt modelin ustalığı boşa gitmez: yeni modelin ustalığı, aynı hattaki alt modellerin ustalıklarının toplamının dörtte biriyle başlar (Albion'daki gibi).
- Envanterde aynı eşyanın farklı seviyeli kopyaları birikmez.
- Paranın harcandığı en büyük yer yükseltmeydi; o kalkınca kredi birikir. Bunun dengesi bölüm 18'de.

## 14. Sorular ve cevaplar (örnek senaryolarla)

**Deneyim nasıl kazanılıyor?** Eşyayı kullanarak (bölüm 6). Lazerle yaratığa ya da oyuncuya vurmak Lazer'e, kalkanın vuruş emmesi Kalkan'a, savaşta uçmak Motor'a yazılır. Aynı anda uçulan gemi ve kullanılan eşya modelinin ustalığı da kazanır. Boşta durmak, güvenli bölgede dönmek, kendi petine ateş etmek hiçbir şey vermez.

**Eşya türleri neler?**
- Silah yuvasına: lazerler (LZ-1, LZ-2, LZ-3, EL-1), roketatarlar (RA-1, RA-2, ER-1); madencilikle maden araçları.
- Dronlar (Kıvılcım, Nöbetçi, Muhafız), pet ve modülleri.
- Cephane: lazer (Standart, Yoğun, Plazma) ve roket (R-1, R-2, R-3).
- Dron formasyonları.

**Kilitler nasıl açılıyor?** Başta açık hatlarda modeller hattın seviyeleriyle, gemiler bir önceki geminin yeteneğiyle (bölüm 8). Roketatar, dron, pet ve madencilik hatlarının ilk açılışı sonra belirlenecek.

**Ne kadar sürede?** Hedef süreler bölüm 7, 9, 10 ve 11'de. Bir savaş pilotu için aşağıdaki senaryo.

**Kaç yetenek var?** İlk sürümde 23 yetenek ve 7 model ustalığı. Madencilikle ~27 yetenek olur (bölüm 5, 15).

**Neler eklenebilir?** Bölüm 21.

### Senaryo 1: Yeni bir savaş pilotunun ilk 12 saati

Ertelenen hatlar açılmadan önce. Roket, dron ve pet yok.

| Aktif oyun | Nerede, ne yapıyor | Ne oluyor |
|---|---|---|
| 0 | f-1, Çaylak: 3 LZ-1, Standart | Açık hatlar: Lazer, Kalkan, Motor, Navigasyon, Ganimet |
| 15 dk | Ikarus avlıyor | Lazer 1 → Atış Kontrolü açılır |
| 30 dk | Hermes'e geçiyor | Kalkan 1 → Gövde Dayanımı açılır; Çaylak 1 |
| 1 sa | f-2 | Lazer 2 → LZ-2, Yoğun cephane, Keskin Nişancı. Çaylak 2 → Mızrak alınabilir |
| 1,5 sa | Mızrak: 5 LZ-2 | Deneyim Lazer, Kalkan, Motor ve Mızrak'a dağılıyor; LZ-2 ustalığı artıyor |
| 2 sa | f-2/f-3 | Kalkan 2 → Kalkan Yönetimi |
| 4 sa | f-3, Spartakus | Lazer 3: bütün lazerlere +%6 |
| 8 sa | f-4 | Mızrak 3 → Kale alınabilir. LZ-2 ustalığı 4 (+%16) |
| 12 sa | f-4, 4-1 | Lazer 4 → LZ-3, Plazma |

### Senaryo 2: Aynı eşyayı kullanmak

Pilot 5 LZ-2'yi üç saat kullanıyor. LZ-2 ustalığı 3 oluyor: beş lazerin hepsi %12 güçlü. Altıncı bir LZ-2 alınca o da hemen %12 güçlü gelir. Lazer 4 olup LZ-3'e geçince LZ-3 ustalığı, LZ-1 ve LZ-2 ustalıklarından gelen bir payla başlar.

### Senaryo 3: Roket ağırlıklı oynamak (Roketatar hattı açıldıktan sonra)

Mızrak'ta 2 LZ-2 + 3 RA-1. Üç roketatar birlikte doluyor ve 3 roketlik salvolar atıyor. Hasarın yarısı roketten geliyor, deneyimin yarısı Roketatar'a gidiyor. Güdüm (çarpan roketler) ve Hızlı Dolum (atılan roketler) gelişiyor, Keskin Nişancı ise hiç ilerlemiyor. Aynı gemi, farklı bir pilot.

## 15. Madencilik (savaştan sonra)

- **Açılma:** ertelendi (bölüm 8).
- **Yapılan hâli (Adım 8, bütün sayılar taslak):**
  - Asteroitler, küçük madenlerin ve 5-5'teki kristallerin yanında durur. Hepsi, küçükler de, yalnızca maden araçlarıyla kazılır (2026-12-22 kararı; elle toplanan tek şey yaratıkların bıraktığı kutular). Pet maden toplamaz. Bir asteroitte 15–200 birim var, biten asteroidin yerine 45 sn sonra yenisi çıkar.
  - Araçlar 40 m'den, 4 sn'lik döngülerle kazar. Öbür türde yarı verimle çalışırlar. Verimleri: ML-1–4 için 3, 4, 5, 7; KK-1–3 için 2, 3, 4.
  - Kilitler: ML Madencilik 0, 1, 3, 5; KK-1 ve KK-2 Madencilik 2 ve 4, KK-3 Kristal Kesimi 4.
  - Gemiler (adlar taslak): Köstebek (Çaylak 2 + Madencilik 1), Katır (Köstebek 3 + Madencilik 2), Mamut (Katır 4 + Madencilik 4).
  - Gaz toplama (GT) ve belli cevherlere özel üst modeller yapılmadı.
- **Her kademede maden alanları:** f-1'den itibaren asteroit alanları; her kademenin kendi cevherleri. Madencilik haritaları ve rastgele çıkan değerli madenler bölüm 22'de. 5-5'teki korsan kristalleri kalır.
- **Türler ve araçlar:** cevher kazısı (ML Maden Lazeri), kristal kesimi (KK Kristal Kesici), sonra gaz toplama (GT Gaz Toplayıcı). Her araç kendi türünde tam, öbürlerinde yarım verimle çalışır ya da hiç çalışmaz. Üst modeller belli cevherlere özeldir.
- **Araçlar silah yuvasına takılır:** madencilik için dizilen gemi daha az silah taşır. Konfigürasyon olmadığı için savaş ve maden dizilimi arasında istasyonda geçilir; madencilik gemisi kendi dizilimiyle durur.
- **Kazma, savaşa benzer:** asteroide basılır, gemi menzile girer, araçlar döngü döngü çalışır, birimler depoya gider. Sunucuda asteroit, canı miktarı kadar olan bir hedef gibi işler.
- **Yetenekler:** Madencilik (ana) ve tür yetenekleri: Asteroit Kazısı, Kristal Kesimi, Gaz Toplama. Verim (tek döngüde daha çok birim) ve döngü hızı artar, üst araçlar açılır.
- **Madencilik gemileri:** kendi hatları (3 gemi, adlar taslak), Çaylak'tan dallanır.
- **Ekonomideki yeri:** madenden elde edilen hammaddeler şimdilik yalnızca istasyonda satılır. Rafine ve üretim sonraya bırakılan fikirlerde (bölüm 21).

## 16. Baştan başlama

Şu an oyunda gerçek oyuncu yok; eski kayıtlar taşınmaz, sistem baştan başlar:
- Yeni sistemle her pilotun hangarı, kredisi ve yetenekleri sıfırlanır; yeni başlangıç setiyle (Çaylak, 3 LZ-1, Standart cephane ve başlangıç kredisi) başlar.
- Önceki hâl envanter korumasıyla kayıt geçmişine (`hangar_history`) alınır; gerekirse paneldeki "Kayıt geçmişi"nden bakılır.
- `HangarState.CurrentSchemaVersion` artar.
- Pilot XP'si ve seviyesine dokunulmaz.
- Görevler: "Usta Eller" (iki yükseltme) yerine başka bir görev gelir (ör. "bir yeteneği 2. seviyeye çıkar").

## 17. Teknik tasarım

### Ortak kod (`Shared/Progression`, `Shared/Economy`)
- `SkillType`: yeni değerler eklenir, eskiler kalır (kayıtlarda adlarıyla).
- `SkillCatalog`: her yeteneğin şunları tutar:
  - grubu, türü (ana, destek, model), zorluğu, ön koşulları,
  - seviye başına pasif etkileri.

  Seviye eşikleri ve deneyim çarpanları da burada durur.
- `SkillState`: yetenek başına deneyim, model başına ustalık, serbest deneyim, açılmış hatlar; seviyeler deneyimden hesaplanır.
- `SkillRules`: `AddXp` (seviye atlandıysa ve yeni model açıldıysa bunu döner), `SpendFreeXp`, `Meets`.
- `Requirements`: her şeyin gereksinimi tek tabloda.
  - `For(ItemType)`, `For(ShipType)`, `For(DroneType)`, `For(AmmoType)`, `For(PetModule)`, `For(FormationType)`; dron sayısı, pet seviyesi.
  - Ertelenen hatlar burada "açılmaz" olarak durur; açılış kuralları belirlenince yalnızca burası değişir.
  - Tersi: `Unlocks(yetenek, seviye)`. Arayüz "sonraki seviye neyi açar"ı buradan okur.
- `LoadoutMath`: pasif bonuslar ve ustalıklar gemi değerlerine burada eklenir; sunucu ve istemci aynı sonucu bulur.
- Silah düzeni:
  - `SlotKind.Weapon` (lazer ve roketatar), `ShipStats` yuva sayıları.
  - Kaldırılanlar: `ItemCategory.MultiLauncher`, `MineLayer`, `AmmoKind.Salvo`, `Mine`. Enum değerleri kayıtlarda geçtiği için yeniden kullanılmaz.

### Sunucu
- `HangarRules`: kilit denetimleri, yeni hata `SkillTooLow` ("Lazer 3 gerekir"); yükseltme komutları kalkar.
- `Map`:
  - deneyim kaynakları (yaratıklara ve oyunculara verilen hasar), destek yeteneklerinin yönleri ve "sayılmaz" kuralları tek yerde; oyuncu başına saatlik tavan;
  - roketatarların ortak dolumu ve salvosu.
- Deneyim pilot başına toplanır, değişenler saniyede bir tek pakette gider; seviye atlama ve model açılması hemen gider.
- Roketatarların ortak dolumu ve oyuncudan alınan deneyim tavanının sayacı `ShipCarry`'ye (ve testlerine).
- `--dev` sunucuda ertelenen hatlar açık ve bir deneyim çarpanı var (`TEST-NOTLARI.md`).
- Seviye atlamalar ve saatlik deneyim ölçümü sunucu kaydına yazılır.

### İstemci
- **Yetenekler penceresi (V)** yeniden yapılır:
  - gruplar ve her grupta ana ve destek yetenekleri,
  - deneyim çubukları ve sonraki seviyenin açtıkları,
  - kilitli hatlar,
  - gemi ve dron modeli ağaçları (World of Tanks'teki gibi küçük bir ağaç),
  - serbest deneyim yatırma.
- **Mağaza:** kilitli kartta kilit ve gereksinim ("Lazer 3 · 1.240 / 12.000"); Satın Al kapalı.
- **Hangar:** silah yuvaları; kilitli eşya takılmaz; eşya kutusunda ve bilgi kutusunda model ustalığı.
- **Kaldırılanlar:** Yükseltme penceresi; hızlı erişimde salvo, mayın ve salvo otomasyonu; Space'in roket ataması.
- **Kazanç satırı ve Seyir Defteri:** seviye atlama ve model açılması ("Yeni model açıldı: LZ-2"). Her küçük deneyim kazancı yazılmaz.

### Protokol ve testler
- Protokol değişir: deneyim paketi, silah yuvaları, kaldırılan paketler. `NetConfig.ProtocolVersion` artar, gidiş-dönüş testleri eklenir.
- Test edilecekler:
  - eşikler, gereksinimler, açılma sırası, ertelenen hatların kapalı kalması;
  - baştan başlama (önceki hâl geçmişe alınır, yeni set doğru);
  - "sayılmaz" kuralları ve oyuncu başına tavan;
  - roketatarların ortak dolumu ve salvosu;
  - `ShipCarry`.

## 18. Riskler

- **Kayıt bozulması:** baştan başlama bütün hangarları değiştiriyor. Envanter koruması var (kayıt geçmişi, sürüm koruması); yanlış giden değişiklik paneldeki "Kayıt geçmişi"nden geri alınır.
- **Kredi birikmesi:** yükseltme kalkınca paranın en büyük harcandığı yer gidiyor. Yeni eşyalar, gemiler ve cephane harcamayı sürdürür; gerekirse onarım bedeli gibi yeni harcamalar düşünülür.
- **Fazla tekrar (grind):** eşikler tek yerde, ölçümle ayarlanır.
- **Az model:** hatlarda 2–4 model var; kilitlerin heyecanlı olması için hat başına ~5 model gerekir (Adım 7).
- **Oyuncu savaşından deneyim kasma:** iki hesabın birbirini dövmesi saatlik tavanla sınırlı; gerekirse sıkılaştırılır.
- **Anlaşılırlık:** oyuncu neyin neyi açtığını görmezse sistem görünmez kalır. Yetenekler penceresi, mağaza ve açılma yazıları bunu açıkça göstermeli.
- **Silah düzeni değişikliği:** çoklu roketatar ve mayın kalkınca bazı denenmiş kod (salvo, mayın) silinir. Yetenek sisteminden önce, ayrı bir adımda yapılması daha güvenli.

## 19. Yol haritası

Her adımın sonunda oyun oynanabilir. Hepsi tek dalda (`yetenek-sistemi`) yapılır ve adım adım commit'lenir. Onaylanınca `main`'e birleştirilir.

0. **Hazırlık.** ✅ (2026-12-21) `konfigurasyonlar` dalı `main`'e birleştirildi, envanter koruması yapıldı.
1. **Sadeleştirme (bölüm 22).** ✅ (2026-12-22) Konfigürasyonlar, jeneratörler ve ekstra yuvaları kalkar; can, kalkan ve hız geminin kendi değeri olur. Baştan başlama (bölüm 16) burada yapılır.
2. **Yeni haritalar (bölüm 22).** ✅ (2026-12-22) 42 harita ve yeni bağlantılar, x-10'da ikinci üs, geniş tarafsız haritalar, madencilik haritaları, rastgele değerli madenler.
3. **Silah düzeni.** ✅ (2026-12-22) Silah yuvaları (her gemide +1), birden çok roketatar (birlikte dolar, dolunca hepsi kendiliğinden atılır), Space'in boşa çıkması; çoklu roketatar ve mayınların kaldırılması.
4. **Çekirdek: deneyim ve kilitler.** ✅ (2026-12-22)
   - Ana yetenekler, gemi ve dron modeli yetenekleri.
   - `Requirements` ve sunucu denetimleri; ertelenen hatlar kapalı.
   - Deneyim kaynakları (yaratık ve oyuncu hasarı) ve "sayılmaz" kuralları.
   - Yeni başlangıç seti.
   - Arayüz: Yetenekler penceresi, mağaza ve hangarda kilitler, açılma yazısı.

   Sonunda yeni pilot zayıf, roketsiz ve dronsuz başlar, savaştıkça yeni modeller açar.
5. **Parayla yükseltmenin kalkması ve model ustalığı.** ✅ (2026-12-22) Yükseltme penceresi ve Mühendislik gider, ustalık gelir.
6. **Pasif bonuslar ve destek yetenekleri.** ✅ (2026-12-22) Seviye bonusları, 6 destek yeteneği ve deneyim yönleri; sunucu kaydına dengeleme ölçümleri.
7. **Katalog genişletme.** ✅ (2026-12-22) Her hatta ~5 model, Muhafız dronu; boş seviyeler de bir şey açar.
8. **Madencilik.** ✅ (2026-12-22) Asteroitler, maden araçları (ML-1–4, KK-1–3), 3 madencilik yeteneği, 3 madencilik gemisi. Gaz toplama ertelendi: oyunda toplanacak gaz yok.

Ertelenen hatların (roketatar, dron, pet, madencilik) açılış kuralları kullanıcı karar verince araya girer; `Requirements`'ta tek yerde değişir.

## 20. Kararlar

Verilen kararlar (2026-12-22):

1. Deneyim dolunca yetenek kendiliğinden seviye atlar.
2. 5 seviye. Uzmanlık şimdilik yok, fikri bölüm 21'de.
3. Model ustalığı model başınadır (pilotun): LZ-1 ustalığı 3 olunca bütün LZ-1'ler 3. seviyededir.
4. Kale ve Titan tek savaş zincirinde ara basamaktır.
5. Bütün gemilerde silah yuvası 1 artar (eski roketatar yuvasının yerine).
6. Roketatarlar dolunca hepsi birden, kendiliğinden atılır. Space ile roket atma yok, Space boşa çıkar.
7. Açılış hediyesi yok.
8. Dron, pet ve başta kapalı öbür hatların (roketatar, madencilik) ilk açılışı ertelendi; kullanıcı sonra belirleyecek. Oyunda dururlar ama şimdilik açılmazlar.
9. Sistem baştan başlar, eski kayıtlar taşınmaz (bölüm 16).
10. Verilen hasar kime verildiğinden bağımsız olarak deneyim verir. Oyunculara ve yaratıklara özel yetenekler fikri bölüm 21'de.
11. Madenden elde edilen hammaddeler şimdilik yalnızca satılır.
12. Gri yaratık kuralı şimdilik yok.
13. Uzmanlık gelirse her hatta tek uzmanlık olur.
14. Önceki listeden: dinlenmiş deneyim, uzmanlık tavanı, grup deneyimi, Liderlik ve Ticaret, yetenek sıfırlama ve tetiklenen özellikler olmayacak. Pilot seviyesine dokunulmaz.
15. İki konfigürasyon, jeneratörler ve ekstralar (ışınlayıcı dahil) kalkar. Fraksiyonlar 10'ar haritaya çıkar, tarafsız ve korsan harita sayısı iki katına çıkar; ikinci üs x-10'dadır; madencilik haritaları tarafsızdır. Bunlar sisteme geçince yapılacak ilk işlerdir (bölüm 22).

Ayrıca kararlaştırılanlar: aktif beceri yok, parayla yükseltme yok, savunma gemi hattı şimdilik yok.

**Bekleyen:** ertelenen hatların (Roketatar, Dronlar, Pet, Madencilik) ilk açılış kuralı.

## 21. Sonraya bırakılan fikirler

Kullanıcı "ileride düşünürüz" dedi; şimdilik yapılmayacak.

- **Uzmanlık:** bir ana yetenek 5 olunca hattın "ikinci katı" açılır (ör. Lazer 5 → Lazer Uzmanlığı). Hat 5 olduktan sonra gelen deneyim uzmanlığa yazılır; uzmanlık temel yetenekten üç kat yavaş ilerler (toplam eşikler kabaca 750, 4.500, 36.000, 225.000, 1.200.000). Katalog genişleyince Eter eşyalarının üstüne gelecek modelleri ve daha güçlü pasif bonusları verir. Karar: gelirse her hatta tek uzmanlık olur.
- **Oyunculara ve yaratıklara özel yetenekler:** ör. silahlarla oyunculara verilen hasarı artıran bir yetenek (oyunculara hasar verdikçe gelişir), ya da yalnızca yaratıklarla etkileşimde işleyen yetenekler (yaratıklara karşı hasar, yaratıklardan alınan hasarın azalması, yaratıkların hedef seçmesi…).
- **Madenciliği geliştirmek:** cevheri rafine edip güçlendirme hammaddelerine çevirmek, üretimde (crafting) kullanmak.
- **Gri yaratık kuralı:** yeteneğin çok altındaki yaratıklar daha az deneyim verir (yumuşak bir hâliyle).
- **Açılmaları yetenek seviyelerine bağlamak:** bazı açılmalar tek bir yeteneğe değil, yetenek seviyelerinin toplamına ya da birkaç yeteneğe bağlanabilir (Warframe'deki gibi).
- **Eğitim görevleri:** yeni hat açılınca o hattı tanıtan kısa bir görev (ör. "Kıvılcımlarınla 10 yaratık yok et"), ödülü serbest deneyim.

## 22. İlk işler: sadeleştirme ve yeni haritalar

Yetenek sistemine geçilince önce bunlar yapılır (yol haritası, Adım 1 ve 2). "Öneri" yazanlar kullanıcının isteği değil, taslaktır.

### 22.1 Konfigürasyonlar kalkar
- Her geminin tek dizilimi olur; dronlar ve pet de o dizilimin parçasıdır.
- Gidenler: C tuşu, hangardaki 1 ve 2 düğmeleri, Gemi penceresindeki numara, öbür konfigürasyonun mor çerçevesi, konfigürasyon başına ayrı kalkan (`ShipCarry`'deki karşılığıyla) ve değiştirme beklemesi.

### 22.2 Jeneratörler kalkar
- Her geminin EVE Online'daki gibi kendi **can, kalkan ve hız** değeri olur. EVE'deki üç savunma katmanı (kalkan, zırh, gövde) alınmaz: yalnızca can ve kalkan.
- Gidenler: kalkan ve hız jeneratörleri (KJ-1..KJ-3, EK-1, HJ-1, HJ-2, EH-1), jeneratör yuvaları, mağazanın Jeneratörler menüsü. Dronlar ve pet de kalkan jeneratörü taşımaz.
- Bugün oyuncu gemilerinin çıplak kalkanı 0'dır, hepsi jeneratörden gelir; bu yüzden bütün gemilere yeni kalkan ve hız değeri verilir. Öneri: bugünkü orta donanımlı hâllerine yakın değerler.
- Kalkanın emme oranı da jeneratörden geliyordu. Öneri: bütün gemilerde %80 (bugün yaratıklarda olan).
- Kalkan, Kalkan Yönetimi, Gövde Dayanımı ve Motor yetenekleri kalır; geminin kendi değerlerini artırırlar.

### 22.3 Ekstralar kalkar
- Ekstra yuvaları ve IŞ-1 Işınlayıcı tamamen kalkar.
- Gidenler: mağazanın Ekstralar menüsü, hızlı erişim çubuğunun Ekstralar kategorisi, Yıldız Sistemi penceresindeki hedef seçme ve "Atla" düğmesi. Test ışınlanması (`--dev`) kalır.

### 22.4 Yeni haritalar

Bugün 30 harita var, yeni dünyada **42** olur:

| Bölge | Bugün | Yeni |
|---|---|---|
| Fraksiyon haritaları (x = 1, 2, 3) | 3 × 8 | 3 × 10: x-1..x-5 başlangıç, x-6..x-10 yüksek seviye |
| Tarafsız (4-x) | 3 | 6 |
| Korsan (5-x) | 3 | 6 |

Üsler x-1 ve x-10'dadır (x-8'deki üs taşınır). x-5'e kadar ölen pilot x-1'de, ötesinde x-10'da yeniden doğar; tarafsız ve korsan haritalarda kademeye bakılır (bugünkü kural).

**Bağlantılar** (kullanıcı Claude'a bıraktı; toplam 57, bugün 42):

```
Fraksiyon, başlangıç                 Fraksiyon, yüksek seviye

x-1 (üs) ── x-2 ── x-4 (çıkmaz)      4-1 ── x-6 ── x-7
   │         │                               │      │
   └── x-3 ──┘                               └─ x-8 ┘
        │                                      │   │
       x-5 ── 4-1                    (üs) x-10 ─┴─ x-9 ── 4-4

Tarafsız                             Korsan (hepsi tek yönlü)

4-1 ── 4-2 ── 4-4 ── 4-5 ── 4-6      4-6 → 5-1 → 5-2 ─┐      ┌→ 5-5 → 4-6
  └─── 4-3 ────┘                            └→ 5-3 ─┴→ 5-4 ┴→ 5-6 → 4-5
```

| Harita | Bağlandığı haritalar |
|---|---|
| x-1 | x-2, x-3 |
| x-2 | x-1, x-3, x-4 |
| x-3 | x-1, x-2, x-5 |
| x-4 | x-2 |
| x-5 | x-3, 4-1 |
| x-6 | 4-1, x-7, x-8 |
| x-7 | x-6, x-8 |
| x-8 | x-6, x-7, x-9, x-10 |
| x-9 | x-8, x-10, 4-4 |
| x-10 | x-8, x-9 |
| 4-1 | her fraksiyonun x-5'i ve x-6'sı, 4-2, 4-3 |
| 4-2 | 4-1, 4-4 |
| 4-3 | 4-1, 4-4 |
| 4-4 | her fraksiyonun x-9'u, 4-2, 4-3, 4-5 |
| 4-5 | 4-4, 4-6 |
| 4-6 | 4-5, 5-1'e (tek yön) |
| 5-1..5-6 | tek yön: 5-1 → 5-2 ya da 5-3; ikisi de → 5-4; 5-4 → 5-5 ya da 5-6; 5-5 → 4-6, 5-6 → 4-5 |

**Düşünce:**
- Başlangıçtan yüksek seviyeye yol tarafsız 4-1'den geçer (bugünkü gibi); x-1'den x-10'a en kısa yol 6 atlayıştır.
- 4-4 → x-9, yüksek seviye haritalara ikinci ve daha tehlikeli bir yoldur; fraksiyonlar birbirine oradan da saldırabilir.
- x-4 çıkmaz bir yan daldır: yolu geçen olmadığı için sakin avlanma ve madencilik yeri.
- Korsan bölgesinde pilot iki kez yol seçer; geri dönüş yoktur, yalnızca ileri.

**Haritaların işi (taslak):**

| Harita | İşi | Kademe |
|---|---|---|
| x-1..x-10 | numarası kadar güçlü yaratıklar, sıradan madenler | 1–10 |
| 4-1 | kavşak, bütün fraksiyonlar burada karşılaşır | 5 |
| 4-2 | **madencilik haritası** | 6 |
| 4-3 | **madencilik haritası**, daha değerli ve tehlikeli | 7 |
| 4-4 | ikinci kavşak | 8 |
| 4-5 | uber yaratıklar (bugünkü 4-2) | 9 |
| 4-6 | en güçlü boss'lar (bugünkü 4-3), korsanlara kapı | 10 |
| 5-1, 5-2, 5-3 | korsan avı | 10 |
| 5-4 | karakol (bugünkü 5-2) | 10 |
| 5-5 | kristal alanları (bugünkü 5-3) | 10 |
| 5-6 | en güçlü korsanlar | 10 |

**Boyut:** tarafsız haritalar daha geniş olur. Bugün bütün haritalar 2000 × 1200 m'dir. Öneri: tarafsızlar 4000 × 2400 m (aynı 5:3 oranı).

**Madenler:**
- Fraksiyon haritalarında da madencilik yapılır, ama oradakiler sıradan madenlerdir.
- Tarafsız haritalarda çok daha değerli madenler vardır. Madencilik haritaları (4-2, 4-3) tarafsızdır.
- EVE Online'daki gibi, bazen rastgele değerli maden alanları çıkar; oyuncular oraya gidip kazar. Öneri: tarafsız haritaların herhangi birinde çıkar, en sık 4-2 ve 4-3'te. Alan sınırlı miktarda maden taşır; tükenince ya da süresi dolunca kaybolur, sonra başka bir yerde yenisi çıkar.
- Maden araçları ve madencilik yetenekleri sonra gelir (Adım 8). Öneri: o zamana kadar madenler bugünkü kristaller gibi, üstüne gidip beklenerek toplanır ve istasyonda satılır.

**Teknik notlar:**
- Harita kimliği bugün bölge × 10 + numaradır. x-10 bu düzende bir sonraki bölgenin numarasına taşar (1-10 = 20); kimlik düzeni değişmeli. Baştan başlandığı için eski kimlikleri taşımak gerekmez.
- Harita boyutu bugün tek sabittir (`WorldConfig.MapWidth`, `MapHeight`); harita başına boyut gerekir (`MapDefinition`). Kapı yerleri, radyasyon sınırı, yaratık yerleşimi, küçük harita ve görüş ızgarası ona bağlanır.
- 4-1'in 8 kapısı olur; kapılar geniş haritanın kenarlarına yayılır.
- Yıldız Sistemi penceresi yeni bağlantılara göre yeniden dizilir. Yaratıkların haritalara dağılımı 10 kademeye yayılır.
- Panelin iki oyun sunucusuna haritalar yeniden paylaştırılır.
