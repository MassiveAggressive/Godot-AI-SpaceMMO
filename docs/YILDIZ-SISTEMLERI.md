# Yıldız Sistemleri (plan)

**Güncelleme (2026-12-26):** sistem içindeki kapılar kalktı; sistem içinde warp yapılır, sistemler arasına dış gezegendeki tek portaldan geçilir, korsanların tek yönlü yolu yok (`WARP-SISTEMI.md`). Aşağıda kapılarla ilgili yazılanlar ilk hâldir.

Durum: kullanıcı onayladı (2026-12-24). 1. adım (gezegenler) ve 3. adımın Yıldız Sistemi penceresi ile kapı adları ile 2. adım (uydular) kodlandı; sıradaki 4. adım (gezegenlerin uzayda görünüşü). Çizimli hâli: https://claude.ai/artifact/Y6WqQzGX1ob8PWMAntJ2XP. Etkileşimli galaksi haritası (84 harita, bilgi, rota): https://claude.ai/artifact/1HeQu4M3ACK55K2Q4yjXUR

Bugünkü 42 harita sekiz yıldız sisteminin gezegenleri olur, bunlara 42 yeni uydu haritası eklenir: toplam 84 harita. Her fraksiyonun iki komşu sistemi vardır: ana sistem (x-1..x-5) ve dış sistem (x-6..x-10). Bugünkü haritaların kodları ve kimlikleri, kademeleri, yaratıkları ve kayıtlar değişmez; değişen, bağlantılar, 4-1'de ölenin doğduğu üs, görünüm ve yeni uydulardır.

## 1. Kurallar

1. **x-y gezegen, x-y-z uydudur** (kullanıcının kararı, 2026-12-24): 1-3 bir gezegendir, 1-3-1 onun ilk uydusudur. Uydu sayısı gezegen başına rastgeledir (kullanıcının kararı, 2026-12-24): hiç olmayabilir, en fazla üç olur; ortak ve korsan gezegenlerinin de uydusu olur.
2. **Uydu yalnızca gezegenine bağlıdır:** yol üstünde değildir, gidilir ve aynı kapıdan dönülür.
3. **Üs en içte:** x-1 ve x-10 yıldıza en yakın yörüngededir; bu haritalardan başka sisteme kapı çıkmaz.
4. **Tek dış portal gezegeni** (kullanıcının kararı, 2026-12-24): bir sistemden dışarı yalnızca en dış yörüngedeki gezegenden çıkılır: ana sistemde x-5, dış sistemde x-6, öbür sistemlerde 4-1 ve 5-1. Ana sistemlerin ve Kızıl Pus'un tek portalı vardır; yol üstündeki gezegenler (x-6, 4-1) komşu sistem başına bir portal taşır.
5. **Her yörüngede tek gezegen** (kullanıcının kararı, 2026-12-24): aynı yörüngeyi iki gezegen paylaşmaz; bir gezegenin uyduları da ayrı yörüngelerdedir.
6. **İki sistem komşudur:** x-5'ten x-6'ya doğrudan geçilir (bugün araya 4-1 giriyor).
7. **Numara bölgesi bölünmez** (kullanıcının kararı, 2026-12-24): 4-1..4-6 tek sistemdir, 5-1..5-6 tek sistemdir. Yalnızca fraksiyonların ikişer sistemi vardır (x-1..x-5, x-6..x-10).
8. **Hâkimiyet sabittir:** sistem hep o fraksiyonundur (`MapDefinition.Owner`); başkaları girebilir ve savaşabilir, ele geçirme yok.

## 2. Sistemler

| Sistem (ad öneri) | Haritalar | Sahibi | En dış yörünge (dış portal burada) | İç yörüngeler, dıştan içe |
|---|---|---|---|---|
| Aurelia | 1-1..1-5 | Helion | 1-5 | 1-4, 1-3, 1-2, 1-1 (üs) |
| Halkyon | 1-6..1-10 | Helion | 1-6 | 1-7, 1-8, 1-9, 1-10 (üs) |
| Noktis | 2-1..2-5 | Vanta | 2-5 | aynı düzen |
| Umbra | 2-6..2-10 | Vanta | 2-6 | aynı düzen |
| Ferrum | 3-1..3-5 | Kestrel | 3-5 | aynı düzen |
| Kobalt | 3-6..3-10 | Kestrel | 3-6 | aynı düzen |
| Kesişim | 4-1..4-6 | ortak | 4-1 | 4-2, 4-3 (asteroit halkalı, madencilik), 4-4, 4-5 (uberler), 4-6 (en güçlü bosslar) |
| Kızıl Pus | 5-1..5-6 | korsan | 5-1 | 5-2, 5-3, 5-5, 5-6, 5-4 (karakol) |

Sistemler arası bağlantılar: x-5 ↔ x-6 (üç fraksiyonda), x-6 ↔ 4-1 (üç fraksiyonda), 4-1 ↔ 5-1; hepsi iki yönlü. Kesişim'in iç bağlantıları bugünkü gibi kalır. Kızıl Pus'un içi tek yönlü kalır: 5-1 → 5-2 ya da 5-3 → 5-4 → 5-5 ya da 5-6 → 5-1.

Aurelia, Noktis ve Ferrum oyunun ilk hâlindeki ana harita adlarıdır.

## 3. Bir fraksiyonun haritaları

| Gezegen | Yörünge | Görünüşü (taslak) | Bağlandığı gezegenler |
|---|---|---|---|
| x-1 (üs) | 1, en iç | Dünya benzeri | x-2, x-3 |
| x-2 | 2 | Mars benzeri kızıl çöl | x-1, x-3 |
| x-3 | 3 | Jüpiter benzeri gaz devi | x-1, x-2, x-4, x-5 |
| x-4 | 4 | koyu, volkanik | x-3, x-5 |
| x-5 | 5, en dış | buz devi | x-3, x-4, x-6 |
| x-6 | 5, en dış | buzla kaplı | x-5, x-7, x-8, 4-1 |
| x-7 | 4 | halkalı | x-6, x-8 |
| x-8 | 3 | fırtınalı gaz devi | x-6, x-7, x-9, x-10 |
| x-9 | 2 | lav kaplı | x-8, x-10 |
| x-10 (üs) | 1, en iç | şehir ışıklı, metal | x-8, x-9 |

Değişen bağlantılar:

- Her fraksiyonda: x-5 ↔ 4-1 yerine x-5 ↔ x-6; x-9 ↔ 4-4 kalkar; x-4 ↔ x-2 yerine x-4 ↔ x-3 ve x-4 ↔ x-5; ayrıca her uydu ile gezegeni.
- Ortak ve korsan haritalarında: tek yönlü 4-6 → 5-1 yerine iki yönlü 4-1 ↔ 5-1; 5-5 → 4-6 ve 5-6 → 4-5 yerine ikisi de → 5-1.

Gezegenler arası bağlantı sayısı 57 kalır, uydularla toplam 99 olur.

### Uydular

Her gezegenin uydu sayısı (0–3) ve her uydunun işi ayrı ayrı rastgele çekildi; sonuç sabittir ve `MapCatalog`'a bu tablodan yazılır. Çekiliş, toplamlar dengeli çıkana kadar yinelendi: her fraksiyonda on uydu (beşi maden, beşi av; her ana sistemde en az bir maden), ortak ve korsan sistemlerinde altışar. Harfler uydu sırasıyladır: `ma` = birinci uydu maden, ikincisi av; `k` kristal.

| Gezegen | Helion | Vanta | Kestrel |
|---|---|---|---|
| x-1 | mm | – | ama |
| x-2 | mm | – | – |
| x-3 | – | ma | m |
| x-4 | a | a | a |
| x-5 | – | a | m |
| x-6 | a | – | am |
| x-7 | – | – | a |
| x-8 | m | mam | – |
| x-9 | aa | – | – |
| x-10 | a | mma | m |

| Kesişim | Uyduları | Kızıl Pus | Uyduları |
|---|---|---|---|
| 4-1 | – | 5-1 | – |
| 4-2 | m | 5-2 | kaa |
| 4-3 | aa | 5-3 | k |
| 4-4 | – | 5-4 | a |
| 4-5 | – | 5-5 | – |
| 4-6 | maa | 5-6 | k |

Her uydunun tek bir işi vardır, kademesi gezegenininkidir; haritası küçüktür (öneri 1400 × 840 m, aynı 5:3 oranı). Uyduların kapıları tek yönlü değildir, korsanlarda da gezegenine dönülür. Bir gezegenin uyduları ayrı yörüngelerdedir.

| İşi | İçinde ne var (taslak) |
|---|---|
| maden | gezegenindeki madenlerin iki kat alanı, az yaratık |
| av | gezegenindeki yaratıkların kalabalık sürüleri, bosslarıyla; uberler yalnızca 4-5'te kalır |
| kristal (Kızıl Pus) | küçük Kuvars ve Ametist alanları, az korsan |

Bugün iki kat maden alanı çıkmaz olduğu için x-4'tedir (`MapContents.QuietTier`); x-4 yol üstünde bir gezegen olunca bu iş maden uydularına geçer, x-4 öbür gezegenler kadar maden taşır.

| Yol | Bugün (atlayış) | Yeni (atlayış) |
|---|---|---|
| x-1 → x-10 | 6 | 5 |
| x-1 → 4-1 | 3 | 4 |
| x-10 → 4-1 | 3 | 3 |
| x-10 → 4-4 | 2 | 5 |
| x-10 → 4-5 | 3 | 6 |
| x-10 → 4-6 | 4 | 7 |
| x-10 → 5-1 | 5 | 4 |
| x-10 → başka fraksiyonun x-10'u | 4 | 6 |
| x-1 → başka fraksiyonun x-1'i | 6 | 8 |

**Sonucu:** 4-1 galaksinin tek kavşağı olur. Pilot x-1'den x-10'a ona uğramadan gider, ama başka fraksiyona ve korsanlara giden herkes oradan geçer. Uberler (4-5) ve en güçlü bosslar (4-6) sistemin dibinde kalıp uzaklaşır, korsanlar bir atlayış yaklaşır. Yeni pilot 4-1'e ancak x-6'dan geçerek ulaşır.

## 4. Teknik tasarım

- **Ortak kod (`Shared/World`):** `StarSystemDefinition` ve `StarSystemCatalog` (ad, sahip, ışık rengi, haritaları). `MapDefinition`'a sistem, yörünge numarası, uydusu olduğu gezegen (`Planet`, gezegende boş) ve görünüş türü eklenir. `MapCatalog.FactionGates`, `SharedGates`, `OneWayLinks` ve `SideOf` yeni bağlantılara göre değişir (4-1 ↔ 5-1 iki yönlü olduğu için `OneWayLinks`'ten çıkar). Kapının sistemler arası olup olmadığı iki ucun sisteminden hesaplanır, ayrıca saklanmaz.
- **Kimlikler:** gezegenlerinki aynı kalır (bölge × 100 + numara: 1-3 = 103). Uydununki bölge × 1000 + gezegen × 10 + uydu numarasıdır (1-2-1 = 1021, 2-10-3 = 2103). Kapı kimliği `from * 1000 + to` dört haneli kimliklerde çakışabilir, `from * 10000 + to` olur. `NumberOf` uyduda gezegen numarasını değil 0 döndürmeli ki "3. haritaya git" görevi uyduda sayılmasın.
- **Arkadaş listesindeki hata:** `SocialState` harita kimliğini tek bayt yazıyor; bugün 255'ten büyük kimliklerde (3-x, 4-x, 5-x) haritanın adı yerine yalnızca "Çevrimiçi" görünüyor. Uydularla kesin düzeltilmeli (`ushort`).
- **Yeniden doğma:** 4-1 kademe 5 olduğu için bugün orada ölen x-1'de doğar; 4-1'e artık x-10 daha yakın (3 atlayış, x-1'den 4), bu yüzden ortak ve korsan sistemlerinde ölen hep x-10'da doğar (`MapCatalog.RespawnMapFor`).
- **Kapı yerleri:** en çok kapı 2-8'dedir (dört gezegen, üç uydu: yedi); 4-1'in kapısı 8'den 6'ya iner. Bugünkü sekiz kenar yerine (dört yön, dört köşe) uzun kenarlarda dört yer daha eklenir (genişliğin %30'u ve %70'i, üstte ve altta): on iki yer birbirinden en az 400 m, istasyondan en az 480 m uzakta, testin kurallarına uyuyor (betikle hesaplandı).
- **Protokol:** kapı kimlikleri ve arkadaş listesindeki harita alanı değişir, `NetConfig.ProtocolVersion` artar. Kayıt sürümü değişmez, kayıtlı konumlar geçerli kalır.
- **Testler (`MapCatalogTests`):** bağlantı listesi ve üsler arası atlayış sayısı (6 → 5) güncellenir. Yeni testler: her sistemde dışarı kapısı olan tek gezegen var ve o en dış yörüngede; aynı yörüngede iki gezegen yok; üs ve karakol en iç yörüngede; her harita tam bir sistemde; uydunun tek kapısı var ve gezegenine gider.
- **Sunucular:** paneldeki paylaşım aynı kalır (B süreci Kestrel). 3-5 ↔ 3-6 süreç içindedir; süreçler arası tek bağlantı 4-1 ↔ 3-6 kalır (bugün 4-1 ↔ 3-5, 4-1 ↔ 3-6 ve 4-4 ↔ 3-9). Harita sayısı ikiye katlandığı için boş haritanın maliyeti ölçülür; gerekirse içinde oyuncu olmayan harita seyrek işlenir.
- **Yıldız Sistemi penceresi (`StarSystemMap`):** iki görünüm: galaksi (yalnızca yıldızlar ve aralarındaki bağlantılar) ve sistem (yalnızca odaktaki sistem: yıldız, hepsi gerçek ölçekte yörüngeler, gezegenler ve uydular (`StarSystemBodies`), uzaktan parlak nokta görünen gezegenler; uydular gezegene yaklaşınca belirir); yakınlaştıkça biri öbürüne dönüşür: yıldızlar sistemlerin boyuna göre çok uzakta durur, sistem yaklaşana kadar parlak bir noktadır, sonra küçükten başlayarak belirir (kullanıcı, 2026-12-26). Öbür sistemlere giden çizgiler sistem görünümünde yoktur (kullanıcı, 2026-12-25). Bulunulan sistemle açılır. Test ışınlanması sistem görünümünde çalışır.
- **Uzay (`MapView`):** gök cismi gemilerin düzleminin çok altında durur; kamera ufkun altına baktığı için gökyüzü zaten görünmez, yıldız yalnızca ışığın rengiyle belli olur. Gök cisimleri gölgelendiriciyle koddan çizilir. Sistemler arası kapı (`JumpGate`) daha büyük ve başka renktedir, üstünde sistemin adı da yazar ("1-6 · Halkyon").

## 5. Yapım sırası

1. ✅ **Gezegenler:** sistemler, yörüngeler, yeni bağlantılar, testler, protokol (arkadaş listesi düzeltmesiyle).
2. ✅ **Uydular:** 42 yeni harita, içerikleri, gezegenlerindeki kapılar; sunucu yükü ve gelir (`SpaceMMO.EconomySim`) yeniden ölçülür.
3. **Pencere ve adlar:** galaksi ve sistem görünümü ✅ (yakınlaştıkça birbirine dönüşür), kapılarda sistem adları ✅ ve uydular ✅.
4. **Görünüm:** gezegenler, uydular, sisteme göre ışık.

Her adım tek başına oynanabilir durumda biter.

## 6. Öneri olarak uygulanan seçimler (istenirse değişir)

- x-6'da iki portal (x-5'e ve 4-1'e): tek portalı olsa fraksiyonun iki sistemi galaksinin kalanından kopardı.
- 5-1'in portalı iki yönlü: korsanlara giren oradan hemen geri dönebilir (bugün ancak 5-5 ya da 5-6'dan çıkılıyor).
- Uyduların işleri (maden, av, kristal) ve fraksiyon toplamlarının eşitlenmesi.
- Sistem adları.
