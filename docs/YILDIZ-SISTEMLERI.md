# Yıldız Sistemleri (plan)

Durum: plan, kullanıcının onayını bekliyor (2026-12-24). Çizimli hâli: https://claude.ai/artifact/Y6WqQzGX1ob8PWMAntJ2XP. Etkileşimli galaksi haritası (60 harita, bilgi, rota): https://claude.ai/artifact/1HeQu4M3ACK55K2Q4yjXUR

Bugünkü 42 harita dokuz yıldız sisteminin gezegenleri olur, bunlara 18 yeni uydu haritası eklenir: toplam 60 harita. Her fraksiyonun iki komşu sistemi vardır: ana sistem (x-1..x-5) ve dış sistem (x-6..x-10). Bugünkü haritaların kodları ve kimlikleri, kademeleri, yaratıkları, yeniden doğma ve kayıtlar değişmez; değişen, bağlantılar, görünüm ve yeni uydulardır.

## 1. Kurallar

1. **x-y gezegen, x-y-z uydudur** (kullanıcının kararı, 2026-12-24): 1-3 bir gezegendir, 1-3-1 onun ilk uydusudur. Bir gezegenin hiç uydusu olmayabilir, birden fazla da olabilir.
2. **Uydu yalnızca gezegenine bağlıdır:** yol üstünde değildir, gidilir ve aynı kapıdan dönülür.
3. **Üs en içte:** x-1 ve x-10 yıldıza en yakın yörüngededir; bu haritalardan başka sisteme kapı çıkmaz.
4. **Çıkış en dışta:** başka sisteme giden kapılar yalnızca en dış yörüngededir (ana sistemde x-5, dış sistemde x-6).
5. **İki sistem komşudur:** x-5'ten x-6'ya doğrudan geçilir (bugün araya 4-1 giriyor).
6. **Hâkimiyet sabittir:** sistem hep o fraksiyonundur (`MapDefinition.Owner`); başkaları girebilir ve savaşabilir, ele geçirme yok.

## 2. Sistemler

| Sistem (ad öneri) | Haritalar | Sahibi | En dış yörünge (sistemler arası kapılar) | İç yörüngeler |
|---|---|---|---|---|
| Aurelia | 1-1..1-5 | Helion | 1-5 | 1-4, 1-3, 1-2, 1-1 (üs) |
| Halkyon | 1-6..1-10 | Helion | 1-6 | 1-7, 1-8, 1-9, 1-10 (üs) |
| Noktis | 2-1..2-5 | Vanta | 2-5 | aynı düzen |
| Umbra | 2-6..2-10 | Vanta | 2-6 | aynı düzen |
| Ferrum | 3-1..3-5 | Kestrel | 3-5 | aynı düzen |
| Kobalt | 3-6..3-10 | Kestrel | 3-6 | aynı düzen |
| Kesişim | 4-1..4-4 | ortak | 4-1 ve 4-4, karşılıklı iki uçta | 4-2, 4-3 (asteroit halkalı, madencilik) |
| Uçurum | 4-5, 4-6 | ortak | ikisi de | yok, ortada sönmüş bir yıldız |
| Kızıl Pus | 5-1..5-6 | korsan | 5-1 (giriş), 5-5 ve 5-6 (çıkış) | 5-2, 5-3; en içte karakol 5-4 |

Aurelia, Noktis ve Ferrum oyunun ilk hâlindeki ana harita adlarıdır. Ortak ve korsan sistemlerinin başlangıçta uydusu yoktur.

## 3. Bir fraksiyonun haritaları

| Gezegen | Yörünge | Görünüşü (taslak) | Bağlandığı gezegenler | Uyduları |
|---|---|---|---|---|
| x-1 (üs) | 1, en iç | Dünya benzeri | x-2, x-3 | yok |
| x-2 | 2 | Mars benzeri kızıl çöl | x-1, x-3 | x-2-1 |
| x-3 | 3 | Jüpiter benzeri gaz devi | x-1, x-2, x-4, x-5 | x-3-1, x-3-2 |
| x-4 | 4 | koyu, volkanik | x-3, x-5 | yok |
| x-5 | 5, en dış | buz devi | x-3, x-4, x-6, 4-1 | yok |
| x-6 | 5, en dış | buzla kaplı | x-5, x-7, x-8, 4-4 | yok |
| x-7 | 4 | halkalı | x-6, x-8 | x-7-1, x-7-2 |
| x-8 | 3 | fırtınalı gaz devi | x-6, x-7, x-9, x-10 | yok |
| x-9 | 2 | lav kaplı | x-8, x-10 | x-9-1 |
| x-10 (üs) | 1, en iç | şehir ışıklı, metal | x-8, x-9 | yok |

Değişen bağlantılar (her fraksiyonda): x-6 ↔ 4-1 yerine x-6 ↔ x-5; x-9 ↔ 4-4 yerine x-6 ↔ 4-4; x-4 ↔ x-2 yerine x-4 ↔ x-3 ve x-4 ↔ x-5; ayrıca her uydu ile gezegeni. Gezegenler arası bağlantı 57'den 60'a, uydularla toplam 78'e çıkar. Ortak ve korsan haritalarının kendi aralarındaki bağlantılar aynı kalır.

### Uydular

Her uydunun tek bir işi vardır: maden ya da av. Kademesi gezegenininkidir; haritası küçüktür (öneri 1400 × 840 m, aynı 5:3 oranı).

| Uydu | İşi | İçinde ne var (taslak) |
|---|---|---|
| x-2-1 | maden | iki kat Demir ve Bakır alanı, az yaratık; yeni madenciler için |
| x-3-1 | maden | iki kat Demir ve Bakır alanı, az yaratık |
| x-3-2 | av | kalabalık Hermes ve Spartakus, bossları |
| x-7-1 | maden | iki kat Bakır ve Nikel alanı, az yaratık |
| x-7-2 | av | kalabalık Attila ve Kybele, bossları |
| x-9-1 | av | Fenrir ve Ymir, bossları |

Bugün iki kat maden alanı çıkmaz olduğu için x-4'tedir (`MapContents.QuietTier`); x-4 yol üstünde bir gezegen olunca bu iş uydulara geçer, x-4 öbür gezegenler kadar maden taşır.

| Yol | Bugün (atlayış) | Yeni (atlayış) |
|---|---|---|
| x-1 → x-10 | 6 | 5 |
| x-10 → 4-4 | 2 | 3 |
| x-10 → 4-5 | 3 | 4 |
| x-10 → 5-1 | 5 | 6 |
| x-10 → başka fraksiyonun x-10'u | 4 | 6 |
| x-1 → başka fraksiyonun x-1'i | 6 | 6 |

**Sonucu:** 4-1 artık zorunlu geçiş değildir; pilot hiç ortak haritaya girmeden x-10'a ulaşabilir, fraksiyonlar 4-1'de daha az karşılaşır.

## 4. Teknik tasarım

- **Ortak kod (`Shared/World`):** `StarSystemDefinition` ve `StarSystemCatalog` (ad, sahip, ışık rengi, haritaları). `MapDefinition`'a sistem, yörünge numarası, uydusu olduğu gezegen (`Planet`, gezegende boş) ve görünüş türü eklenir. `MapCatalog.FactionGates` ve `SideOf` yeni bağlantılara göre değişir. Kapının sistemler arası olup olmadığı iki ucun sisteminden hesaplanır, ayrıca saklanmaz.
- **Kimlikler:** gezegenlerinki aynı kalır (bölge × 100 + numara: 1-3 = 103). Uydununki bölge × 1000 + gezegen × 10 + uydu numarasıdır (1-3-1 = 1031, 1-10-2 = 1102). Kapı kimliği `from * 1000 + to` dört haneli kimliklerde çakışabilir, `from * 10000 + to` olur. `NumberOf` uyduda gezegen numarasını değil 0 döndürmeli ki "3. haritaya git" görevi uyduda sayılmasın.
- **Arkadaş listesindeki hata:** `SocialState` harita kimliğini tek bayt yazıyor; bugün 255'ten büyük kimliklerde (3-x, 4-x, 5-x) haritanın adı yerine yalnızca "Çevrimiçi" görünüyor. Uydularla kesin düzeltilmeli (`ushort`).
- **Kapı yerleri:** x-3'ün altı kapısı olur (x-1, x-2, x-4, x-5 ve iki uydu), x-7'nin ve x-5'in dörder. x-9'un uydusu eski 4-4 kapısının yerine gelir. 4-1'in kapısı 8'den 5'e iner, 4-4'ünki 6 kalır. Bu yerler testin kapı aralığı ve istasyon uzaklığı kurallarına uyuyor (betikle hesaplandı).
- **Protokol:** kapı kimlikleri ve arkadaş listesindeki harita alanı değişir, `NetConfig.ProtocolVersion` artar. Kayıt sürümü değişmez, kayıtlı konumlar geçerli kalır.
- **Testler (`MapCatalogTests`):** bağlantı listesi ve üsler arası atlayış sayısı (6 → 5) güncellenir. Yeni testler: sistemler arası kapı yalnızca en dış yörüngede; üs ve karakol en iç yörüngede; her harita tam bir sistemde; uydunun tek kapısı var ve gezegenine gider.
- **Sunucular:** paneldeki paylaşım aynı kalır (B süreci Kestrel). 3-5 ↔ 3-6 artık süreç içinde, 4-4 ↔ 3-6 süreçler arası olur (eskiden 4-4 ↔ 3-9).
- **Yıldız Sistemi penceresi (`StarSystemMap`):** iki görünüm: galaksi (dokuz sistem) ve sistem (yıldız, yörüngeler, haritalar). Bulunulan sistemle açılır. Test ışınlanması sistem görünümünde çalışır.
- **Uzay (`MapView`):** gök cismi gemilerin düzleminin çok altında durur; kamera ufkun altına baktığı için gökyüzü zaten görünmez, yıldız yalnızca ışığın rengiyle belli olur. Gök cisimleri gölgelendiriciyle koddan çizilir. Sistemler arası kapı (`JumpGate`) daha büyük ve başka renktedir, üstünde sistemin adı da yazar ("1-6 · Halkyon").

## 5. Yapım sırası

1. **Gezegenler:** sistemler, yörüngeler, yeni bağlantılar, testler, protokol (arkadaş listesi düzeltmesiyle).
2. **Uydular:** 18 yeni harita, içerikleri, gezegenlerindeki kapılar; sunucu yükü ve gelir (`SpaceMMO.EconomySim`) yeniden ölçülür.
3. **Pencere ve adlar:** galaksi ve sistem görünümü, kapılarda ve küçük haritada sistem adları.
4. **Görünüm:** gezegenler, uydular, sisteme göre ışık.

Her adım tek başına oynanabilir durumda biter.

## 6. Onay bekleyen seçimler

- Ortak sisteme iki ayrı yol: x-5 → 4-1, x-6 → 4-4.
- Sistem içinde de bugünkü kapılar kullanılır (EVE'deki kapısız sıçrama sonra eklenebilir).
- Uyduların dağılımı ve işleri: her fraksiyonda altı uydu, üç fraksiyonda aynı.
- Sistem adları.
