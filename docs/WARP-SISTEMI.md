# Warp Sistemi (plan)

Durum: plan yazıldı (2026-12-26), kodlanmadı. Kodlama, VS Code'daki iş `main`'e girip GitHub'a gönderildikten sonra güncel `main`'den açılan dalda başlar.

Bir yıldız sisteminin içinde her gezegene ve uyduya J menüsünden warp yapılır. Başka sisteme yalnızca dış gezegenin ortasındaki portaldan geçilir. Sistem içindeki bütün eski kapılar kalkar, yerlerine her haritada iki kule gelir.

## 1. Kararlar (kullanıcı, 2026-12-26)

- Her gezegende ve her uyduda iki kule var. Kulenin çevresi saldırıya korumalı bölgedir.
- Warp ile gidilen yerde hep bir kulede belirilir.
- J, sağ tık menüsü gibi iç içe açılan bir panel açar: gezegenler, yanında kuleleri ve altta uyduları, uydunun yanında onun kuleleri.
- Doğrudan gezegene tıklamak sol kuleye götürür.
- Sistemler arası portallar dış gezegenlerin ortasındadır, onlara warp yapılamaz.
- Şimdilik her yere herkes warp yapabilir, düşman üsleri de dahil. Sınır konup konmayacağı sonra belirlenir (`FIKIRLER.md`, karar bekleyenler).
- Korsan sistemi (Kızıl Pus) öbür sistemler gibidir: tek yönlü yol kalkar, 5-1..5-6 arasında ve uydularında serbest warp yapılır. Karakola (5-4) doğrudan gidilir.

Aşağıda "öneri" yazan her şey Claude'un seçimidir ve değişebilir.

## 2. Kulelerin ve portalların yeri

**Öneri: sol üst ve sağ alt, bütün haritalarda aynı.** Oyuncu yerlerini bir kez öğrenir, iki ayrı yöne kaçabilir. Portallar ortada olduğu için ikisine de yakın uzaklıkta kalır.

- Sol kule haritanın genişliğinin %10'u, yüksekliğinin %14'ündedir; sağ kule %90 ve %86'sındadır. Bugün de bu köşelerde kapı var, yerler harita kenarına ve istasyona göre denenmiş yerlerdir.
- Korumalı bölgenin yarıçapı bugünkü kapı menzili kadardır: 60 m.

| Harita | Boyut | Kuleden ortaya | Kuleden kuleye | En uzak noktadan en yakın kuleye |
|---|---|---|---|---|
| Gezegen | 2000 × 1200 m | 909 m, 24 sn | 1818 m, 48 sn | 1135 m, 30 sn |
| Uydu | 1400 × 840 m | 636 m, 17 sn | 1273 m, 33 sn | 795 m, 21 sn |
| Geniş ortak gezegen (4-x) | 4000 × 2400 m | 1818 m, 48 sn | 3637 m, 96 sn | 2271 m, 60 sn |

Süreler Çaylak'ın hızıyla (38 m/sn) hesaplandı. Geniş haritalarda kule çok uzakta kalabilir; orada kaçışın asıl yolu açıkta warp'tır (4. bölüm). Yetmezse 4-x'e üçüncü kule eklenir.

Portallar:

| Gezegen | Portalları | Yeri (öneri) |
|---|---|---|
| x-5 | x-6 | tam orta |
| x-6 | x-5 ve 4-1 | ortanın 180 m üstü ve altı |
| 4-1 | 1-6, 2-6, 3-6 ve 5-1 | ortanın çevresinde dört köşe, birbirinden 480 m ve 800 m uzakta |
| 5-1 | 4-1 | tam orta |

Bu gezegenlerin hiçbirinde istasyon yok, orta boş. Portalın çevresi bugünkü kapılar gibidir: uzaylılar uzak durur, ama düşman oyunculardan korumaz.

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
- Sunucusu kapalı yer soluktur, nedeni yazar.
- Menü açıkken gemi uçmayı sürdürür, menüye tıklamak gemiyi yönlendirmez. Esc, dışarı tıklamak ya da uzaya basmak menüyü kapatır.
- Alt paneller sağa sığmazsa sola açılır. Aşağı sığmayacaksa bütün menü baştan biraz yukarıda açılır, hiza bozulmaz. İmleç yan panele çapraz giderken panel kapanmaz.
- Portalın 60 m çevresinde J, menü açmadan bugünkü gibi portaldan geçirir.

### Kaçarken hızlı seçim (öneri)

Savaşta menüde gezinmek zor olduğu için iki kısayol var:

- **J'ye iki kez basmak** en üstteki "Geri dön" satırını seçer: son kalkılan kule. Sisteme yeni gelindiyse bulunulan gezegenin uzaktaki kulesi. Satırda hedefin adı hep yazar.
- **J, sonra bir rakam** o sıradaki gezegenin sol kulesine götürür. Menü açıkken rakamlar hızlı erişim çubuğunu kullanmaz.

## 4. Warp nasıl işler (öneri)

| Aşama | Süre | Ne olur |
|---|---|---|
| Hazırlık, kulede | 2 sn | Gemi korumalıdır. |
| Hazırlık, açıkta | 6 sn | Gemi uçabilir ve vurulabilir, ekranda çubuk dolar. |
| Yolculuk | 3 sn + yörünge farkı başına 1 sn | Gemi iki haritada da yoktur, vurulamaz. Aurelia'da 1-1'den 1-5'e 7 sn; aynı gezegen ve uyduları arasında 3 sn. |
| Varış | hemen | Gemi seçilen kulenin ortasında, korumalı belirir. |

- **Uzaylılar** warp'ı bozamaz ve uzatamaz, yalnızca hasar verir.
- **Düşman oyuncunun her isabeti** açıktaki hazırlığı 1 sn uzatır, toplam en çok 12 sn olur.
- **Ateş etmek ya da maden kazmak** hazırlığı iptal eder. Esc de iptal eder. Ölünce warp biter.
- Kuleden çıkılırsa hazırlık açıktaki süreye döner; kuleye girilirse kalan süre en çok 2 sn olur.
- Hazırlanan geminin çevresindeki efekti herkes görür, nereye gideceğini kimse görmez.
- Pet, dronlar, hasar ve süren güçlendirmeler gemiyle gelir.

### Korumalı bölge

- İçerideki oyuncuya kimse ateş edemez, içeriden de ateş edilemez. İstasyonların bugünkü kuralıyla aynıdır.
- Kuleye giren oyuncuyu uzaylılar bırakır, kendisi onlara ateş etmiş olsa bile.
- **Son 5 saniyede bir oyuncuya ateş eden korunmaz:** o süre boyunca kule onu açıktaymış gibi sayar. Yoksa kenarda durup ateş eden, bir adımda korumaya kaçardı.

## 5. Örnekler

- **1-1'den 1-3'e:** J, 1-3'e tıkla. Kuledeysen 2 sn hazırlık ve 5 sn yolculukla 1-3'ün sol kulesindesin.
- **1-1-1'de maden kazarken saldırı:** J'ye iki kez bas. Açıkta 6 ile 12 sn dayanırsan geldiğin kuleye dönersin. Kule yakınsa oraya uçarsın, 2 sn yeter.
- **1-1'den 1-6'ya:** 1-5'e warp yap, kuleden ortadaki portala uç, J ile Halkyon'a geç. 1-6'nın ortasında, korumasız çıkarsın.

## 6. Oyuna etkisi

- **Yollar kısalır.** Çaylak'la 1-1'in istasyonundan 1-5'teki portala bugün yaklaşık 113 sn uçulur, warp ile 57 sn olur. 1-1'in istasyonundan 1-10'unkine 228 sn yerine 112 sn.
- **Bağlantılar sadeleşir.** 99 bağlantıdan yalnızca sistemler arası 7'si kalır; 84 haritaya 168 kule gelir.
- **Ara gezegenlerden geçilmez.** Oyuncu karşılaşmaları portallarda ve değerli maden ile yaratıkların olduğu haritalarda toplanır.
- **Portalda pusu kurulabilir.** Portaldan çıkan gemi ortada ve korumasızdır, en yakın kule 839 m, geniş 4-1'de 1353 m uzaktadır. Bu bilerek böyledir; oynanınca ağır gelirse çıkışta birkaç saniyelik koruma eklenir.
- **4-5 ve 4-6 yakınlaşır.** Uberler ve en güçlü bosslar bugün 4-1'den üç ve dört atlayış ötede, warp ile tek adım olur.
- **Korsanlara yol kısalır.** Karakol (5-4), kristal alanları (5-5) ve en güçlü korsanlar (5-6) 5-1'den tek warp ötededir. Önlerindeki tehlikeli yol kalktığı için kristal geliri ayrıca ölçülür.
- **Düşman üslere tek adımda gelir.** x-5'ten x-1'e doğrudan warp yapılır; yeni oyuncuları orada yalnızca istasyon ve kuleler korur.
- **Gelir artar.** Yol süresi azaldığı için `SpaceMMO.EconomySim` yeniden çalıştırılır, ödüller gerekirse ayarlanır.

## 7. Teknik tasarım

- **Ortak kod (`Shared/World`):** `TowerDefinition` (harita, sol ya da sağ, yer) ve `MapDefinition.Towers`. `MapCatalog`'da sistem içi kapılar ve `OneWayLinks` kalkar, yalnızca portallar kalır. `GateDefinition.ExitOnly` da kalkar. `WarpRules`: bir haritadan gidilebilen yerler (şimdilik sistemdeki her yer; sonradan sınır konursa buraya yazılır), hazırlık ve yolculuk süreleri. Menü de sunucu da aynı kuralı okur.
- **Protokol:** `WarpPacket` (harita, kule), `WarpCancelPacket`, `WarpStatePacket` (hazırlığın biteceği an, yolculuğun biteceği an, iptal) ve çevredekilerin gördüğü hazırlık efekti. `JumpPacket` portallar için kalır. `NetConfig.ProtocolVersion` artar, gidiş-dönüş testleri eklenir.
- **Sunucu:** hazırlık `Map`'te işler. `Map.IsInSafeZone` kuleleri de sayar; `NpcSpawner` ve `NpcBrain` kulelerden bugün kapılardan durdukları kadar uzak durur.
- **Yolculuk:** gemi kalkışta haritadan çıkar ve pilot hedef kulede kaydedilir; bağlantı koparsa orada açılır. Gemi yolculuk bitince hedef haritaya girer. Hedef harita başka süreçteyse kalan süre biletin içinde (`ShipCarry`) gider. Hedefin açık olduğuna hazırlığın başında ve kalkışta bakılır.
- **İstemci:** `Core/UI/WarpMenu` (fare ve dokunma; dokunmatikte satırın sağındaki ok yan paneli açar), `Core/Space/WarpTower`, hazırlık çubuğu, yolculuk görüntüsü. `Minimap` kuleleri gösterir. `StarSystemMap` sistem içi bağlantı çizgilerini çizmez. J'nin yazısı "Warp / portal" olur. Mobil için ekranda bir warp düğmesi de olur.
- **Araçlar:** `Autopilot` ve `EconomySim`'in `Travel`'ı kapı yerine warp kullanır.
- **Kayıtlar:** pilot kayıtları değişmez, kayıtlı konumlar geçerli kalır.
- **Testler:** her haritada iki kule var ve istasyondan, portallardan, maden alanlarından uzakta; sistemdeki her harita listede; portallar yalnızca dış gezegenlerde; hazırlık süreleri, uzatma ve iptal; kulede ateş edilemez; 5 saniye kuralı; yolculukta kopan pilot hedefte açılır.

## 8. Yapım sırası

1. **Kuleler, portallar ve J menüsü:** eski kapılar kalkar, warp yalnızca kuleden yapılır.
2. **Açıkta warp ve kaçış:** 6 ile 12 sn hazırlık, 5 saniye kuralı, J'ye iki kez basma ve rakamlar.
3. **Görünüm:** kule modeli, hazırlık ve yolculuk efektleri, Yıldız Sistemi penceresinden (Y) warp.
4. **Denge:** gelir simülasyonu ve oynanarak süre ayarı.

Her adım tek başına oynanabilir durumda biter.
