# Gezegenlerin Uzaydaki Görünüşü (plan)

Durum: plan, kodlanmadı (2026-12-24). `YILDIZ-SISTEMLERI.md`'deki 4. adımın ayrıntısıdır. Çizimli hâli: https://claude.ai/artifact/9D6ruii4cTSXUiApSKFPTP

## Özet

Her haritada geminin altında o haritanın gök cismi 3D olarak durur: gezegen haritasında gezegen ve uyduları, uydu haritasında uydu ve arkasında gezegeni. En arkadaki yıldızlar ve bulutsu sabit görseldir. Sistemin yıldızı uzakta parlak bir disk olarak görünür, rengi gemilere ve gezegene vurur.

- **Yalnızca görüntü:** çarpışma, iniş ve sunucu değişikliği yok; savaş, hareket ve protokol aynı kalır.
- **Hareket:** gezegen kendi çevresinde yavaşça döner, bulutları biraz daha hızlı. Haritayı baştan başa uçunca gezegen ekranda genişliğin yaklaşık üçte biri kadar kayar, böylece uzaklığı hissedilir.
- **Önce 1-1:** tek harita yapılır, ekran görüntüsü ve FPS ölçümü sana gelir. Beğenmeden öbür haritalara geçilmez.

## Sahnenin katmanları

Kamera her zaman aşağı bakar ve ufku hiç görmez. Bu yüzden her şey gemilerin altına yerleşir; yukarıya gökyüzü çizmek boşa gider.

| Katman | Yükseklik | Nasıl çizilir |
|---|---|---|
| Kamera | +6 … +52 m | bugünkü gibi |
| Gemiler, lazerler, kutular | 0 m | bugünkü gibi |
| İstasyon, kapılar, toz | −4 … −90 m | bugünkü gibi |
| Gezegen, uydular, yıldız | −1.800 … −5.100 m (haritanın boyuna göre) | yeni, 3D |
| Uzak yıldızlar, bulutsu | sonsuz | yeni, sabit görsel; sisteme göre renklenir |

- **Uzaklık:** gök cismi haritanın genişliğinin iki katı uzakta, ufkun 40° altında durur. Hesapladığım bütün konumlarda (haritanın köşeleri, kenarları ve ortası; en yakın ve en uzak yakınlaştırma) merkezi ekranda kalıyor.
- **Boyut:** ekranın kapladığı payı aşağıdaki gibidir (16:9 ekran). Büyükler gaz devleridir.

| Cisim | Görünen yarıçap | Ekranın payı |
|---|---|---|
| Kayalık gezegen | 10–12° | %6–9 |
| Gaz devi, buz devi | 14–17° | %13–19 |
| Uydu (kendi haritasında) | 14° | %13 |
| Gezegen (uydusunun haritasında) | 5–7° | %2–3 |
| Uydular (gezegenin haritasında) | 1–2,5° | %1'den az |
| Yıldız | 1,5–4°, iç yörüngede büyük | %1'den az |

## Gezegen ve uydu türleri

84 harita için 84 ayrı resim çizilmez. Birkaç gölgelendirici ve ortak gürültü dokusu, her haritaya başka renk ve başka desen verir. Dört ortak doku yaklaşık 6 MB tutar; harita başına bir doku (2048 × 1024) yaklaşık 235 MB tutardı.

| Harita | Görünüşü | Ayırt eden |
|---|---|---|
| x-1 | Dünya benzeri | okyanus, kıtalar, bulut |
| x-2 | kızıl çöl | kanyonlar, ince toz |
| x-3 | gaz devi | yatay bantlar, leke |
| x-4 | volkanik | koyu taş, ince lav çatlakları |
| x-5 | buz devi | düz mavi, soluk bantlar |
| x-6 | buzla kaplı | beyaz yüzey, mavi çatlaklar |
| x-7 | halkalı | geniş halka ve gölgesi |
| x-8 | fırtınalı gaz devi | koyu mavi, girdaplar |
| x-9 | lav kaplı | parlayan lav denizleri |
| x-10 | şehir ışıklı, metal | gece yüzünde ışıklar |
| 4-1..4-6 | altı ayrı gezegen | 4-2 ve 4-3 asteroit halkalı, 4-5 mor, 4-6 çok koyu |
| 5-1..5-6 | kızıl, kurak | 5-5 mor kristalli, 5-4 gri metal |
| Maden uyduları | gri, kraterli | korsanlarda mor kristalli |
| Av uyduları | kahverengi, yarıklı | |

- **Fraksiyon farkı:** 1-3, 2-3 ve 3-3 aynı türdür, ama renk tonları, desenleri ve ışıkları ayrıdır.
- **Pencereyle uyum:** renkler Yıldız Sistemi penceresindekilerle aynı tablodan okunur. Haritada mavi görünen gezegen uzayda da mavidir.

## Işık, okunurluk ve performans

**Işık.** Her sistemin yıldız rengi pencerede zaten var (Aurelia sarı, Kızıl Pus kırmızı). Gemilere vuran ışık bu renge kısmen kayar, geminin kendi renkleri tanınır kalır. Gezegen yıldızın durduğu yandan aydınlanır, öbür yanı karanlıktır.

**Okunurluk.** Savaş her zaman gezegenden önce gelir:

- Gezegenler koyu ve soluk tutulur, parlama (glow) eşiğinin altında kalır. Yalnızca yıldız parlar.
- Kızıl gezegenin üstünde kırmızı lazer, açık renkli buzun üstünde isim ve can çubuğu ayrıca denenir.
- Desenler iri tutulur; küçük, keskin ayrıntı gemi ve maden sanılabilir.

**Performans.** Hedef, 1080p'de kare başına en fazla 1 ms ek ekran kartı süresidir. Bu bir hedeftir, henüz ölçülmedi: bulut makinesinde ekran kartı yok, ölçüm senin bilgisayarında paneldeki FPS testiyle yapılır.

- Haritada en fazla bir büyük cisim, üç uydu ve bir yıldız çizilir.
- Ayarlar ▸ Grafik'e "Uzay ayrıntısı" gelir: Düşük'te bulut ve atmosfer kapanır. Mobil için de bu kullanılır.
- Gölgelendiriciler oyun açılırken hazırlanır ki haritaya girişte takılma olmasın.

## Teknik tasarım

- **İstemci, sunucusuz:** `shared/` ve `server/` değişmez, protokol ve kayıt sürümü aynı kalır.
- **`Core/Space/PlanetLook`:** harita kimliğinden görünüş (tür, renkler, desen tohumu, halka). `StarSystemMap.LookOf` ve sistemlerin ışık renkleri (`Charts`) buraya taşınır; pencere de buradan okur.
- **`Core/Space/PlanetView`:** küre düğümü ve gölgelendiricileri (kayalık, gaz, halka, atmosfer, yıldız). Işığı sahneden değil kendi yön parametresinden hesaplar (`unshaded`), çünkü sahnenin güneşi kameranın arkasındadır ve gezegeni dümdüz aydınlatırdı. `SpaceRenderer`'a girmez: haritada birkaç nesnedir.
- **`Core/Space/SpaceBackdrop`:** kamerayla giden arka plan; tek gri tonlu doku, sistemin rengiyle boyanır.
- **`MapView.Build`:** harita değişince gök cisimlerini de kurar. Yer: haritanın merkezinden genişliğin iki katı uzakta, ufkun 40° altında (−Z yönünde).
- **Kamera:** `far` 3000 m'den ~12.000 m'ye çıkar (en geniş haritada cisim 8000 m uzakta). Yakın nesnelerde derinlik titremesi olup olmadığına 1. adımda bakılır; olursa cisim aynı açıyla küçültülüp 3000 m içine alınır.
- **Renk basamakları:** koyu geçişlerde görünürse gölgelendiriciye hafif gürültü (dither) eklenir; 1. adımda bakılır.
- **Test:** 84 haritanın her birinin bir görünüşü olduğu denetlenir. Görünüş istemcidedir ve test projesi istemciyi görmez, bu yüzden denetim debug derlemede açılışta yapılır.

## Yapım adımları

1. **Deneme haritası (1-1):** Dünya benzeri gezegen, iki uydusu, Aurelia'nın yıldızı ve arka plan. Ekran görüntüleri ve FPS testi; burada durup onayını beklerim.
2. **Bütün gezegenler:** on fraksiyon türü üç renk takımıyla, Kesişim'in ve Kızıl Pus'un altışar gezegeni.
3. **Uydu haritaları:** 42 uydunun yüzeyi, arkalarında gezegenleri.
4. **Sistem ışıkları ve ayar:** sekiz sistemin ışığı ve bulutsu rengi, "Uzay ayrıntısı" ayarı, bütün türlerde okunurluk denemesi.

Her adım tek başına oynanabilir durumda biter.

## Senin kararın

**Yıldız uzayda görünsün mü?** Önerim görünsün: küçük bir disk olarak, iç gezegenlerde daha büyük. Kamera aşağı baktığı için yıldız da gemilerin altında durur, oysa gemiler daha iyi seçilsin diye yukarıdan aydınlanmaya devam eder. Bu küçük tutarsızlık istenmezse yıldız çizilmez, yalnızca ışığının rengi görülür. İkisi de 1-1'de denenebilir.
