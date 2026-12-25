# Gezegenlerin Uzaydaki Görünüşü (plan)

Durum: 1. adım (1-1 ve iki uydusu) kodlandı (2026-12-24), kullanıcı daha gerçekçi istedi, yüzeyler yeniden yapıldı ve gaz devi (1-3) eklendi. Kullanıcının isteğiyle on gezegen türü (1-1..1-10) ve üç uydu türü ayrı ayrı çizildi; Ardından kullanıcı daha çok kalite ve rastgelelik istedi: yüzeyler ayrıntılandı, 84 haritanın hepsi kendi zarlarıyla ayrı görünüş aldı. Görünüşleri ve FPS onay bekliyor. `YILDIZ-SISTEMLERI.md`'deki 4. adımın ayrıntısıdır. Çizimli hâli: https://claude.ai/artifact/9D6ruii4cTSXUiApSKFPTP

## Özet

Her haritada geminin altında o haritanın gök cismi 3D olarak durur: gezegen haritasında gezegen ve uyduları, uydu haritasında uydu ve arkasında gezegeni. En arkadaki yıldızlar ve bulutsu sabit görseldir. Sistemin yıldızı görünmez, ışığının rengi gemilere ve gezegene vurur.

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
| Gezegen, uydular | −1.800 … −5.100 m (haritanın boyuna göre) | yeni, 3D |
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

## Gezegen ve uydu türleri

84 harita için 84 ayrı resim çizilmez. Birkaç gölgelendirici her haritaya başka renk ve başka desen verir. Haritaya girince ekran kartı gök cisimlerinin yüzeyini bir kez dokulara boyar; oyunda dosyası yoktur, haritadan çıkınca silinir.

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

- **Rastgelelik:** her haritanın deniz payı, bulutu, buzulu, krater ve yarık sayısı, bant ve fırtınaları, eğimi, rengi ve (gaz devlerinde bazen) ince halkası haritanın kimliğinden bir kez çekilir. Uydular da çeşitlidir: maden uydularının bir kısmı buzlu, av uydularının bir kısmı çöl ya da volkaniktir.
- **Fraksiyon farkı:** 1-3, 2-3 ve 3-3 aynı türdür, ama renk tonları, desenleri ve ışıkları ayrıdır.
- **Pencereyle uyum:** renkler Yıldız Sistemi penceresindekilerle aynı tablodan okunur. Haritada mavi görünen gezegen uzayda da mavidir.

## Işık, okunurluk ve performans

**Işık.** Her sistemin yıldız rengi pencerede zaten var (Aurelia sarı, Kızıl Pus kırmızı). Gemilere vuran ışık bu renge kısmen kayar, geminin kendi renkleri tanınır kalır. Gezegen gemilerle aynı yandan, sağ üstten ve kameranın arkasından aydınlanır; sol kenarı gecedir.

**Okunurluk.** Savaş her zaman gezegenden önce gelir:

- Gezegenler koyu ve soluk tutulur, parlama (glow) eşiğinin altında kalır.
- Kızıl gezegenin üstünde kırmızı lazer, açık renkli buzun üstünde isim ve can çubuğu ayrıca denenir.
- Desenler iri tutulur; küçük, keskin ayrıntı gemi ve maden sanılabilir.

**Performans.** Hedef, 1080p'de kare başına en fazla 1 ms ek ekran kartı süresidir. Bu bir hedeftir, henüz ölçülmedi: bulut makinesinde ekran kartı yok, ölçüm senin bilgisayarında paneldeki FPS testiyle yapılır.

- Haritada en fazla bir büyük cisim, üç uydu çizilir.
- Ayarlar ▸ Grafik'e "Uzay ayrıntısı" gelir: Düşük'te bulut ve atmosfer kapanır. Mobil için de bu kullanılır.
- Gölgelendiriciler oyun açılırken hazırlanır ki haritaya girişte takılma olmasın.

## Teknik tasarım

- **İstemci, sunucusuz:** `shared/` ve `server/` değişmez, protokol ve kayıt sürümü aynı kalır.
- **`Core/Space/PlanetLook`:** harita kimliğinden görünüş (tür, renkler, desen tohumu, hava, boyut). 2. adımda `StarSystemMap.LookOf` da buradan okur. Sistemlerin ışık ve bulutsu renkleri `StarLook`'tadır.
- **`Core/Space/SpaceSky`:** haritaya girince gök cisimlerini kurar. Her cisim kameraya bakan bir karedir; küre, yüzey, bulut, gece yüzü ve atmosfer gölgelendiricide piksel başına hesaplanır. Işığı sahneden değil kendi yön parametresinden alır, çünkü sahnenin güneşi kameranın arkasındadır ve gezegeni dümdüz aydınlatırdı.
- **`Core/Space/PlanetMaps`:** haritaya girince cismin renk, kabartma ve bulut dokularını ekran kartında bir kez boyar (`PlanetMap.gdshaderinc`); genişlikleri ekranın gerçek piksellerine göre 256–4096. Her karede yalnızca dokular okunur, bu yüzden yüzey istenen kadar ayrıntılı olabilir.
- **Bulutsu:** haritaya girince bir kez dokuya çizilir (16 bit, renk basamağı olmasın diye), sonra kamerayla gider.
- **Derinlik:** cisimler derinliğin en uzak ucuna yazılır; kameranın `far`'ı değişmez.
- **Test:** 84 haritanın her birinin bir görünüşü olduğu denetlenir. Görünüş istemcidedir ve test projesi istemciyi görmez, bu yüzden denetim debug derlemede açılışta yapılır.

## Yapım adımları

1. ✅ **Deneme haritası (1-1):** Dünya benzeri gezegen, iki uydusu ve arka plan; ardından gaz devi (1-3) ve öbür türlerin birer örneği (1-2..1-10, 1-4-1, 5-2-1). Ekran görüntüleri ve FPS testi; burada durup onayını beklerim.
2. ✅ **Bütün gezegenler** (denemede, onay bekliyor): on fraksiyon türü (çizimleri hazır) öbür iki fraksiyonun renkleriyle, Kesişim'in ve Kızıl Pus'un altışar gezegeni.
3. ✅ **Uydu haritaları** (denemede, onay bekliyor): 42 uydunun yüzeyi, arkalarında gezegenleri.
4. **Sistem ışıkları ve ayar:** sekiz sistemin ışığı ve bulutsu rengi, "Uzay ayrıntısı" ayarı, bütün türlerde okunurluk denemesi.

Her adım tek başına oynanabilir durumda biter.

## Kararlar

**Yıldız uzayda görünmez** (kullanıcının kararı, 2026-12-24): 1-1'de denendi, ışık kameranın arkasından gelirken yıldızın önde durması yanlış görünüyordu. Gezegenler gemilerle aynı yandan aydınlanır; yıldızın yalnızca ışığının rengi görülür.
