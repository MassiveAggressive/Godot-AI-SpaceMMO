# Yetenek Sistemi: Kullandıkça Gelişme (plan taslağı)

Durum: taslak, ikinci tur (2026-12-22). İstekler: `Prompt.md`, 21 ve 22 Aralık. Henüz kod yok. Bütün sayılar taslaktır, ilk denemelerden sonra ayarlanır.

## 1. İstenen

- Oyundaki her şeyi satın almak ve kullanmak bir yetenek ya da o yeteneğin belli bir seviyesini ister: gemiler, silahlar, cephane, dronlar, pet ve modülleri, ekstralar, formasyonlar. EVE Online'daki gibi.
- EVE'den farkı: yetenekler zamanla değil, **kullanarak** gelişir. Lazer kullanan Lazer'de, kalkanı vurulan Kalkan'da, bir gemiyle uçan o geminin yeteneğinde ilerler.
- Oyuncu her hattın en zayıf hâliyle başlar. Bir hattı kullandıkça o hattın üst modelleri ve daha iyi özellikleri açılır. Aynı eşyayı sürekli kullanmak o eşyanın kendisini de geliştirir.
- **Aktif yetenek yok.** Hızlı erişim çubuğundan basılan beceri olmaz. Gelişmeyle gelen özel etkiler kendiliğinden tetiklenir (pasif).
- **Eşyayı parayla yükseltme kalkar.** Eşyalar kullanıldıkça güçlenir.
- **Silah düzeni değişir.** Roketatarın ayrı yuvası olmaz: lazer gibi silah yuvalarına istenildiği kadar takılır. Çoklu roketatar ve mayın bırakıcı kalkar.
- **Dronlar gemiler gibi:** kullandıkça gelişir, yeni modelleri açılır. Oyuncu dronsuz başlar; dron hattı açılınca önce az dron kullanır, sonra sayı artar; modellerin yuva sayısı da artar.
- **Pet ve dronlar başta alınamaz.** Bunlar ve bazı eşya türleri sonradan açılır. İlk açılma kuralı bu plandadır (bölüm 8).
- **Gemilerde şimdilik savunma hattı yok.**
- Öncelik savaş. Madencilik sonra gelir.

## 2. Bugün olan

- 6 yetenek ve 3 dal var (Savaş, Madencilik, Mühendislik; `Shared/Progression`). Dal puanı yaparak kazanılır ve elle harcanır. Her yeteneğin 5 seviyesi var.
- Eşya, gemi, dron, cephane, pet ve formasyonlar yalnızca parayla alınır, hiçbir kilit yok.
- Eşya, dron, pet ve gemi parayla yükseltilir (Yükseltme penceresi, U). Mühendislik yetenekleri bu yükseltmeleri ucuzlatır.
- Gemilerde lazer, jeneratör, roketatar, çoklu roketatar, mayın bırakıcı ve ekstra yuvaları var. Roketatar, çoklu roketatar ve mayın bırakıcıdan birer tane takılır.
- Madencilik yalnızca 5-3'teki kristallerden ibaret: kristale basılır, üstünde beklenir, eşya gerekmez.
- Kalkan son hasardan 5 sn sonra saniyede %10, gövde 10 sn sonra saniyede %2 yenilenir.

## 3. Başka oyunlardan alınabilecekler

| Oyun | Nasıl çalışıyor | Bizim alacağımız |
|---|---|---|
| **EVE Online** | Yüzlerce yetenek, gruplara ayrılmış: Silahlar (Gunnery), Füzeler, Dronlar, Kalkan, Zırh, Navigasyon, Gemi Komutası, Elektronik, Mühendislik, Kaynak İşleme (madencilik), Ticaret, Liderlik… Her grupta **ana yetenekler** (silahı açar: "Small Energy Turret") ve **destek yetenekleri** var (aynı silahın tek bir yönünü güçlendirir: atış hızı, menzil, isabet, hasar). Yeteneklerin ön koşulları var; zorluk çarpanı (rank) yeteneğin ne kadar uzun sürdüğünü belirler. Gemi yeteneklerinin seviye başına bonusları var. | Grup → ana yetenek → destek yeteneği yapısı, ön koşullar, zorluk çarpanı, gemi bonusları. Zamanla değil kullanarak öğrenme. |
| **Albion Online** | Yaparak öğrenme: bir eşyayı kullandıkça "şöhret" toplanır. Bu şöhret hattın üst kademesini açar (T4 → T5) ve **o eşya modelinin ustalığını** artırır: o modelin bütün kopyaları güçlenir. Aynı hattın modelleri birbirinin ustalığına biraz katkı verir. | **Model ustalığı:** parayla yükseltmenin yerini alır (bölüm 13). Bizim isteğimize en yakın oyun bu. |
| **World of Tanks** | Bir tankla oynamak o tankın deneyimini verir; deneyim, ağaçtaki sonraki tankı ve tankın parçalarını açar. Kazanılanın bir kısmı her şeye harcanabilen "serbest deneyim" olur. | Gemi ve dron modeli yetenekleri: uçtukça sonraki model açılır. Görev ödülleri serbest deneyim olur. |
| **Skyrim, RuneScape** | Bir şeyi yaptıkça o yetenek artar (kılıç sallamak kılıcı, büyü yapmak büyüyü). Belli seviyelerde özel etkiler (perk) gelir. | Yeteneği nasıl kullandığın hangi destek yeteneğinin gelişeceğini belirler (bölüm 5). |
| **Ultima Online** | Kullanarak gelişen yetenekler, ama toplam yetenek puanının bir tavanı var: her şeyde usta olunamaz, oyuncu rol seçer. | İleride düşünülebilir (bölüm 19): yalnız uzmanlık katında bir tavan. |
| **Warframe** | Her silahı ve gövdeyi kullanmak oyuncunun genel "ustalık" seviyesine katkı verir; genel seviye yeni şeylerin kilidini açar. | Pilot seviyesi yeteneklerin toplamından hesaplanabilir (bölüm 19). |

## 4. Yapı

Yetenekler **gruplara** ayrılır (Silahlar, Savunma, Navigasyon, Dronlar, Pet, Gemi Komutası, Toplama; sonra Madencilik). Bir grupta dört tür şey var:

1. **Ana yetenek (hat yeteneği).** Ör. Lazer, Roketatar, Kalkan. Hattın eşyaları iş gördükçe deneyim toplar ve eşik geçilince kendiliğinden seviye atlar (0–5). Hattın üst modellerini ve cephanesini açar, hattın bütün eşyalarına küçük bir pasif bonus verir.
2. **Destek yetenekleri.** Aynı hattın tek bir yönünü güçlendirir: menzil, isabet, dolum hızı, yenilenme… Hattı **nasıl** kullandığından öğrenir. Ör. uzaktan vuran Keskin Nişancı'yı, hareketli hedefi vuran Atış Kontrolü'nü geliştirir. Böylece iki lazerci farklı oynayınca farklı gelişir. Ana yeteneğin belli bir seviyesiyle açılır.
3. **Model yetenekleri (gemiler ve dronlar).** Her gemi ve dron modelinin kendi yeteneği var (Çaylak, Mızrak…; Kıvılcım, Nöbetçi…). O modelle iş gördükçe gelişir, hattaki sonraki modeli açar ve o modele bonus verir.
4. **Model ustalığı (eşyalar).** Her eşya modelinin pilota ait bir ustalığı var (LZ-2 ustalığı, KJ-3 ustalığı…). O model kullanıldıkça gelişir ve o modelin bütün kopyalarını güçlendirir. Parayla yükseltmenin yerini alır (bölüm 13).

Bir ana yetenek 5. seviyeye gelince **uzmanlığı** açılır: hattın "ikinci katı" (ör. Lazer 5 → Lazer Uzmanlığı). Hat 5 olduktan sonra o hattan gelen deneyim uzmanlığa yazılır. Uzmanlık temel yetenekten üç kat yavaş ilerler (toplam eşikler kabaca 750, 4.500, 36.000, 225.000, 1.200.000). Verdikleri:
- katalog genişleyince bugünkü Eter eşyalarının üstüne gelecek modeller,
- daha güçlü pasif bonuslar,
- daha güçlü tetiklenen özellikler.

İlk sürümde yeni model olmadığı için uzmanlık yalnızca bonus verir. Her hatta tek uzmanlık mı, iki uzmanlıktan seçim mi olacağı karar bekliyor (karar 13).

Kurallar:
- Yetenekler hiç düşmez. Eşya satmak ya da gemi değiştirmek yeteneği etkilemez.
- Kilit sunucuda iki yerde denetlenir: satın almada ve kullanımda (takmak, gemiyi etkin etmek, cephaneyi seçmek, pet modülünü seçmek). Gereksinimi karşılanmayan takılı bir eşya iş görmez.
- Para kalır: yetenek kilidi açar, eşya yine kredi ya da Eter'le alınır. Para artık yükseltmeye gitmez (bölüm 13).
- Bir **hattın açılması**: yetenek görünür olur ve 0. seviyeden başlar; hattın ilk modeli satın alınabilir. Açılmamış hatlar Yetenekler penceresinde kilitli ve ön koşuluyla görünür.

## 5. Yetenek listesi (ilk sürüm)

| Grup | Yetenek | Tür | Açılma | Deneyimi nereden | Ne verir |
|---|---|---|---|---|---|
| Silahlar | **Lazer** | ana | başta açık | Lazerlerin yaratıklara verdiği hasar | Lazer modelleri ve cephanesi; seviye başına +%2 lazer hasarı |
| Silahlar | Atış Kontrolü | destek | Lazer 1 | Hareket eden hedefe isabet eden lazer atışları | Lazer ıskalarının beşte biri gider (bugünkü Lazer Hassasiyeti) |
| Silahlar | Keskin Nişancı | destek | Lazer 2 | Menzilin %70'inden uzaktaki hedefe isabetler | +%3 lazer menzili |
| Silahlar | **Roketatar** | ana | Lazer 2 | Roketlerin verdiği hasar | Roketatar modelleri ve roketler; +%3 roket hasarı |
| Silahlar | Güdüm | destek | Roketatar 1 | Hedefe çarpan roketler | Roket ıskalarının beşte biri gider (bugünkü Roket Hassasiyeti) |
| Silahlar | Hızlı Dolum | destek | Roketatar 2 | Atılan roketler | Roketatarlar %3 hızlı dolar |
| Savunma | **Kalkan** | ana | başta açık | Kalkanın yaratık vuruşlarından emdiği hasar | Kalkan modelleri; +%3 kalkan puanı |
| Savunma | Kalkan Yönetimi | destek | Kalkan 2 | Kalkanın kendiliğinden yenilediği puan | Kalkan %5 hızlı yenilenir, yenilenme %5 erken başlar |
| Savunma | Gövde Dayanımı | destek | Kalkan 1 | Gövdeye yaratıklardan gelen hasar | +%2 gövde |
| Navigasyon | **Motor** | ana | başta açık | Savaştayken uçulan mesafe | Hız jeneratörleri; +%1 hız |
| Navigasyon | Navigasyon | ana | başta açık | Kapı atlayışları | Işınlayıcı; kapı beklemesi %10 kısa |
| Dronlar | **Dron Kontrolü** | ana | Lazer 2 + Kalkan 2 | Dronlardaki eşyaların işi | Kullanılabilen dron sayısı (bölüm 10) |
| Dronlar | Kıvılcım, Nöbetçi, Muhafız | model | sırayla (bölüm 10) | O modeldeki dronların eşyalarının işi | Sonraki model; o modelin eşyalarına +%2 |
| Pet | **Pet Kontrolü** | ana | Dron Kontrolü 2 | Petin hasarı ve topladıkları | Petin seviyesi, yuvaları ve modülleri (bölüm 11) |
| Gemi Komutası | Çaylak, Mızrak, Kale, Şahin, Titan, Amiral | model | sırayla (bölüm 9) | O gemiyle uçarken kazanılan bütün deneyimin yarısı | Sonraki gemi; o gemiye bonus |
| Toplama | Ganimet Toplama | ana | başta açık | Toplanan yaratık kutusu birimleri | Kutulardan %10 fazla birim |

**Sayılar:**
- 9 ana yetenek: Lazer, Roketatar, Kalkan, Motor, Navigasyon, Dron Kontrolü, Pet Kontrolü, Ganimet Toplama ve madencilikle gelecek Madencilik.
- 6 destek yeteneği.
- 6 gemi yeteneği ve 3 dron modeli yeteneği.
- Bunlar Yetenekler penceresinde görünen **24 yetenek**.

Bunlara ek olarak her eşya modelinin ustalığı var: bugünkü katalogda 14 model. Ustalık eşyanın bilgi kutusunda ve hangarda görünür. Sonradan gelecekler: uzmanlıklar (ana yetenek başına bir), madencilik yetenekleri (bölüm 16).

**Gruplara sonra eklenebilecek destek yetenekleri:**
- Silahlar: Ağır Atış (aynı hedefe uzun süre ateş), Cephane Tasarrufu (atışların bir kısmı cephane harcamaz).
- Navigasyon: Radyasyon Direnci (harita dışında daha geç hasar).
- Toplama: Depo Yönetimi (+depo).
- Yeni gruplar: Ticaret (satışta daha iyi fiyat), Liderlik (grup üyelerine küçük bonus).

Bugünkü Mühendislik dalı kalkar: yükseltme olmayınca anlamı kalmıyor.

## 6. Deneyim nereden gelir

Temel ilke: yetenek, o hattın eşyası **gerçekten iş gördüğünde** deneyim kazanır.

Hasarla kazanılan deneyim yaratığın gücüne göre ölçeklenir. Yaratığın toplam canının (gövde + kalkan) yüzde kaçını o hattın eşyasıyla aldıysan, yaratığın deneyim değerinin (`XpReward`) o oranının yüzde biri o yeteneğe yazılır.

| Yaratık | Yalnızca lazerle öldürmek Lazer'e |
|---|---|
| Ikarus | 6 |
| Hermes | 12,5 |
| Spartakus | 30 |
| Atalanta | 75 |
| Attila | 160 |
| Fenrir | 300 |
| Ymir | 2.500 |

Boss 4 kat, uber 8 kat verir. Hasarın yarısını roketle aldıysan deneyim Lazer ile Roketatar arasında ikiye bölünür. Güçlü donanım daha hızlı öldürdüğü için deneyimi hızlandırır ama bir yaratıktan alınacak toplamı artırmaz.

Öbür kaynaklar:
- **Kalkan:** her yaratık vuruşu, vuran yaratığın değerinin binde biri × vuruşun kalkana giden payı.
- **Motor:** savaştayken (son 10 sn'de saldırdıysan ya da saldırıya uğradıysan) güvenli bölge dışında uçulan her 300 m, 1 × haritanın kademesi.
- **Navigasyon:** her kapı atlayışı 5. Aynı kapı saatte en fazla 6 kez sayılır.
- **Destek yetenekleri:** deneyimi, ana yeteneğin kazandığının bir payı olarak alır. Pay yalnızca o yönden gelir: Keskin Nişancı, uzaktan isabet eden atışların Lazer deneyimine eşit deneyim alır.
- **Dronlar ve pet:** dronlara ve pete takılı eşyalar kendi hatlarına (Lazer, Kalkan) deneyim verirken aynı miktar Dron Kontrolü'ne (ya da Pet Kontrolü'ne) ve dronun model yeteneğine de yazılır.
- **Gemi yetenekleri:** o gemiyle uçarken kazanılan bütün yetenek deneyiminin yarısı. Gemi tek başına deneyim üretmez.
- **Model ustalığı:** o model ne kadar deneyim kazandırdıysa o kadar.
- **Serbest deneyim:** görev ödülleri. Oyuncu istediği açık yeteneğe yatırır.

**Sayılmayanlar** (kötüye kullanmaya karşı; hepsi sunucuda tek bir kuralda):
- Oyunculara verilen hasar ilk sürümde sayılmaz (karar 10).
- Kendi petine ateş etmek, radyasyon ve güvenli bölge sayılmaz.
- Bir yaratıktan alınan deneyim, yaratığın toplam canını geçemez. Kalkanı dolan bir yaratığı sonsuza kadar dövmek işe yaramaz.
- Gri yaratık kuralı (karar 12): yaratığın kademesi yeteneğin çok altındaysa deneyim azalır.
- Mesafe yalnızca savaşta sayılır.

## 7. Seviye eğrisi ve süreler

Her yeteneğin bir zorluk çarpanı var:
- ana yetenekler 1,
- destek yetenekleri 0,5,
- uzmanlıklar 3,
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

Örnek hesap: Çaylak, 2 LZ-1 ve Standart cephaneyle saniyede ~95 hasar verir. Bir Ikarus'u (950 can) ~10 sn'de öldürür. Uçuşla birlikte dakikada ~3 Ikarus, Lazer'e dakikada ~18 deneyim eder, yani Lazer 1 ~15 dk'da gelir. Lazer 4 civarında Şahin, 8 LZ-3 ve Plazmayla Attila avlayan pilot dakikada ~300 deneyim alır. Süreler bu hızların ortalamasıdır.

Bütün eşikler ve kaynak çarpanları tek bir yerde (`SkillCatalog`) durur. Sunucu kaydına "saatte kazanılan deneyim" ölçümü yazılır ve ayar ona göre yapılır. Test için `--dev` sunucuya bir deneyim çarpanı konur (`TEST-NOTLARI.md`).

## 8. Kilitler ve açılma sırası

```
Başlangıç (açık): Lazer · Kalkan · Motor · Navigasyon · Ganimet Toplama · Çaylak
│
├─ Lazer 1 ──────────────► Atış Kontrolü
├─ Lazer 2 ──────────────► Roketatar hattı (RA-1, R-1) · Keskin Nişancı
├─ Kalkan 1 ─────────────► Gövde Dayanımı
├─ Kalkan 2 ─────────────► Kalkan Yönetimi
├─ Lazer 2 + Kalkan 2 ───► Dron Kontrolü (Kıvılcım, 2 dron)
│      └─ Dron Kontrolü 2 ► Pet Kontrolü (pet)
├─ Navigasyon 2 ─────────► IŞ-1 Işınlayıcı
└─ Çaylak 2 ─────────────► Mızrak ─► … (bölüm 9)
```

Açılma kuralı: bir hat, **zaten kullandığın hatlarda belli bir yere gelince** açılır. Böylece oyuncu oyunun temelini (lazer, kalkan, hareket) öğrenmeden roket, dron ve pet yükü almaz; yeni şeyler birer birer, ödül gibi gelir. Hat açılınca ekranda ve Seyir Defteri'nde yazar ("Yeni hat açıldı: Dronlar").

**Açılış hediyesi (karar 7):** bir hat açılınca ilk modelinden bir tane bir kez hediye edilir. Roketatar hattında 1 RA-1 ve 200 R-1, dron hattında 1 Kıvılcım, pet hattında pet. Oyuncu yeni hattı hemen deneyebilir.

**Eşyaların kilitleri:**

| Hat (yetenek) | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Lazer | LZ-1, Standart | | LZ-2, Yoğun | | LZ-3, Plazma | EL-1 |
| Roketatar | RA-1, R-1 | | R-2 | RA-2 | R-3 | ER-1 |
| Kalkan | KJ-1 | | KJ-2 | | KJ-3 | EK-1 |
| Motor | HJ-1 | | | HJ-2 | | EH-1 |
| Navigasyon | | | IŞ-1 | | | |

- Cephanenin ayrı yeteneği yok, silahının yeteneğine bağlı.
- Bugün hatlarda az model olduğu için bazı seviyeler yalnızca pasif bonus veriyor. Katalog genişleyince (yol haritası, Adım 5) her seviye bir model açar; bugünkü Eter eşyalarının üstüne gelecek modelleri uzmanlıklar açar.
- Formasyonlar: Standart herkesin. Öbür 12 formasyon Dron Kontrolü 1–5 arasına dağıtılır.

## 9. Gemiler

Şimdilik tek hat var, savaş gemileri. Savunma hattı kurulmaz. Madencilik hattı madencilikle gelir (bölüm 16).

```
Çaylak ─(Çaylak 2)─► Mızrak ─(Mızrak 3)─► Kale ─(Kale 3)─► Şahin ─(Şahin 4)─► Titan ─(Titan 4)─► Amiral
```

- Bugünkü altı gemi fiyat sırasıyla tek zincire dizilir. Kale ve Titan zincirde ara basamak olur; değerleri zincirdeki yerlerine göre dengelenir. Seçenek (karar 4): Kale ve Titan zincirden çıkarılıp ileride savunma hattına ayrılır, o zamana kadar satılmaz.
- Her gemi yeteneği o gemiye seviye başına bonus verir: Çaylak ve Mızrak +%2 lazer hasarı ve hız; Kale ve Titan +%3 kalkan ve gövde; Şahin ve Amiral +%3 lazer ve roket hasarı.
- Gemiyi parayla yükseltmek kalkar: gemi, kendi yeteneği geliştikçe güçlenir.
- Hedef süreler: Mızrak ~1 sa, Kale ~4 sa, Şahin ~12 sa, Titan ~30 sa, Amiral ~60 sa (aktif oyun).

## 10. Dronlar

- **Açılma:** Lazer 2 + Kalkan 2 (~2 sa). Açılınca Kıvılcım alınabilir; açılış hediyesi 1 Kıvılcım.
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
  | Muhafız (yeni, ad taslak) | 3 | Nöbetçi 4 + Dron Kontrolü 3 |

- Bir modelin yeteneği o modeldeki dronlar iş gördükçe gelişir; o modelin eşyalarına seviye başına +%2 verir.
- Dronu parayla yükseltmek kalkar.

## 11. Pet

- **Açılma:** Dron Kontrolü 2 (~6 sa). Açılış hediyesi pet: şimdiki 50.000 kredilik pet bedava verilir, ikinci bir pet yok.
- **Petin seviyesi Pet Kontrolü'nden gelir:** pet seviyesi = 2 × Pet Kontrolü (0–10). Gövde ve lazer, kalkan ve modül yuvaları bugünkü gibi seviyeyle açılır. Parayla yükseltme kalkar.
- **Modüller:** Savunma (Pet Kontrolü 0), Toplama (2), Kamikaze (4). Modüller yine satın alınır.

## 12. Silah düzeni

- Lazer yuvaları **silah yuvası** olur: lazer de roketatar da takılır, istenen karışımda. Gemilerin silah yuvası, bugünkü lazer yuvası + 1 (eski roketatar yuvası buraya katılır): Çaylak 3, Mızrak 5, Kale 7, Şahin 9, Titan 11, Amiral 13 (karar 5).
- **Roketatarlar:** her roketatar kendi dolum süresinde kendi roketini atar. Hepsi seçili roket türünü kullanır. Saldırırken kendiliğinden ateş ederler (otomasyon kapatılabilir). Space dolu olan bütün roketatarları birden atar: çoklu roketatarın yaptığını artık birkaç roketatar yapar (karar 6). Hızlı erişim çubuğundaki roket kutuları dolu roketatar sayısını gösterir.
- **Kaldırılanlar:** çoklu roketatar ve onun Ç-1..Ç-3 roketleri; mayın bırakıcılar, mayınlar ve onlarla ilgili her şey (yavaşlatma, mayın görünüşü, hızlı erişim kategorileri, otomasyondaki salvo anahtarı).
- Jeneratör ve ekstra yuvaları aynı kalır.

## 13. Parayla yükseltmenin kalkması ve model ustalığı

- Yükseltme penceresi (U), eşya, dron, pet ve gemi yükseltmeleri ve Mühendislik yetenekleri kalkar.
- Eşyanın gücü **model ustalığından** gelir. Her eşya modelinin pilota ait bir ustalığı var (0–5). O model kullanıldıkça gelişir ve o modelin **bütün kopyalarını** seviye başına %4 güçlendirir: lazerde hasar, kalkanda puan, motorda hız, roketatarda roket hasarı. 5. seviyede +%20 eder.
- Ustalık eşyanın değil pilotundur. 5. LZ-2'yi alan pilotun yeni lazeri de hemen o ustalıkla gelir; satılan eşya ustalığı götürmez.
- Hattın üst modeline geçince alt modelin ustalığı boşa gitmez: yeni modelin ustalığı, aynı hattaki alt modellerin ustalıklarının toplamının dörtte biriyle başlar (Albion'daki gibi).
- Neden eşya başına değil de model başına: aynı modelden 10 tane kullanılınca hepsi birlikte gelişir. Yeni alınan eşya sıfırdan başlamaz. Envanterde aynı eşyanın farklı seviyeli kopyaları birikmez.
- Bugünkü yükseltme seviyeleri göçte ustalığa çevrilir (bölüm 17).
- Paranın harcandığı en büyük yer yükseltmeydi; o kalkınca kredi birikir. Bunun dengesi bölüm 20'de.

## 14. Tetiklenen özellikler

Aktif beceri yok; hızlı erişim çubuğuna beceri eklenmez. Ana yeteneklerin 3. seviyesi (ve uzmanlıklar) bir **tetiklenen özellik** açar: belli bir durum oluşunca kendiliğinden işler. Sunucu tetikler; ekranda geminin üstünde kısa bir işaret ve Gemi penceresinde etkin olanların simgesi görünür. Bekleme ve etki süreleri `ShipCarry` ile taşınır.

Taslak liste (hepsi değişebilir):

| Açan | Özellik | Ne zaman | Etki |
|---|---|---|---|
| Lazer 3 | Isınma | Aynı hedefe kesintisiz ateş ettikçe | Her saniye +%2 lazer hasarı, en fazla +%15; hedef değişince sıfırlanır |
| Roketatar 3 | Çapraz Ateş | Lazerin son 2 sn'de vurduğu hedefe roket çarpınca | O roket +%20 hasar |
| Kalkan 3 | Sertleşme | 2 sn içinde 4 vuruş alınca | 5 sn kalkan emmesi +%10 (20 sn'de bir) |
| Motor 3 | Kaçış Refleksi | Gövde %40'ın altına inince | 4 sn hız +%25 (60 sn'de bir) |
| Dron Kontrolü 3 | Sürü Odağı | Dronlar geminin ateş ettiği hedefe ateş ederken | Dronlardaki lazerler +%10 |
| Pet Kontrolü 3 | Kendini Onarma | Pet 5 sn hasar almayınca | Saniyede gövdesinin %2'si |

## 15. Sorular ve cevaplar (örnek senaryolarla)

**Deneyim nasıl kazanılıyor?** Eşyayı kullanarak (bölüm 6). Lazerle yaratık vurmak Lazer'e, kalkanın vuruş emmesi Kalkan'a, savaşta uçmak Motor'a yazılır. Aynı anda uçulan gemi, kullanılan dron modeli ve kullanılan eşya modelinin ustalığı da kazanır. Boşta durmak, güvenli bölgede dönmek, kendi petine ateş etmek hiçbir şey vermez.

**Eşya türleri neler?**
- Silah yuvasına: lazerler (LZ-1, LZ-2, LZ-3, EL-1), roketatarlar (RA-1, RA-2, ER-1); madencilikle maden araçları.
- Jeneratör yuvasına: kalkan jeneratörleri (KJ-1, KJ-2, KJ-3, EK-1), hız jeneratörleri (HJ-1, HJ-2, EH-1).
- Ekstra yuvasına: IŞ-1 Işınlayıcı.
- Dronlar (Kıvılcım, Nöbetçi, Muhafız), pet ve modülleri.
- Cephane: lazer (Standart, Yoğun, Plazma) ve roket (R-1, R-2, R-3).
- Dron formasyonları.

**Kilitler nasıl açılıyor?** Hatlar açılma sırasıyla (bölüm 8), modeller hattın seviyeleriyle, gemiler ve dronlar bir önceki modelin yeteneğiyle.

**Ne kadar sürede?** Hedef süreler bölüm 7, 9, 10 ve 11'de. Bir savaş pilotu için aşağıdaki senaryo.

**Kaç yetenek var?** İlk sürümde Yetenekler penceresinde 24 yetenek ve 14 model ustalığı. Uzmanlıklar ve madencilikle ~35 yetenek olur (bölüm 5).

**Neler eklenebilir?** Bölüm 19.

### Senaryo 1: Yeni bir savaş pilotunun ilk 12 saati

| Aktif oyun | Nerede, ne yapıyor | Ne oluyor |
|---|---|---|
| 0 | f-1, Çaylak: 2 LZ-1 (3. silah yuvası boş), 1 KJ-1, 1 HJ-1, Standart | Açık hatlar: Lazer, Kalkan, Motor, Navigasyon, Ganimet; dron, pet ve roket yok |
| 15 dk | Ikarus avlıyor | Lazer 1 → Atış Kontrolü açılır |
| 30 dk | Hermes'e geçiyor | Kalkan 1 → Gövde Dayanımı açılır; Çaylak 1 |
| 1 sa | f-2 | Lazer 2 → LZ-2, Yoğun cephane, Roketatar hattı (hediye 1 RA-1 + 200 R-1; 3. yuvaya takar), Keskin Nişancı. Çaylak 2 → Mızrak alınabilir |
| 1,5 sa | Mızrak: 4 LZ-2 + 1 RA-1 | Deneyim Lazer, Roketatar, Kalkan, Motor ve Mızrak'a dağılıyor; LZ-2 ustalığı artıyor |
| 2 sa | f-2/f-3 | Kalkan 2 → KJ-2, Kalkan Yönetimi. Lazer 2 + Kalkan 2 → Dron hattı (hediye 1 Kıvılcım; 2 dron uçabilir, ikincisini satın alır) |
| 4 sa | f-3, Spartakus | Lazer 3 → Isınma özelliği. Kıvılcım 3 → Nöbetçi alınabilir |
| 6 sa | f-3/f-4 | Dron Kontrolü 2 → 4 dron, Pet hattı (hediye pet, Savunma modülü) |
| 8 sa | f-4 | Mızrak 3 → Kale alınabilir. LZ-2 ustalığı 4 (+%16) |
| 12 sa | f-4, 4-1 | Lazer 4 → LZ-3, Plazma. Roketatar 3 → RA-2 |

### Senaryo 2: Aynı eşyayı kullanmak

Pilot 4 LZ-2'yi üç saat kullanıyor. LZ-2 ustalığı 3 oluyor: dört lazerin hepsi %12 güçlü. Beşinci bir LZ-2 alınca o da hemen %12 güçlü gelir. Lazer 4 olup LZ-3'e geçince LZ-3 ustalığı, LZ-1 ve LZ-2 ustalıklarından gelen bir payla başlar.

### Senaryo 3: Roket ağırlıklı oynamak

Mızrak'ta 2 LZ-2 + 3 RA-1. Hasarın yarısı roketten geliyor, deneyimin yarısı Roketatar'a gidiyor. Roketatar Lazer'den hızlı ilerliyor. Güdüm (çarpan roketler) ve Hızlı Dolum (atılan roketler) gelişiyor, Keskin Nişancı ise hiç ilerlemiyor. Aynı gemi, farklı bir pilot.

## 16. Madencilik (savaştan sonra)

- **Her kademede maden alanları:** f-1'den itibaren asteroit alanları; her kademenin kendi cevherleri. 5-3'teki korsan kristalleri kalır.
- **Türler ve araçlar:** cevher kazısı (ML Maden Lazeri), kristal kesimi (KK Kristal Kesici), sonra gaz toplama (GT Gaz Toplayıcı). Her araç kendi türünde tam, öbürlerinde yarım verimle çalışır ya da hiç çalışmaz. Üst modeller belli cevherlere özeldir.
- **Araçlar silah yuvasına takılır:** madencilik için dizilen gemi daha az silah taşır. İki konfigürasyon buna uygun: 1 savaş, 2 maden.
- **Kazma, savaşa benzer:** asteroide basılır, gemi menzile girer, araçlar döngü döngü çalışır, birimler depoya gider. Sunucuda asteroit, canı miktarı kadar olan bir hedef gibi işler.
- **Yetenekler:** Madencilik (ana; açılma: Çaylak 1, yani hemen) ve tür yetenekleri: Asteroit Kazısı, Kristal Kesimi, Gaz Toplama. Verim (tek döngüde daha çok birim) ve döngü hızı artar, üst araçlar açılır.
- **Madencilik gemileri:** kendi hatları (3 gemi, adlar taslak), Çaylak'tan dallanır.
- **Ekonomideki yeri (karar 11):** cevher istasyonda krediye satılır; bir kısmı rafine edilip güçlendirme hammaddelerine dönüşür.

## 17. Eski pilotlar ve göç

Kayıt bir kez taşınır (`HangarState.CurrentSchemaVersion` artar; envanter koruması önceki hâli saklar):
- **Yetenek seviyeleri:** sahip olunan her şeyin gerektirdiği seviyeler verilir, hiçbir şey kilitlenmez. 10 dronu olan pilot Dron Kontrolü 5 alır, peti olan pilot Pet Kontrolü açık gelir.
- **Bugünkü 6 yetenek:** yeni karşılıklarına deneyim olarak çevrilir. Dal puanları serbest deneyim olur.
- **Yükseltme seviyeleri:**
  - eşya seviyeleri, o modelin ustalığına (bir modelin kopyalarındaki en yüksek seviye),
  - dron seviyeleri, dron modeli yeteneğine,
  - pet seviyesi, Pet Kontrolü'ne (yarısı, yukarı yuvarlanır),
  - gemi seviyeleri, gemi yeteneğine.
- **Kaldırılan silahlar:** çoklu roketatarlar, mayın bırakıcılar, salvo roketleri ve mayınlar, alındıkları para birimiyle tam fiyatına geri ödenir (`pilot_transactions`'a `refund` satırı). Roketatarlar silah yuvasına geçer.
- **Görevler:** "Usta Eller" (iki yükseltme) yerine başka bir görev gelir (ör. "bir yeteneği 2. seviyeye çıkar"). Alınmış hâli tamamlanmış sayılır.

## 18. Teknik tasarım

### Ortak kod (`Shared/Progression`, `Shared/Economy`)
- `SkillType`: yeni değerler eklenir, eskiler kalır (kayıtlarda adlarıyla).
- `SkillCatalog`: her yeteneğin şunları tutar:
  - grubu, türü (ana, destek, model, uzmanlık), zorluğu, ön koşulları,
  - seviye başına pasif etkileri, açtığı tetiklenen özellik.

  Seviye eşikleri de burada durur.
- `SkillState`: yetenek başına deneyim, model başına ustalık, serbest deneyim; seviyeler deneyimden hesaplanır.
- `SkillRules`: `AddXp` (seviye atlandıysa ve yeni hat açıldıysa bunu döner), `SpendFreeXp`, `Meets`.
- `Requirements`: her şeyin gereksinimi tek tabloda.
  - `For(ItemType)`, `For(ShipType)`, `For(DroneType)`, `For(AmmoType)`, `For(PetModule)`, `For(FormationType)`; dron sayısı, pet seviyesi.
  - Tersi: `Unlocks(yetenek, seviye)`. Arayüz "sonraki seviye neyi açar"ı buradan okur.
- `LoadoutMath`: pasif bonuslar ve ustalıklar gemi değerlerine burada eklenir; sunucu ve istemci aynı sonucu bulur.
- Silah düzeni:
  - `SlotKind.Weapon` (lazer ve roketatar), `ShipStats` yuva sayıları.
  - Kaldırılanlar: `ItemCategory.MultiLauncher`, `MineLayer`, `AmmoKind.Salvo`, `Mine`. Enum değerleri kayıtlarda geçtiği için yeniden kullanılmaz.

### Sunucu
- `HangarRules`: kilit denetimleri, yeni hata `SkillTooLow` ("Lazer 3 gerekir"); yükseltme komutları kalkar.
- `Map`:
  - deneyim kaynakları, destek yeteneklerinin yönleri ve "sayılmaz" kuralları tek yerde;
  - her roketatarın kendi dolumu, Space ile dolu olanların hepsi;
  - tetiklenen özellikler.
- Deneyim pilot başına toplanır, değişenler saniyede bir tek pakette gider; seviye atlama ve hat açılması hemen gider.
- Tetiklenen özelliklerin süreleri ve roketatarların dolumları `ShipCarry`'ye (ve testlerine).
- Seviye atlamalar ve saatlik deneyim ölçümü sunucu kaydına yazılır.

### İstemci
- **Yetenekler penceresi (V)** yeniden yapılır:
  - gruplar ve her grupta ana ve destek yetenekleri,
  - deneyim çubukları ve sonraki seviyenin açtıkları,
  - kilitli hatlar ön koşullarıyla,
  - gemi ve dron modeli ağaçları (World of Tanks'teki gibi küçük bir ağaç),
  - serbest deneyim yatırma.
- **Mağaza:** kilitli kartta kilit ve gereksinim ("Lazer 3 · 1.240 / 12.000"); Satın Al kapalı.
- **Hangar:** silah yuvaları; kilitli eşya takılmaz; eşya kutusunda ve bilgi kutusunda model ustalığı.
- **Kaldırılanlar:** Yükseltme penceresi; hızlı erişimde salvo, mayın ve salvo otomasyonu.
- **Kazanç satırı ve Seyir Defteri:** seviye atlama ve hat açılması ("Yeni hat açıldı: Dronlar"). Her küçük deneyim kazancı yazılmaz.

### Protokol ve testler
- Protokol değişir: deneyim paketi, silah yuvaları, kaldırılan paketler. `NetConfig.ProtocolVersion` artar, gidiş-dönüş testleri eklenir.
- Test edilecekler:
  - eşikler, gereksinimler, açılma sırası;
  - göç (hiçbir şey kilitlenmez, kaldırılan silahlar geri ödenir, yükseltmeler ustalığa döner);
  - "sayılmaz" kuralları;
  - çoklu roketatar dolumu;
  - tetiklenen özellikler ve `ShipCarry`.

## 19. Yetenek sistemine eklenebilecekler

- **Dinlenmiş deneyim (EVE'ye selam):** oyunda olunmayan her saat, bir sonraki oyunda kazanılan deneyimi bir süre ikiye katlayan bir birikim (en fazla ~10 saatlik). Az oynayan oyuncu geride kalmaz, ama yine kullanarak öğrenir.
- **Pilot seviyesi yeteneklerden:** bugünkü XP'li pilot seviyesi yerine yetenek seviyelerinin toplamı (Warframe'deki gibi). Bazı açılmalar ona bağlanabilir.
- **Uzmanlık tavanı (Ultima Online):** uzmanlık seviyelerinin toplamına bir tavan. Her şeyde usta olunmaz, pilot bir rol seçer.
- **Eğitim görevleri:** yeni hat açılınca o hattı tanıtan kısa bir görev (ör. "Kıvılcımlarınla 10 yaratık yok et"), ödülü serbest deneyim.
- **Grup deneyimi:** grupta aynı yaratığa saldıranlar deneyimi paylaşmak yerine her biri kendi payının biraz fazlasını alır (birlikte oynamayı ödüllendirir).
- **Liderlik ve Ticaret grupları:** grup üyelerine küçük bonuslar, satışta daha iyi fiyat.
- **Yetenek sıfırlama (yeniden uzmanlaşma):** uzmanlık seçimini Eter'le değiştirmek.
- **Uzmanlık seçimiyle tetiklenen özellik seçimi:** iki uzmanlıktan biri seçilecekse (karar 13), her biri farklı bir tetiklenen özellik getirebilir.

## 20. Riskler

- **Kayıt bozulması:** göç hangarın neredeyse her yerine dokunuyor. Envanter koruması var (kayıt geçmişi, sürüm koruması); yanlış giden göç paneldeki "Kayıt geçmişi"nden geri alınır.
- **Kredi birikmesi:** yükseltme kalkınca paranın en büyük harcandığı yer gidiyor. Yeni eşyalar, gemiler ve cephane harcamayı sürdürür; gerekirse onarım bedeli gibi yeni harcamalar düşünülür.
- **Fazla tekrar (grind):** eşikler tek yerde, ölçümle ayarlanır.
- **Az model:** hatlarda 2–4 model var; kilitlerin heyecanlı olması için hat başına ~5 model gerekir (Adım 5).
- **Anlaşılırlık:** oyuncu neyin neyi açtığını görmezse sistem görünmez kalır. Yetenekler penceresi, mağaza ve hat açılma yazıları bunu açıkça göstermeli.
- **Silah düzeni değişikliği:** çoklu roketatar ve mayın kalkınca bazı denenmiş kod (salvo, mayın) silinir. Yetenek sisteminden önce, ayrı bir adımda yapılması daha güvenli.

## 21. Yol haritası

Her adımın sonunda oyun oynanabilir. Hepsi tek dalda (`yetenek-sistemi`) yapılır ve adım adım commit'lenir. Onaylanınca `main`'e birleştirilir.

0. **Hazırlık.** ✅ (2026-12-21) `konfigurasyonlar` dalı `main`'e birleştirildi, envanter koruması yapıldı.
1. **Silah düzeni.** Silah yuvaları, birden çok roketatar (her biri kendi dolumuyla, Space hepsini atar); çoklu roketatar ve mayınların kaldırılması, geri ödeme.
2. **Çekirdek: deneyim ve kilitler.**
   - Ana yetenekler, gemi ve dron modeli yetenekleri.
   - `Requirements` ve sunucu denetimleri; açılma sırası ve açılış hediyeleri.
   - Deneyim kaynakları ve "sayılmaz" kuralları.
   - Yeni başlangıç seti, eski pilotların göçü.
   - Arayüz: Yetenekler penceresi, mağaza ve hangarda kilitler, hat açılma yazısı.

   Sonunda yeni pilot zayıf ve dronsuz başlar, savaştıkça yeni şeyler açar.
3. **Parayla yükseltmenin kalkması ve model ustalığı.** Yükseltme penceresi ve Mühendislik gider, ustalık gelir, yükseltme seviyeleri göçle ustalığa döner.
4. **Pasif bonuslar, destek yetenekleri ve tetiklenen özellikler.** Seviye bonusları, 6 destek yeteneği ve deneyim yönleri, 3. seviye özellikleri; sunucu kaydına dengeleme ölçümleri.
5. **Katalog genişletme.** Her hatta ~5 model, Muhafız dronu, uzmanlıklar; boş seviyeler de bir şey açar.
6. **Madencilik.** Asteroit alanları, cevherler, maden araçları, madencilik yetenekleri, madencilik gemileri, satış ve rafine.
7. **Sonra:** oyuncu savaşından sınırlı deneyim, bölüm 19'dan seçilenler, gaz toplama.

## 22. Karar bekleyenler

Önerilerim yanlarında. Kararlaştırılanlar: aktif beceri yok, parayla yükseltme yok, roketatarlar silah yuvasında, çoklu roketatar ve mayın yok, dronlar ve pet sonradan açılır, savunma hattı şimdilik yok.

1. **Seviye nasıl atlanır?** Öneri: deneyim dolunca kendiliğinden. Seçenek: deneyim puana dönüşür, oyuncu harcar.
2. **Kaç seviye?** Öneri: 5 seviye ve uzmanlıklar. Seçenek: 10 seviye; ödüller daha küçük ama daha sık gelir.
3. **Model ustalığı model başına mı (pilotun), eşya başına mı?** Öneri: model başına (bölüm 13).
4. **Kale ve Titan** tek savaş zincirinde ara basamak mı olsun, yoksa ileride savunma hattına ayrılıp o zamana kadar satıştan mı kalksın? Öneri: zincirde kalsınlar.
5. **Silah yuvası sayısı:** bugünkü lazer yuvası + 1 mi? Öneri: evet.
6. **Space** dolu bütün roketatarları birden mi atsın? Öneri: evet (çoklu roketatarın yerini tutar).
7. **Açılış hediyesi:** hat açılınca ilk modelden bir tane hediye edilsin mi (pet dahil)? Öneri: evet.
8. **Açılma sırası** (bölüm 8: roket Lazer 2'de, dron Lazer 2 + Kalkan 2'de, pet Dron Kontrolü 2'de) uygun mu?
9. **Eski pilotlar:** sahip olduklarına yetecek seviyeler mi verilsin, herkes sıfırdan mı başlasın? Öneri: seviyeler verilsin; şu an yalnızca test pilotları olduğu için sıfırlamak da mümkün.
10. **Oyunculara verilen hasar deneyim versin mi?** Öneri: ilk sürümde hayır; sonra hedef başına sınırlı olarak.
11. **Madenciliğin ekonomideki yeri:** cevher krediye mi satılsın, hammaddeye mi dönüşsün, ileride üretimde (crafting) mi kullanılsın? Öneri: ilk ikisi; üretim sonra. Adım 6'da kesinleşir.
12. **Gri yaratık kuralı olsun mu?** Yeteneğin çok altındaki yaratıklar daha az deneyim verir. Öneri: evet, yumuşak bir hâliyle.
13. **Her hatta tek uzmanlık mı, iki uzmanlıktan seçim mi?** (Kullanıcı sonra karar verecek.)
    - Tek uzmanlık: hat 5 olunca ör. Lazer Uzmanlığı açılır. Basit ve anlaşılır.
    - İki uzmanlık, biri seçilir: ör. Ağır Lazer (daha çok hasar, daha yavaş atış) ya da Hızlı Lazer (daha az hasar, hızlı atış, daha iyi isabet). Aynı hatta farklı oyun tarzları çıkar; ikisi de alınabilir ama ikincisi çok daha yavaş ilerler.
    - Öneri: ilk sürümde tek uzmanlık, seçimli uzmanlıklar katalog genişleyince.
14. **Bölüm 19'dan hangileri?** Öneri: dinlenmiş deneyim ve eğitim görevleri Adım 4'le birlikte; öbürleri sonra.
