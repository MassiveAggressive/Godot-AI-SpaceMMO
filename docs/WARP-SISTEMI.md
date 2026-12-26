# Warp Sistemi

Durum: kullanıcının isteğiyle kodlandı (2026-12-26, dal `claude/project-thread-nevar0`); `main`'e birleşmesi onay bekliyor. Öneri olarak yazılan seçimler (süreler, kule yerleri, J J, rakamlar) denenerek değişebilir. Kulelerin ve portalın görünüşü basit şekillerden yapıldı, sonra kendi modelleri gelebilir.

Bir yıldız sisteminin içinde her gezegene ve uyduya J menüsünden warp yapılır. Başka sisteme yalnızca dış gezegenin ortasındaki portaldan geçilir. Sistem içindeki bütün eski kapılar kalkar, yerlerine her haritada iki kule gelir.

## 1. Kararlar (kullanıcı, 2026-12-26)

- Her gezegende ve her uyduda iki kule var. Kulenin çevresi saldırıya korumalı bölgedir.
- Warp ile gidilen yerde hep bir kulede belirilir.
- J, sağ tık menüsü gibi iç içe açılan bir panel açar: gezegenler, yanında kuleleri ve altta uyduları, uydunun yanında onun kuleleri.
- Doğrudan gezegene tıklamak sol kuleye götürür.
- Sistemler arası portal dış gezegenin ortasındadır, ona warp yapılamaz. Her dış gezegende tek portal vardır; bütün komşu sistemlere oradan, seçerek gidilir.
- Portalın çevresi de kuleler gibi saldırıya korumalıdır.
- Şimdilik her yere herkes warp yapabilir, düşman üsleri de dahil. Sınır konup konmayacağı sonra belirlenir (`FIKIRLER.md`, karar bekleyenler).
- Korsan sistemi (Kızıl Pus) öbür sistemler gibidir: tek yönlü yol kalkar, 5-1..5-6 arasında ve uydularında serbest warp yapılır. Karakola (5-4) doğrudan gidilir.

Aşağıda "öneri" yazan her şey Claude'un seçimidir ve değişebilir.

## 2. Kulelerin ve portalların yeri

**Öneri: sol üst ve sağ alt, bütün haritalarda aynı.** Oyuncu yerlerini bir kez öğrenir, iki ayrı yöne kaçabilir. Portal ortada olduğu için ikisine eşit uzaklıkta kalır.

- Sol kule haritanın genişliğinin %10'u, yüksekliğinin %14'ündedir; sağ kule %90 ve %86'sındadır. Bugün de bu köşelerde kapı var, yerler harita kenarına ve istasyona göre denenmiş yerlerdir.
- Korumalı bölgenin yarıçapı bugünkü kapı menzili kadardır: 60 m.

| Harita | Boyut | Kuleden ortaya | Kuleden kuleye | En uzak noktadan en yakın kuleye |
|---|---|---|---|---|
| Gezegen | 2000 × 1200 m | 909 m, 24 sn | 1818 m, 48 sn | 1135 m, 30 sn |
| Uydu | 1400 × 840 m | 636 m, 17 sn | 1273 m, 33 sn | 795 m, 21 sn |
| Geniş ortak gezegen (4-x) | 4000 × 2400 m | 1818 m, 48 sn | 3637 m, 96 sn | 2271 m, 60 sn |

Süreler Çaylak'ın hızıyla (38 m/sn) hesaplandı. Geniş haritalarda kule çok uzakta kalabilir; orada kaçışın asıl yolu açıkta warp'tır (4. bölüm). Yetmezse 4-x'e üçüncü kule eklenir.

Portal x-5, x-6, 4-1 ve 5-1'in tam ortasındadır, her birinde bir tane. Bu gezegenlerin hiçbirinde istasyon yok, orta boş. Portalın korumalı bölgesi kulelerinki kadardır: 60 m.

Bir düzeltme gerekiyor: maden uydularının sağ alttaki maden alanı sağ kuleye çok yakın, korumalı bölgeden maden kazılabilir. Alan biraz içeri alınır (genişliğin %72'si, yüksekliğin %70'i).

## 3. J menüsü

J'ye basınca panel imlecin yanında açılır. Bulunulan sistemin gezegenleri numara sırasıyla alt alta durur.

1. **Gezegenin üstüne gelince** yanında ikinci panel açılır: önce Sol kule, sonra Sağ kule, bir çizgi, altında uydular.
2. **Uydunun üstüne gelince** üçüncü panel açılır: Sol kule, Sağ kule.
3. **Kuleye tıklamak** oraya warp başlatır. **Gezegene ya da uyduya tıklamak** onun sol kulesine götürür.

**Hiza (kullanıcının kararı, 2026-12-26):** yan panelin ilk satırı (Sol kule), açıldığı gezegen ya da uydu satırıyla yan yana, aynı hizada durur; imleç düz sağa kayınca Sol kule'nin üstüne gelir.

Ayrıntılar (öneri):

- Satırda gezegenin adı ve özelliği yazar: "1-1 · Üs", "1-5 · Halkyon portalı". Bulunulan harita işaretlidir.
- Bulunulan gezegenin öbür kulesine de warp yapılabilir. İçinde durulan kule soluktur; o gezegene tıklamak öbür kuleye götürür.
- Sunucusu kapalı yer seçilince warp başlamaz, nedeni ekranda yazar (menüde soluk göstermek henüz yok).
- Menü açıkken gemi uçmayı sürdürür, menüye tıklamak gemiyi yönlendirmez. Esc, dışarı tıklamak ya da uzaya basmak menüyü kapatır.
- Alt paneller sağa sığmazsa sola açılır. Aşağı sığmayacaksa bütün menü baştan biraz yukarıda açılır, hiza bozulmaz. İmleç yan panele çapraz giderken panel kapanmaz.
- Portalın 60 m çevresinde panelin en üstüne komşu sistemler eklenir (aşağıda).

### Kaçarken hızlı seçim (öneri)

Savaşta menüde gezinmek zor olduğu için iki kısayol var:

- **J'ye iki kez basmak** en üstteki "Geri dön" satırını seçer: son kalkılan kule. Sisteme yeni gelindiyse bulunulan gezegenin uzaktaki kulesi. Satırda hedefin adı hep yazar.
- **J, sonra bir rakam** o sıradaki gezegenin sol kulesine götürür. Menü açıkken rakamlar hızlı erişim çubuğunu kullanmaz.

### Portalda sistem seçimi (öneri)

Ayrı bir pencere yok, aynı J paneli kullanılır. Portalın 60 m çevresinde en üstte "Başka sisteme" bölümü çıkar (1-6'da: "Aurelia · 1-5", "Kesişim · 4-1"), bir çizginin altında olağan gezegen listesi durur.

- Sisteme tıklamak bugünkü kapılar gibi hemen geçirir, hazırlık yoktur. Karşı sistemin portalında çıkılır; portal varıştan 5 sn sonra yeniden kullanılabilir (bugünkü kural).
- J'ye iki kez basmak portalda son gelinen sisteme geri götürür, yoksa listedeki ilk sisteme. "Geri dön" satırının yerine bu satırda "J J" yazar. Rakamlar portalda da gezegenleri seçer.
- Portal kule gibi korumalı olduğu için gelen gemi korumalı çıkar; ayrıca varış koruması yoktur.

**Hangi sistemlere gidilir:** Yıldız Sistemi penceresinde aralarında çizgi olan komşulara, bugünkü yedi bağlantı aynen kalır.

| Portal | Gidilen sistemler |
|---|---|
| x-5 | fraksiyonun dış sistemi |
| x-6 | fraksiyonun ana sistemi, Kesişim |
| 4-1 | Halkyon, Umbra, Kobalt, Kızıl Pus |
| 5-1 | Kesişim |

Kullanıcı "belirli bir mesafedeki bütün sistemler" dedi. Penceredeki yıldız yerleriyle saf uzaklık kuralı bu yolları vermez: Halkyon–Umbra 702, Halkyon–Kesişim 771, Umbra–Kesişim 1161 birim. Kesişim'i açan her menzil Halkyon'dan Umbra'ya da doğrudan yol açar. Gerçek menzil istenirse önce yıldızların yerleri değiştirilir (`StarSystemMap.Layout`).

## 4. Warp nasıl işler (öneri)

| Aşama | Süre | Ne olur |
|---|---|---|
| Hazırlık, kulede, portalda ya da istasyonda | 2 sn | Gemi korumalıdır. |
| Hazırlık, açıkta | 6 sn | Gemi uçabilir ve vurulabilir, ekranda çubuk dolar. |
| Yolculuk | 3 sn + yörünge farkı başına 1 sn | Gemi iki haritada da yoktur, vurulamaz. Aurelia'da 1-1'den 1-5'e 7 sn; aynı gezegen ve uyduları arasında 3 sn. |
| Varış | hemen | Gemi seçilen kulenin ortasında, korumalı belirir. |

- **Uzaylılar** warp'ı bozamaz ve uzatamaz, yalnızca hasar verir.
- **Düşman oyuncunun her isabeti** açıktaki hazırlığı 1 sn uzatır, toplam en çok 12 sn olur.
- **Ateş etmek ya da maden kazmak** hazırlığı iptal eder. Esc de iptal eder. Ölünce warp biter.
- Korumalı bölgeden çıkılırsa hazırlık açıktaki süreye döner; girilirse kalan süre en çok 2 sn olur.
- Hazırlanan geminin çevresindeki efekti herkes görür, nereye gideceğini kimse görmez.
- Pet, dronlar, hasar ve süren güçlendirmeler gemiyle gelir.

### Korumalı bölge (kuleler ve portallar)

- İçerideki oyuncuya kimse ateş edemez, içeriden de ateş edilemez. İstasyonların bugünkü kuralıyla aynıdır.
- Kuleye ya da portala giren oyuncuyu uzaylılar bırakır, kendisi onlara ateş etmiş olsa bile.
- Az önce ateş etmiş olmak kulenin ya da portalın korumasını, oradan warp'ı ve geçişi engellemez (kullanıcının kararı, 2026-12-26).

## 5. Örnekler

- **1-1'den 1-3'e:** J, 1-3'e tıkla. Kuledeysen 2 sn hazırlık ve 5 sn yolculukla 1-3'ün sol kulesindesin.
- **1-1-1'de maden kazarken saldırı:** J'ye iki kez bas. Açıkta 6 ile 12 sn dayanırsan geldiğin kuleye dönersin. Kule yakınsa oraya uçarsın, 2 sn yeter.
- **1-1'den 1-6'ya:** 1-5'e warp yap, kuleden ortadaki portala uç, J'ye bas, Halkyon'a tıkla. 1-6'nın ortasındaki portalda çıkarsın.

## 6. Oyuna etkisi

- **Yollar kısalır.** Çaylak'la 1-1'in istasyonundan 1-5'teki portala bugün yaklaşık 113 sn uçulur, warp ile 57 sn olur. 1-1'in istasyonundan 1-10'unkine 228 sn yerine 114 sn.
- **Bağlantılar sadeleşir.** 99 bağlantıdan yalnızca sistemler arası 7'si kalır; 84 haritaya 168 kule gelir.
- **Ara gezegenlerden geçilmez.** Oyuncu karşılaşmaları portallarda ve değerli maden ile yaratıkların olduğu haritalarda toplanır.
- **Pusu portalın dışında kurulur.** Gelen gemi korumalı bölgeden çıkınca saldırıya açıktır, en yakın kule 909 m, geniş 4-1'de 1818 m uzaktadır. İstemezse portaldan geri döner ya da içeriden 2 sn hazırlıkla warp yapar.
- **4-5 ve 4-6 yakınlaşır.** Uberler ve en güçlü bosslar bugün 4-1'den üç ve dört atlayış ötede, warp ile tek adım olur.
- **Korsanlara yol kısalır.** Karakol (5-4), kristal alanları (5-5) ve en güçlü korsanlar (5-6) 5-1'den tek warp ötededir. Önlerindeki tehlikeli yol kalktığı için kristal geliri ayrıca ölçülür.
- **Düşman üslere tek adımda gelir.** x-5'ten x-1'e doğrudan warp yapılır; yeni oyuncuları orada yalnızca istasyon ve kuleler korur.
- **Gelir artar.** Yol süresi azaldığı için `SpaceMMO.EconomySim` yeniden çalıştırılır, ödüller gerekirse ayarlanır.

## 7. Teknik tasarım

- **Ortak kod (`Shared/World`):** `TowerDefinition` (harita, sol ya da sağ, yer) ve `MapDefinition.Towers`. `MapCatalog`'da sistem içi kapılar ve `OneWayLinks` kalkar, sistemler arası kapıların yerini `PortalDefinition` (yer, gidilen sistemler) alır. `GateDefinition.ExitOnly` da kalkar. `WarpRules`: bir haritadan gidilebilen yerler (şimdilik sistemdeki her yer; sonradan sınır konursa buraya yazılır), hazırlık ve yolculuk süreleri. Menü de sunucu da aynı kuralı okur.
- **Protokol:** `WarpPacket` (harita, kule), `WarpCancelPacket`, `WarpStatePacket` (hazırlığın biteceği an, yolculuğun biteceği an, iptal) ve çevredekilerin gördüğü hazırlık efekti. `JumpPacket` portal için kalır ama kapı kimliği yerine hedef sistemi taşır. `NetConfig.ProtocolVersion` artar, gidiş-dönüş testleri eklenir.
- **Sunucu:** hazırlık `Map`'te işler. `Map.IsInSafeZone` kuleleri ve portalı da sayar; `NpcSpawner` ve `NpcBrain` kulelerden bugün kapılardan durdukları kadar uzak durur.
- **Yolculuk:** gemi kalkışta haritadan çıkar ve pilot hedef kulede kaydedilir; bağlantı koparsa orada açılır. Gemi yolculuk bitince hedef haritaya girer. Yolculuk boyunca pilot kalktığı sunucuda bekler (`Session.Travel`); hedef harita başka süreçteyse oraya yolculuğun sonunda geçer. Hedef yolda kapanırsa kalktığı haritanın sol kulesine döner. Hedefin açık olduğuna hazırlığın başında ve kalkışta bakılır.
- **İstemci:** `Core/UI/WarpMenu` (fare ve dokunma; dokunmatikte satırın sağındaki ok yan paneli açar), `Core/Space/WarpTower`, hazırlık çubuğu, yolculuk görüntüsü. `Minimap` kuleleri gösterir. `StarSystemMap` sistem içi bağlantı çizgilerini çizmez. J'nin yazısı "Warp / portal" olur. Mobil için ekranda bir warp düğmesi de olur.
- **Araçlar:** `Autopilot` ve `EconomySim`'in `Travel`'ı kapı yerine warp kullanır.
- **Kayıtlar:** pilot kayıtları değişmez, kayıtlı konumlar geçerli kalır.
- **Testler:** her haritada iki kule var ve istasyondan, portallardan, maden alanlarından uzakta; sistemdeki her harita listede; her sistemde tek portal var ve dış gezegende, komşuluk iki yönlü; hazırlık süreleri, uzatma ve iptal; kulede ve portalda ateş edilemez; yolculukta kopan pilot hedefte açılır.

## 8. Yapım sırası

1. ✅ **Kuleler, portallar ve J menüsü:** eski kapılar kalktı.
2. ✅ **Açıkta warp ve kaçış:** 6 ile 12 sn hazırlık, J'ye iki kez basma ve rakamlar.
3. ✅ **Görünüm:** kule (basit şekillerden), hazırlık ve yolculuk efektleri, Yıldız Sistemi penceresinden (Y) warp.
4. **Denge:** gelir simülasyonu çalıştırıldı (`GELIR-RAPORU.md`); süreler oynanarak ayarlanacak.

Her adım tek başına oynanabilir durumda biter.
