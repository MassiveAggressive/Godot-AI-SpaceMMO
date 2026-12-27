# İlerleme

## Faz 0: Kurulum ✅ (2026-12-12)
- Git deposu, `SpaceMMO.slnx`, klasör yapısı (`client`, `shared`, `server`, `docs`).
- `SpaceMMO.Shared`: LiteNetLib 2.1.5; `NetConfig` (port 7777, protokol v1, 20 Hz); `Hello`/`Welcome`/`Error` paketleri; isim doğrulama.
- `SpaceMMO.ZoneServer`: 20 Hz tick döngüsü; bağlantı anahtarı ve oyuncu sınırı kontrolü; Hello doğrulama (protokol sürümü, isim); hatalı veya beklenmeyen pakette nedeniyle birlikte bağlantı kesme.
- `client`: Godot 4.7.2 .NET, Mobile renderer; `NetworkClient` autoload'u; bağlantı durumunu gösteren geçici ekran.
- Testler: 16 xUnit testi (paket gidiş-dönüşleri, bozuk paket, isim kuralları).
- Uçtan uca doğrulandı: ekransız istemci bağlanıp `Welcome` aldı; geçersiz isimle bağlanan istemci nedeniyle birlikte atıldı.
- Ertelendi: PostgreSQL kurulumu (Faz 4'te gerekecek), Account API ve Data projeleri (Faz 4), bot istemcisi (Faz 3).

## Faz 1: Tek harita, ağ üzerinden hareket ✅ (`main`'e birleştirildi)
- Protokol v2: `MoveTo`, `TimeSyncRequest`/`Response`, `EntitySpawn`/`Despawn`/`Move`; Welcome sunucu saatini de taşıyor.
- `Shared`: `MoveState` (düz çizgide hareket; konum zamandan hesaplanır), `ClockSync` (en düşük RTT'li örneği kullanır), `WorldConfig` (harita 2000×1200 m, gemi hızı 30 m/s).
- Sunucu: ağdan bağımsız `Map` (doğma, hareket, haritaya sınırlama); komut doğrulama (sonlu sayı, 50 ms hız sınırı); giren oyuncuya mevcut gemiler, diğerlerine yeni gemi; çıkan gemi herkesten silinir.
- İstemci: eğik kamera (takip, tekerlekle yakınlaştırma); tıkla veya basılı tut ile hareket; kendi gemisinin önceden hareket ettirilmesi (eski cevapları atlar, sunucu onaylamazsa ona döner); rota değişiminde yumuşak geçiş; yön çevirme; ızgaralı harita zemini ve sınır çizgisi; HUD'da ping.
- Test araçları: `--autopilot`, `--verbose-net`, video kayıt modu ile kare yakalama.
- Testler: 36 (hareket, saat senkronizasyonu, harita mantığı, yeni paketler).
- Doğrulandı: iki ekransız istemci birbirini görüyor ve hareket paketlerini alıyor; video kaydında iki gemi doğru yerde ve doğru yöne bakıyor.
- Açık: elle oynayınca hareketin akıcılığı ve tıklama hissi kullanıcı tarafından denenmeli.

### Test kolaylığı (2026-12-12)
- Editörde "Sunucu" alt paneli (`addons/DevLauncher`): F5'te sunucuyu kendiliğinden derleyip başlatma; sunucuyu başlat, yeniden başlat ve durdur; bot ekle (penceresiz veya pencereli); oyuncu penceresi aç; istemcileri ya da hepsini kapat; canlı sunucu kaydı.
- Sunucu `--log-file` ile kaydını dosyaya da yazıyor.
- İstemci bağlantı koparsa kendiliğinden yeniden bağlanıyor (sunucunun geç açılması ve yeniden başlatılması denendi).
- Kullanıcı denedi: hata yok, hareket iyi.

### Gecikme düzeltmesi (2026-12-12)
- Sorun: Yerel bağlantıda ping 17–100 ms görünüyordu (saf ağ süresi 0 ms). Nedeni, sunucunun paketlere yalnızca tick başında bakması (50 ms'ye kadar bekleme) ve LiteNetLib'in gönderileri ~15 ms'de bir toplu yollamasıydı.
- Çözüm: Sunucu paketleri geldiği anda işliyor, gönderileri hemen yolluyor; istemci de gönderilerini hemen yolluyor. Sonuç: gidiş-dönüş sabit 16,7 ms (istemcinin 60 FPS'teki bir karesi). Sunucunun boştaki işlemci kullanımı ölçülemeyecek kadar az.
- HUD: "Ping" saf ağ süresi; "Tepki" paketin iki programda da işlenmesiyle birlikte gidiş-dönüş.
- Paneldeki "+ Bot" düğmesinin adı "+ Test Oyuncusu" oldu. Bunlar penceresiz çalışan gerçek oyun istemcileri; düşman NPC'ler (Faz 2) sunucunun içinde çalışacak, yük testi botları (Faz 3) Godot'suz hafif bir konsol uygulaması olacak.

## Faz 2: Savaş ve NPC'ler ✅ (`main`'e birleştirildi)
- Protokol v3: `SelectTarget`, `Attack` (istemciden); `Shot`, `Health`, `Death`, `Reward`, `CombatState` (sunucudan). `EntitySpawn` artık tür, gemi tipi, gövde ve kalkanı da taşıyor.
- `Shared`: `ShipCatalog` (Starter, Drifter, Marauder değerleri), `CombatMath` (isabet, hasar aralığı, kalkanın hasarın %80'ini emmesi, son hasardan 5 sn sonra kalkan, 10 sn sonra gövde onarımı).
- Sunucu: hedef kilitleme ve ateş (menzil, atış aralığı, isabet hep sunucuda); ölüm, ödül (XP ve kredi), oyuncunun 5 sn sonra yeniden doğması; NPC doğurucuları ve beyni (pasif Drifter vurulunca karşılık verir, saldırgan Marauder yakındaki oyuncuya saldırır, çok uzaklaşınca evine döner). Harita düzeni `MapLayout`'ta.
- İstemci:
  - Gemiye tıklamak onu hedefler, aynı gemiye tekrar tıklamak ateş açar; Space ateşi açar/keser, Esc hedefi bırakır (ikisinin de HUD'da düğmesi var).
  - Gemi üstünde gövde ve kalkan çubukları, hedefin altında halka (ateş ederken kırmızı); gemi tipine göre renk ve boyut.
  - Lazer mermisi, hasar sayıları ("Iska" dahil), patlama.
  - HUD: oyuncunun gövde, kalkan, XP ve kredisi; hedef paneli (mesafe ve "Menzil dışı" uyarısı, Saldır ve Bırak düğmeleri); ölüm bildirimi ve geri sayım; ödül yazısı.
  - `--autopilot` artık NPC avlıyor (önce Drifter'lar).
  - Düzeltme: gemi modeli Faz 1'den beri geriye bakıyordu, artık burnu gidiş yönünde.
- Testler: 51 (savaş hesapları, atış aralığı, menzil, karşılık verme, öldürme, ödül, yeniden doğma, kalkan onarımı, saldırganlık, paket gidiş-dönüşleri).
- Doğrulandı: ekransız avcı istemci art arda Drifter öldürüp ödül aldı, ikinci istemci aynı ölümleri gördü; video kaydında HUD, çubuklar, halka, lazer ve hasar sayıları görünüyor.
- Kullanıcı denedi: sorun yok. Panel düzeltmesi: sunucu derlemesi arka planda, hata metni UTF-8, derlemeyi kilitleyen eski sunucular kapatılıyor.

## Faz 3: Ölçek ✅ (`main`'e birleştirildi)
- Görüş alanı: Sunucu her oyuncunun hangi gemileri gördüğünü 100 m'lik bir ızgarayla hesaplıyor. Gemi 260 m'de görüşe giriyor, 320 m'de çıkıyor (kenarda titreme olmasın diye); kalabalıkta en yakın 150 gemi gösteriliyor; kendi gemisi ve kilitli hedefi her zaman görünüyor. Paketler yalnızca gemiyi görenlere gidiyor.
- Toplu gönderim: Protokol v4, `Batch` paketi. Dünya olayları oyuncu başına toplanıp tick sonunda tek mesajda gidiyor; oyuncunun kendi komutlarının cevabı beklemeden gidiyor.
- Ölçüm: Sunucu her 10 sn'de tick süresini (harita / görüş / gönderim), işlemci, bellek ve bant genişliğini kayda yazıyor.
- Yük botları: `tools/SpaceMMO.Bots`. Tek süreçte yüzlerce sahte oyuncu; %70'i haritada rastgele dolaşıyor, %30'u Drifter avlıyor. Panelde "+100 Yük Botu" ve "Yük Botlarını Kapat".
- İstemci: toplu paketleri açıyor; kamera en fazla 160 m uzaklaşıyor (ekran köşeleri görüş yarıçapı içinde kalsın diye); görüşe girip çıkan gemiler kayda yazılmıyor (yalnızca `--verbose-net` ile).
- Testler: 60 (görüş alanı: giriş/çıkış payı, kalabalık sınırı, kilitli hedef, anında görünme, toplu paket).

### Ölçüm sonuçları (2026-12-12, Release, aynı bilgisayarda sunucu ve botlar)
Kötü senaryo: herkes aynı 2000×1200 m haritada, durmadan haritanın bir ucundan diğerine uçuyor.

| Oyuncu | Ortalama tick | En uzun tick | İşlemci | Bellek | Sunucu çıkışı | Oyuncu başına |
|---|---|---|---|---|---|---|
| 200 (Debug) | 1,0 ms | 1,8 ms | %5 | 8 MB | 4 Mbit/s | 2,6 KB/s |
| 1000 | 4,3 ms | 12 ms | %26 | 27 MB | 17 Mbit/s | 2,2 KB/s |
| 2000 | 12 ms | 16 ms | %57 | 60–85 MB | 34 Mbit/s | 2,2 KB/s |

- Bir tick'in bütçesi 50 ms; 2000 oyuncuda bile dörtte biri kullanılıyor. Hiç bağlantı kopmadı.
- Sürenin neredeyse tamamı görüş hesabında; harita simülasyonu 0,1 ms, gönderim 0,3–0,5 ms.
- Görüş değişimleri bu senaryoda çok yüksek (1000 oyuncuda saniyede ~35 bin, yani oyuncu başına ~35 gemi girip çıkıyor). Gerçek oyuncular çok daha az dolaşır.
- Yapılan iyileştirmeler: konumlar tick başına bir kez hesaplanıyor; her oyuncunun görüşü 200 ms yerine 500 ms'de bir yenileniyor. 1000 oyuncuda tick 18 ms'den (Debug) 4,3 ms'ye indi.
- Sonuç: Faz 3 hedefi (1000 bot, tick bütçesinin altında) tuttu. Plandaki "oyuncu başına birkaç KB/sn" tahmini ölçümle doğrulandı.

## Faz 4: Hesaplar ve kalıcılık ✅ (`main`'e birleştirildi)
- Veritabanı: PostgreSQL 18 (winget ile Windows hizmeti, port 5432). Kurulum `--locale C` ile yapıldı, çünkü Türkçe Windows yerel ayarının adındaki "ü" harfi `initdb`'yi bozuyor. Kullanıcı ve veritabanı `spacemmo`; bağlantı ve şifreler yalnızca `.dev/` içinde (git'e girmez).
- `server/SpaceMMO.Data`: EF Core 10 + Npgsql, tablolar `accounts`, `pilots`, `credit_transactions` (snake_case). Migration'lar `Migrations/` klasöründe; API açılırken kendisi uygular.
- `server/SpaceMMO.AccountApi` (http://localhost:5080):
  - Kayıt ve giriş (şifreler PBKDF2 ile hash'lenir; IP başına dakikada 20 deneme).
  - Pilot oluşturma: ad ve üç fraksiyondan biri (Helion Konsorsiyumu, Vanta Birliği, Kestrel Cumhuriyeti).
  - Oyun bileti: 60 sn geçerli, tek kullanımlık. Oturum jetonu 12 saat geçerli.
  - Geliştirme ortamında yük botları için toplu bilet ucu (yalnızca bu bilgisayardan).
- Oyun sunucusu:
  - Hello artık isim değil bilet taşıyor (protokol v5). Bileti doğrular, aynı bilet ikinci kez kullanılamaz.
  - Aynı pilot başka yerden girerse eski bağlantı atılır.
  - Pilot ayrı bir iş parçacığında yüklenip kaydedilir; oyun döngüsü veritabanını beklemez.
  - Kayıt zamanları: 30 sn'de bir, çıkışta ve sunucu kapanırken. Kazanılan krediler `credit_transactions`'a da yazılır.
  - Kaldığı konumda doğar. Welcome; pilot adını, fraksiyonu, XP'yi ve krediyi taşır.
  - Oyuncuya gösterilen atılma mesajları Türkçe.
  - `--stop-file` verilirse o dosya oluşunca herkesi kaydedip düzgünce kapanır (panel böyle kapatıyor).
- İstemci:
  - `AccountClient` autoload'u ve giriş ekranı: kayıt, giriş, pilot adı ve fraksiyon seçimi. Kullanıcı adı hatırlanır.
  - Giriş sonrası biletle bağlanır. Bağlantı koparsa yeni biletle yeniden dener; atılınca giriş ekranına döner.
  - HUD'da pilot adı, fraksiyonu ve "Çıkış Yap" düğmesi.
  - Debug derlemede `--name=X` ile açılan istemci X hesabına kendisi girer (yoksa açar). Paneldeki test oyuncuları bu yüzden yazı yazmadan oyuna girer.
- Panel:
  - Sunucu ve hesap API'sini birlikte derleyip başlatıyor (`SpaceMMO.Servers.slnf`).
  - Durum satırında oyun sunucusu, API ve veritabanı görünüyor. API kaydı `.dev/api.log`.
  - Sunucuyu durdururken önce pilotların kaydedilmesini bekliyor.
- Yük botları biletlerini API'den parça parça, bağlanmadan hemen önce alıyor.
- Testler: 80 (bilet gidiş-dönüşü, süresi dolmuş, başka anahtarla imzalı veya değiştirilmiş bilet, hesap kuralları, fraksiyonlar).
- Doğrulandı:
  - Ekransız istemci hesabını açtı, oyuna girdi ve NPC avladı. Çıkınca XP, kredi ve konum kaydedildi.
  - İkinci girişte kaldığı yerden devam etti. Sunucu dur dosyasıyla kapanırken son ilerlemeyi de kaydetti (40 → 70 XP).
  - 60 yük botu biletle girdi; çıkınca hepsinin kaydı yazıldı.
- Kullanıcı denedi: sorun yok.

## Faz 5: Gemi geliştirme ve ekonomi ✅ (`main`'e birleştirildi)
- Tasarım `docs/PLAN.md` içinde ("Faz 5 tasarımı").
- `Shared/Economy`:
  - Kataloglar: gemiler (Çaylak, Mızrak, Kale), eşyalar (LZ lazerler, KJ kalkan jeneratörleri, MT motorlar) ve cephane (Standart, Yoğun, Plazma).
  - Hangar durumu (`HangarState`) ve kuralları (`HangarRules`: satın alma, takma, çıkarma, yükseltme, gemi değiştirme, cephane).
  - Geminin son değerleri (`LoadoutMath`). İstemci ve sunucu aynı kodu kullanır.
- Protokol v6: `HangarAction` (istemciden), `Hangar`, `Ammo`, `ShipChanged` (sunucudan). `EntitySpawn` artık en yüksek gövde ve kalkanı da taşıyor.
- Oyun sunucusu:
  - Hangar komutlarını yalnızca üs istasyonunda kabul eder; cephane seçimi her yerde yapılır.
  - Gemi değerleri donanımdan hesaplanır. Her atışta lazer başına bir mermi harcanır; mermi bitince standarda dönülür.
  - İstasyon güvenli bölgedir: ateş edilmez, saldırgan NPC'ler saldırmaz.
  - Satın almalar hemen kaydedilir ve her biri `credit_transactions`'a bir satır yazar.
  - `--dev` ile başlatılırsa test kredisi verir. Panel sunucuyu böyle başlatır.
- Veritabanı: `pilots.hangar` (`jsonb`) sütunu, migration `AddHangar`. Eski pilotlar ilk girişte başlangıç donanımını alır.
- İstemci:
  - Haritanın ortasında üs istasyonu ve güvenli bölge halkası.
  - HUD: cephane düğmeleri (1/2/3, kalan mermiyle), "Hangar (H)" düğmesi (yalnızca istasyonda açılır), kısa bildirimler.
  - Hangar penceresinde dört sekme: Gemiler, Donanım, Mağaza, Cephane. Debug derlemede "Test: +50.000 kredi" düğmesi de var.
  - Diğer oyuncuların gemi tipi boyut ve renkten anlaşılıyor.
  - `--open-hangar[=sekme]`: debug derlemede istasyondaysa pencereyi kendiliğinden açar (ekran görüntüsüyle test için).
- Testler: 93 (hangar kuralları, donanım hesabı, cephane harcama, güvenli bölge, gemi değişimi, hangar JSON'u, yeni paketler).
- Doğrulandı:
  - Gerçek protokolle test kredisi, gemi alma ve geçme, eşya takma, alma ve yükseltme, cephane alma çalıştı. Kredi hareketleri veritabanında, toplamları krediyle tutuyor.
  - Hangar penceresinin üç sekmesi ekran görüntüsünde düzgün.
  - Otomatik pilot yoğun cephaneyle avladı: mermiler lazer başına harcandı ve kaydedildi.
- Kullanıcı denedi: başarılı.

## Faz 6: Çoklu harita ✅ (`main`'e birleştirildi)
- Tasarım `docs/PLAN.md` içinde ("Faz 6 tasarımı").
- `Shared/World`:
  - `MapCatalog` dört harita tanımlar: Aurelia (Helion), Noktis (Vanta), Ferrum (Kestrel) ve ortak sınır bölgesi Kesişim Kuşağı.
  - Ana haritalarda istasyon var ve oyuncuya saldırı kapalı. Kesişim'de istasyon yok ve farklı fraksiyonlar savaşabilir.
  - Her ana haritadan Kesişim'e, Kesişim'den her ana haritaya birer atlama kapısı var.
- Protokol v7: `Jump` (istemciden), `Transfer` ve `Notice` (sunucudan). `Welcome` harita numarasını, `EntitySpawn` fraksiyonu taşır. Yeni hata kodu `WrongServer`.
- Oyun sunucusu:
  - Bir süreç birden fazla haritayı tek iş parçacığında çalıştırır (`--maps`, `--public-host`, `--name`).
  - Atlama:
    - Aynı süreçteki haritaya geçişte gemi taşınır, istemciye yeni `Welcome` gider.
    - Başka süreçteki haritaya geçişte pilot önce yeni haritasıyla kaydedilir, sonra istemciye o sunucu için imzalı bir bilet gider.
    - Gövde ve kalkan iki durumda da korunur.
  - Kesişim'de ölen oyuncu kendi ana haritasının istasyonunda doğar (gerekirse başka süreçte).
  - Pilotun haritası artık kaydediliyor.
- Dizin servisi: `map_servers` tablosu. Her sunucu açılışta haritalarını yazar, 5 sn'de bir sinyal verir, kapanırken satırlarını siler. API bilet verirken pilotu haritasının sunucusuna yollar.
- Veritabanı: migration `AddMapDirectory`. Eski pilotlar kendi fraksiyonlarının ana haritasına taşındı.
- İstemci:
  - Kapılar (dönen halka, menzil çemberi, hedef haritanın adı).
  - İstasyon yalnızca istasyonlu haritada görünür.
  - HUD'da harita adı. Kapının yanındayken "Atla: … (J)" düğmesi çıkar. Sunucudan gelen bildirimler gösterilir.
  - Başka fraksiyondan pilotların adı turuncu.
  - Süreç değiştirirken bağlantı kendiliğinden yenilenir.
  - `--autopilot=jump`: kapıdan kapıya gezen otomatik pilot.
  - Mini harita (sağ altta, kullanıcı isteği):
    - Haritanın adını ve geminin koordinatlarını gösterir.
    - Haritada şunlar çizilir: istasyon, kapılar (gittikleri haritanın adıyla), geminin rotası ve görüş çemberi.
    - Görüşteki gemiler renkleriyle çizilir: Drifter sarı, Marauder kırmızı, başka fraksiyondan pilot turuncu, kendi fraksiyonundan pilot yeşil.
    - Kilitli hedef, nerede olursa olsun halkayla gösterilir (ateş ederken kırmızı).
    - Mini haritaya basmak ya da basılı tutup sürüklemek gemiyi oraya götürür.
- Panel:
  - İki oyun sunucusu açar: A (UDP 7777: Aurelia, Noktis, Kesişim) ve B (UDP 7778: Ferrum). Kayıtları `.dev/zone.log` ve `.dev/zone-b.log`.
  - "+ Gezgin" düğmesi kapıları gezen bir test oyuncusu ekler.
- Yük botları her biletle birlikte o botun haritasının sunucusunu alır.
- Testler: 105 (harita ve kapı tanımları, varışlar, oyuncuya saldırı kuralları, istasyonsuz haritada ölüm, ortak varlık numaraları, geçiş biletindeki gövde ve kalkan, yeni paketler).
- Doğrulandı (ayrı portlarda test sunucularıyla):
  - Gezgin Noktis → Kesişim → Noktis → Kesişim → Aurelia → Kesişim → Ferrum → Kesişim yolunu gitti.
  - Ferrum'a giriş ve dönüşte süreç değişti; her geçiş yaklaşık 100 ms sürdü.
  - Kesişim'de ölen Kestrel pilotu 5 sn sonra diğer süreçteki Ferrum istasyonunda doğdu.
  - 30 yük botu fraksiyonlarına göre iki sürece dağıldı (20 + 10).
  - Kapalı sunucular dizinden kendi satırlarını sildi.
  - Ekran görüntüsünde kapı, "Atla" düğmesi, harita adı ve mini harita düzgün.
- Kullanıcı denedi: sorun yok.

## Faz 7: Sosyal ✅ (`main`'e birleştirildi)
- Tasarım `docs/PLAN.md` içinde ("Faz 7 tasarımı").
- Protokol v8: `ChatSend` ve `SocialAction` (istemciden); `ChatMessage`, `SocialState`, `Invite`, `PilotTag` (sunucudan). `EntitySpawn` klan etiketini taşır.
- Veritabanı: migration `AddSocial`. Tablolar `online_pilots`, `clans`, `clan_members`, `friends`, `groups`, `group_members`.
- Oyun sunucusu:
  - `ClusterBus`: sunucular arası mesajlaşma, PostgreSQL LISTEN/NOTIFY ile. Her sunucu (gönderen de) her mesajı alır ve kendi pilotlarına dağıtır.
  - Çevrimiçi kilidi (`online_pilots`):
    - Pilot yüklenmeden önce satırı alınır.
    - Başka bir canlı sunucu tutuyorsa ona "bırak" mesajı gider. Satır boşalınca yükleme yeniden denenir (en çok 10 sn).
    - Çıkış ve aktarım kaydıyla aynı transaction'da satır silinir.
  - `SocialStore` veritabanı işlerini ayrı iş parçacığında yapar. `SocialService` grup, klan ve arkadaş kurallarını uygular; her değişiklik tek transaction ve küme çapında bir kilitle yapılır.
  - `SocialHub` oyun iş parçacığında komutları doğrular, hız sınırlarını uygular ve davetleri bellekte tutar.
  - Giriş, çıkış ve harita değişiminde o pilotu listesinde görenlerin durumu yenilenir. Oyundan çıkan gruptan da çıkar; aktarım gruptan çıkarmaz (zone sunucusunun verdiği biletlerde `handover` işareti var).
- İstemci:
  - Sohbet paneli sol altta. Enter yazmaya başlatır ve gönderir, Esc bırakır. Kanallar: Harita, Genel, Grup, Klan. Özel mesaj `/w Ad mesaj`, cevap `/r mesaj`.
  - "Sosyal (O)" penceresinde üç sekme:
    - Grup: üyeler, davet, atma, ayrılma.
    - Klan: kurma; üyeler, davet, atma, ayrılma, dağıtma.
    - Arkadaşlar: çevrimiçi olanların haritası, mesaj, silme, ekleme.
  - Gelen davetler sol üstte Kabul ve Reddet düğmeleriyle çıkar.
  - Gemi adının önünde klan etiketi (`[ETKT] Ad`). Grup üyeleri gemi üstünde ve mini haritada pembe görünür.
  - `--open-social[=sekme]`: debug derlemede Sosyal penceresini kendiliğinden açar (ekran görüntüsüyle test için).
- Yük botları yeni paketleri okur.
- Testler: 122 (yeni paketler, `SocialState`, klan adı ve etiketi kuralları, sohbet temizleme, devir bileti).
- Doğrulandı (ayrı bir test veritabanı ve ayrı portlarla, iki sunucu süreci, gerçek protokolle 27 kontrol):
  - Genel sohbet iki sürece de ulaştı; harita sohbeti haritasında kaldı.
  - Özel mesaj süreçler arasında gitti. Çevrimdışı pilota yazınca bildirim geldi. Genel kanal hız sınırı çalıştı.
  - Farklı süreçlerdeki iki pilot grup kurdu ve grup sohbeti yaptı. Başka fraksiyondan davet reddedildi.
  - Klan kuruldu ve etiket gemide göründü. Klan adı büyük/küçük harf fark etmeksizin tek kaldı. Davet, katılma, klan sohbeti ve dağıtma çalıştı.
  - Arkadaş listesi çevrimiçi durumu ve haritayı gösterdi.
  - Grup üyesi kapıdan diğer sürece geçti; grubu korundu, diğer üye yeni haritasını gördü.
  - Aynı pilotun bileti diğer süreçte kullanılınca eski bağlantı "başka yerden giriş" ile kapandı, yeni süreç pilotu aldı.
  - Çıkan pilot gruptan ayrıldı (iki kişilik grup dağıldı) ve arkadaş listesinde çevrimdışı göründü.
  - Ekran görüntüsünde sohbet paneli, davet kutusu, Klan ve Arkadaşlar sekmeleri düzgün.
  - 40 yük botu iki sürece dağılıp sorunsuz oynadı.
- Kullanıcı denedi: sorun yok.

## Gemi modeli ve uçuş hissi (`gemi-modeli-cyborg` dalı, main'e birleştirildi)
- Başlangıç gemisi Blender'daki Cyborg modeli (`Assets/Ships/Cyborg`): kaplama Blender'da hazırlandı, `.glb` olarak alındı. Modeli olmayan tipler geçici üçgen gövdeyi gösterir.
- Dönüş: Gemi rotaya hızlı döner (90° yaklaşık 0,2 sn, tam geri dönüş yaklaşık 0,25 sn). Dönerken en fazla yaklaşık 20° yatar ve dönüş bitince yaklaşık 0,4 sn içinde düzleşir.
- Saldırırken gemi hedefe dönük kalır, menzilde olmasa da. Hedefe dönükken yana kaydığı tarafa yatar. Diğer gemiler ateş ettikleri gemiye yaklaşık 1,5 sn döner.
- Basılı tutarak uçuş: Kendi gemin her karede imlece yönlenir, sunucuya 0,1 sn'de bir haber verilir. Hedef geminin en az 0,4 sn'lik yol önünde tutulur, böylece imleç gemiye yakınken gemi durup kalkmaz. Sunucu çok sık gelen hareket komutunu atmaz, kısa süre bekletip uygular.
- Saldırı açılınca hedef menzil dışındaysa gemi menzile uçar. Gemiler ekrandaki boyutlarına göre tıklanır.
- Kamera yaklaştı: en uzak 65 m, varsayılan 60 m, en yakın 30 m. Gemi en uzak zoom'da ekran genişliğinin yaklaşık %7'sini kaplar.
- Arka plan: Izgara kaldırıldı; yerine kamerayla sarmalanan yaklaşık 9.000 parlak toz tanesi var (`Core/Space/SpaceDust`).
- Kullanıcı denedi: sorun yok.

## Pencereler, ekran ayarları ve uçuş düzeltmeleri (`pencere-ve-ekran-ayarlari` dalı, main'e birleştirildi)
- Kamera daha çok yaklaşıyor: en yakın 12 m (önceden 30 m). Gemi ekran yüksekliğinin büyük kısmını kaplıyor, can çubukları ekranda kalıyor.
- Mini harita ve sohbet kapatılıp açılabiliyor: sağ üstteki "Harita (M)" ve "Sohbet (C)" düğmeleri ya da panellerin köşesindeki X. Enter kapalı sohbeti açar. Hangar ve Sosyal pencereleri zaten açılıp kapanıyordu.
- Ayarlar penceresi ("Ayarlar (F10)"): pencere veya tam ekran, pencere boyutu (1280x720'den ekrana sığan en büyük standart boyuta kadar). F11 her ekranda tam ekranı açar/kapatır. Tam ekran kenarlıksızdır ve ekranın kendi çözünürlüğünü kullanır. 3D görüntü pencerenin gerçek çözünürlüğünde çizilir; arayüz pencereyle birlikte ölçeklenir.
- Seçimler `user://settings.cfg`'de saklanır, oyun bir dahaki açılışta da öyle başlar. Editöre gömülü çalışırken, komut satırı pencereyi ayarlarken veya panelin ek oyuncu pencerelerinde (`--default-window`) kayıtlı pencere uygulanmaz ve kaydedilmez.
- Kullanıcı denedi: F5'te oyun editörün Oyun sekmesine gömülü açıldığı için boyut ve tam ekran işlemedi (Godot gömülü pencerede yalnızca pencere modunu destekliyor). Düzeltme:
  - Panel eklentisi projede bir kez "embed on play"i kapatır; editör yeniden başlayınca F5 oyunu kendi penceresinde açar. Oyun sekmesinin menüsünden geri açılabilir, o seçim korunur.
  - Hiç seçim yoksa pencere ekrana sığan en büyük standart boyutta açılır (2560x1440 ekranda 1920x1080).
  - Oyun yine gömülüyse Ayarlar penceresi seçenekleri kapatır ve ne yapılacağını yazar.
  - Editör dışında denendi: kayıt yokken 1920x1080 pencere, tam ekran kayıtlıyken 2560x1440 tam ekran açıldı.
- Ekran görüntüsüyle denendi: Ayarlar penceresi, düğme çubuğu, X'ler ve en yakın zoom düzgün. Testler: 122.
- Basılı tutarak uçuşta imleç gemiye çok yakınken gemi kendi etrafında dönüyordu. Sebep: kamera hareket eden gemiyi biraz geriden izliyor (30 m/s'de yaklaşık 3 m), gemiye göre ölçülen yön imleci geminin arkasında bulup gemiyi çeviriyordu; kamera da arkasından dönünce döngü oluşuyordu. Artık yön kameranın baktığı noktadan (ekranın ortasından) ölçülüyor. Kullanıcı isteğiyle: kendi geminin üstüne basmak gemiyi hareket ettirmez; basılı tutarken imleç geminin üstündeyse yeni rota verilmez, gemi kısa basılı tutma rotasını (en çok 0,4 sn) bitirip durur. "Üstünde" diğer gemileri seçerken kullanılan kuralla, geminin ekrandaki boyutuna göre ölçülür (`EntityManager.IsOnPlayerShip`). Basılı tutmayı taklit eden denemede eski kod çapraz imleçte 741° dönüp durup kalktı, yenisi düz gitti.
- Düz uçarken gemi titriyordu (yakın zoom'da belli oluyordu). Sebep: gemi konumu her karede o anki gerçek saatle hesaplanıyordu; karenin işlendiği an birkaç ms oynadığı için gemi kameraya göre sarsılıyordu. Artık `NetworkClient.FrameServerMs` kullanılıyor: kare süresiyle ilerleyen, gerçek saate yavaşça çekilen (100 ms'den büyük farkta atlayan) saat. Ölçüm (1280x720, 12 m zoom, kareler arası ekran konumu sarsıntısı): eski ortalama 0,67 px, %95'lik 5,4 px, en çok 20 px; yeni 0,01 px, %95'lik 0,05 px.
- Kullanıcı denedi: sorun yok.

## Gemi ışıklandırması (`gemi-isiklandirma` dalı, main'e birleştirildi)
- Hata: Sahnedeki tek ışık (Güneş) yukarı doğru parlıyordu; gemilerin kameranın gördüğü üst yüzeyi yalnızca zayıf ortam ışığı alıyordu. Güneş artık yukarıdan, kameranın arkasından ve hafif yandan vuruyor, hafif sıcak renkte, gücü 1,8.
- Kenar ışığı: kameraya doğru alçaktan gelen mavimsi ikinci ışık; gemilerin kenarlarını siyah arka plandan ayırıyor.
- Glow açık ("screen" karışımı): motorlar, lazerler ve parlayan detaylar ışık saçıyor. Varsayılan "soft light" karışımı renkleri donuklaştırıyordu.
- Tonemap: Filmic ve AgX denendi; ikisi de 3D sahnedeki can çubuklarını, istasyon ve seçim halkalarını, isimleri soldurdu (mavi çubuk griye/açık maviye döndü). Bu yüzden Linear bırakıldı; canlılık ışık ve glow ile sağlandı. İleride bu göstergeler 2D katmana taşınırsa tonemap yeniden denenebilir.
- Ortam ışığı 0,6'dan 0,5'e indi (gölgeli taraflar biraz daha derin).
- Ekran görüntüleriyle karşılaştırıldı: Cyborg, showroom'daki koyu bir model, uzak zoom ve otomatik pilotla savaş.

## Kamera açısı ve boşta yalpalama (`kamera-ve-yalpalama` dalı, main'e birleştirildi)
- Kamera daha yandan bakıyor: en uzak zoom'da 45° (önceden her zoom'da 60°). Yaklaştıkça açı 30°'ye kadar yataya iniyor; yakından gemi arkadan ve üstten görünüyor. Açı zoom'un logaritmik payına göre yumuşak geçişle değişiyor; zoom her tekerlek adımına kısa bir geçişle gidiyor.
- 45°'de ekranın uzak köşeleri gemiden yaklaşık 140 m uzakta, sunucunun 260 m görüş yarıçapının içinde. 30°'de ekranın üstü ufkun 5° altında kalıyor.
- Can çubukları önceden 60°'lik kameraya göre sabit eğikti; artık her karede kameraya dönüyor. Çubuklar ve isim ekranda her zoom'da aynı boyutta (yakınlaşınca isim devleşiyor, çubuklar ekrandan çıkıyordu) ve geminin ekrandaki gövdesinin hemen üstünde/altında duruyor.
- Boşta yalpalama: duran gemi hafifçe iniş çıkış yapıyor (±0,15 m), yalpalıyor (±2,5°) ve başını sallıyor (±1,7°). Her gemi kendi ritminde; uçarken yaklaşık yarım saniyede sönüyor, durunca geri geliyor. Yalnızca görsel.
- Ekran görüntüleriyle kontrol edildi: uzak, orta, yakın zoom, showroom modeli ve otomatik pilotla savaş.

## Görüntü netliği (`kamera-ve-yalpalama` dalında)
- Sebepler: Projede hiç kenar yumuşatma yoktu (tırtıklı kenarlar). Dokular yalnızca 2x anizotropik filtreyle çiziliyordu; kamera yandan baktığı için dokular eğik duruyor ve bulanıklaşıyordu. Dokular düşük kaliteli sıkıştırmayla (BC1) içe alınıyordu.
- Düzeltme: MSAA 4x, 16x anizotropik filtre, dokular yüksek kaliteli sıkıştırmayla (BC7; Cyborg ve yeni gelecek dokular için varsayılan, yerel showroom dokuları da).
- Ayarlar penceresine "Kenar yumuşatma" (Kapalı/2x/4x/8x) ve "3D çözünürlük" (%100/150/200; %100'ün üstü süper örnekleme: ince detay daha net, ekran kartı daha çok çalışır) eklendi. Seçimler kaydedilir.
- Düzeltilen hata: Godot kendi komut satırı seçeneklerini `OS.GetCmdlineArgs`'tan çıkardığı için `--resolution` ile açılan test pencereleri tanınmıyordu (kayıtlı pencere boyutunu uyguluyorlardı). Artık açılıştaki boyuttan ve Movie Maker modundan anlaşılıyor.
- 1920x1080 birebir karelerle karşılaştırıldı: kenarlar belirgin şekilde yumuşadı; %150'de ince çizgiler ve doku detayı biraz daha net.
- Showroom modellerinin (ör. Pusat) bulanıklığı incelendi: dokuları 256x256 (54 modelin 38'i 256, 16'sı 512). Yakın zoom'da her doku pikseli ekranda birkaç piksele yayılıyor; asset değişmeden çözülmez. Oyunun kendi gemileri için en az 1024, yakın zoom için 2048 doku önerildi.

## Kayıtlı giriş ve pencereli arayüz (`arayuz-pencereler` dalı)
- Kayıtlı giriş ("Beni hatırla", varsayılan açık):
  - API giriş isteğinde istenirse 30 günlük bir hatırlama jetonu verir; `/auth/resume` bu jetonla şifresiz giriş yapar ve her seferinde yenisini verir. Jeton şifre hash'inin damgasını taşır, şifre değişirse geçersiz olur.
  - İstemci jetonu kullanıcı adıyla `user://account.cfg`'de tutar; şifre hiçbir yerde saklanmaz. Oyun açılınca kendiliğinden giriş yapar. 12 saatlik oturum bitince bilet isterken kendisi yeniler.
  - Çıkış yapınca jeton kalır: şifre alanı boş bırakılıp "Giriş Yap"a basılabilir. Kutunun işareti kaldırılınca kayıtlı giriş silinir. Panelin test oyuncuları (`--name`) jetona dokunmaz.
  - Ayrı portta açılan test API'siyle denendi: hatırlamalı girişte jeton geldi, normal girişte gelmedi; `resume` yeni oturum ve yeni jeton verdi; oturum jetonu hatırlama jetonu yerine geçmedi (401).
- Pencereler: Bütün menüler masaüstü penceresi gibi: üstte bilgi çubuğu (solda ikon ve ad, sağda kapatma), başlıktan sürüklenir, tıklanınca öne gelir, ekranın dışına çıkmaz, yeri hatırlanır. Sol üstte ikon düğmeleri: Hangar (H), Mağaza (B), Sohbet (C), Sosyal (O), Harita (M), Gemi istatistikleri (G), Pilot (P), Ayarlar (F10).
  - Hangar: Gemiler sekmesinde sahip olunan gemiler kart olarak, seçilenin değerleri ve "Bu Gemiyi Kullan". Donanım sekmesinde solda geminin slotlarına göre katlanır bölümler (Silahlar: Lazerler, Jeneratörler: Kalkan ve Motor), her biri slot sayısı kadar kareli ızgara; sağda envanter ızgarası ve seçilen eşyanın bilgisi, "Tak/Çıkar" ve "Yükselt". Eşyalar sürükle-bırak, çift tıklama ya da düğmeyle takılır ve çıkarılır.
  - Mağaza: gemiler, eşyalar ve cephane kartlarla. Hangar ve mağaza her yerde açılır; değişiklik yalnızca üs istasyonunda yapılır (düğmeler kapanır, üstte uyarı çıkar).
  - Gemi istatistikleri: anlık gövde ve kalkan çubukları, durum, hız, hasar, menzil, atış aralığı, isabet, slotlar, cephane, konum.
  - Pilot: ad, fraksiyon, seviye (XP'den, `PilotLevels`: 100, 300, 700, ... XP), sonraki seviyeye XP çubuğu, kredi, klan, harita, gemi ve eşya sayısı.
  - Sohbet ve mini harita da pencere oldu; açık olup olmadıklarını hatırlarlar. Harita penceresinin başlığında harita adı ve koordinatlar.
  - Görünüş tek yerde (`UiStyle`): koyu çelik paneller, mavi kenarlar, seçili sekme ve etkin şeyler amber. İkonlar `Assets/Icons` altında SVG.
- Testler: 134 (hatırlama jetonu, pilot seviyesi).
- Ekran görüntüleriyle kontrol edildi: hangarın iki sekmesi, mağaza, gemi ve pilot pencereleri, ayarlar, giriş ekranı.

### Pencere düzeltmeleri ve savaş kontrolü (aynı dal)
- Saldırınca gemi artık kendiliğinden hedefin menziline uçmuyor: kontrol oyuncuda kalıyor, gemi burnunu hedefe çeviriyor.
- Sol alttaki gövde/kalkan paneli ve sağ üstteki pilot paneli kaldırıldı. Yerlerine sağ üstte küçük "Gemi" (gövde ve kalkan çubukları; hasar, menzil, hız, atış aralığı, isabet, cephane, slotlar, durum) ve "Pilot" (seviye, XP, kredi, fraksiyon, klan, harita, seviye çubuğu) pencereleri geldi: iki sütun ikon ve değer, ikonların ipucu ne olduğunu söylüyor. İkisi de ilk açılışta açık.
- Çıkış Yap düğmesi pencere çubuğunun sonunda (güç ikonu). Pencere çubuğu sol üst köşeye boşluksuz yaslandı, düğmeler bitişik.
- Boyutlandırma: harita (oran korunur), sohbet, sosyal, hangar ve mağaza sağ alttaki üçgenden boyutlandırılır, boyut hatırlanır. Hangar ve mağaza başlıktaki düğmeyle ya da başlığa çift basınca tam ekran olur, tekrar basınca eski boyutuna döner. Hangar ve mağaza ızgaraları sütun sayısını pencere genişliğine göre ayarlar. Ayarlar, Gemi ve Pilot sabit boyutlu.
- Pencerenin başlığındaki ikona basmak pencereyi kapatır.
- Pencerede bir liste sonuna kadar kaydırıldıktan sonra tekerlek kamerayı yakınlaştırıyordu; artık imleç arayüzün üstündeyken tekerlek kameraya gitmiyor.
- Ekran görüntüleriyle kontrol edildi: yeni sağ üst paneller, köşedeki çubuk, harita köşesindeki üçgen, tam ekran hangar ve mağaza. Tam ekran hangarın içerik yerleşirken bir an ekrandan uzun kalması bulundu ve düzeltildi.

### Hızlı erişim çubuğu ve sade paneller (aynı dal)
- Gemi penceresi yalnızca gövde, kalkan ve hızı; Pilot penceresi XP, seviye ve krediyi gösterir. İkisinde de ilerleme çubuğu yok.
- Pencere başlık çubukları inceltildi.
- Harita penceresi haritanın oranını korur; harita pencerenin içini kenar boşluğu olmadan doldurur.
- Sağ alttaki cephane paneli kalktı. Yerine altta ortada 10 slotlu hızlı erişim çubuğu geldi (`QuickBar`):
  - 1-9 ve 0 tuşları slotları kullanır. Hedef kilitliyken cephane slotu o cephaneyle ateş açar; aynı tuş tekrar ateşi keser.
  - Sondaki ok paleti açar. Cephaneler paletten slotlara sürüklenir. Slotlar yer değiştirir, dışarı bırakılınca boşalır.
  - Çubuk her pilot için bu bilgisayarda saklanır.
  - Şimdilik yalnızca lazer cephanesi var; roket, mayın ve özellikler oyuna eklenince palete yeni kategori olarak girer.

### Palet düzeni, hedef paneli ve kapıdan çıkış (aynı dal)
- Hızlı erişim paletinde kategoriler çubuğun hemen üstünde, eylemler onların üstünde. İki sıra da 10'ar gösterir; fazlası uçlardaki oklarla kaydırılır.
- Sol üstteki ve hızlı erişim çubuğundaki ikonlar küçültüldü.
- Hedef paneli (ad, can, mesafe, Saldır/Bırak) ve kapı yanındaki Atla düğmesi kalktı. Atlama J ile yapılır, ateş hızlı erişim çubuğu veya Space ile açılır, hedef Esc ile bırakılır. Dokunmatik ekran için bunlara ileride düğme gerekecek.
- Kapıdan atlayan gemi öbür taraftaki kapının tam ortasında çıkar (sunucu değişikliği).

### Konfigürasyonlar ve sekmeli envanter (aynı dal)
- Her geminin iki konfigürasyonu var; her biri ayrı bir ekipman dizilimi. Aynı eşya iki konfigürasyona birden takılabilir.
- C tuşu ya da Gemi penceresindeki konfigürasyon numarası/ikonu kullanılan konfigürasyonu değiştirir. Her yerde çalışır; sunucu en fazla 3 sn'de bir kabul eder.
- Hangarın Donanım sekmesinde 1 ve 2 düğmeleri düzenlenecek konfigürasyonu seçer. Envanter Lazerler, Kalkanlar ve Motorlar sekmelerine ayrıldı.
- Sohbetin kısayolu artık yalnızca Enter (C konfigürasyona geçti).
- Hızlı erişim çubuğunun solundaki boşluk kalktı; palet sağdan hizalanır. Düğmeler 32 piksele küçüldü, ikonlar eski oranlarına döndü.
- Protokol 9 (hangar durumu konfigürasyonları taşır).

### Dronlar ve katlanır envanter (aynı dal)
- Envanter, ekipman gibi alt alta katlanır bölümlerde (Lazerler, Kalkanlar, Motorlar). Her bölümde eşyalar en güçlüden zayıfa sıralı.
- Dronlar: Kıvılcım (1 slot, 20.000 kredi) ve Nöbetçi (2 slot, 75.000 kredi). Bir pilotun en fazla 8 dronu olur.
  - Lazer ya da kalkan jeneratörü taşırlar; takılanlar geminin hasarına ve kalkanına eklenir, dron lazerleri de cephane harcar.
  - Pilota aittirler; hangi gemiye geçilirse onu izlerler. Geminin arkasında yay biçiminde uçarlar; herkes görür.
  - Mağazada Dronlar sekmesi, hangarın Donanım sekmesinde Dronlar bölümü var.
- Konfigürasyonlar artık tamamen bağımsız: bir eşya 1'de gemide, 2'de bir dronda olabilir.
- Hangar kaydına yanlışlıkla yazılan hesaplanmış alanlar (`ActiveItems`, `IsStored`) çıkarıldı.
- Protokol 10.
- Dronlar hasar almaz ve yok edilmez; şimdilik yalnızca taşıdıkları eşyalar etkili.

- Donanım sekmesinde ekipman "Gemi" ve "Dronlar" sekmelerine ayrıldı; her dron kendi katlanır panelinde. Envanter sağda kaldı.

### Her yerden alışveriş, ortak eşya havuzu (aynı dal)
- Gemi, eşya, dron ve cephane her yerden satın alınır. Takma, çıkarma, yükseltme ve gemi değiştirme hâlâ istasyonda.
- Eşyalar ortak havuzda: bir eşya aynı konfigürasyonda birden çok gemiye takılı olabilir. Gemiden gemiye geçince yeniden düzenlemek gerekmez. Drona takılan eşya o konfigürasyonda gemilerden çıkar (dronlar her gemiyle uçar).
- Donanımda "Tümünü Çıkar" düğmesi etkin gemideki bütün eşyaları gösterilen konfigürasyondan çıkarır.
- Hedef tek vuruşta ölse de verilen hasar görünür (lazer, gemi silinse de son konumuna iner).
- Konfigürasyon en fazla 5 sn'de bir değişir. En fazla 10 dron.
- Dronlar gemiye kemik gibi bağlı değil: gemi dönünce dizilim sınırlı açısal hızla arkasından döner.
- Dronların dizilim kuralı henüz yay; kullanıcının örneğiyle değişecek.
- Protokol 11 (bir eşya konfigürasyon başına birden çok gemide).

### Dron satışı, dizilim kaydı, dron formasyonu (aynı dal)
- Dronlar hangarın Dronlar sekmesinden fiyatlarının yarısına satılır (onay sorulur); üstlerindeki eşyalar envantere döner. Her yerde çalışır.
- "Tümünü Çıkar" artık gösterilen konfigürasyonda etkin gemi ile birlikte dronlardaki eşyaları da çıkarır.
- "Kaydet" bütün eşyaların iki konfigürasyondaki yerini (bütün gemiler ve dronlar) kaydeder, "Geri Yükle" geri takar. Kayıttan sonra alınan eşyalar envantere, satılan dronların yerleri boş kalır. Geri yükleme istasyonda yapılır.
- Dronlar gemiyi daha hızlı izler (saniyede 300°).
- Dronların varsayılan formasyonu: arkada baklava, iki yanda üçlü gruplar; her dron sayısında en simetrik dizilim.
- Dron dizilimi referans fotoğrafa göre yeniden ayarlandı (gemiye ve birbirlerine uzaklıklar). Dronlar ok biçiminde, burunları geminin yönüne döner; dönüşte gövdeye çekilme yok.
- Dronlar gemiyle birlikte gider (geride kalmaz). Gemi dönünce dizilim şeklini koruyarak yay fiziğiyle yumuşakça yeni yerine döner; dronların burunları da yumuşakça geminin yönüne döner.
- Dönüşte dronlar yerlerinden ne kadar büyük açıyla uzaktaysa gemiye o kadar yaklaşır (180°'de yarı uzaklık), yerlerine oturdukça açılır.
- Protokol 12.

### Roketatarlar ve yeni mağaza (dal `faz-roketler`, `dron-dizilim` üzerinde)
- İki yeni silah: roketatar (RA-1, RA-2; saldırırken sürekli tek roket) ve çoklu roketatar (ÇR-1, ÇR-2; roketleri tek tek doldurup 4/6'lı salvo atar). Oyuncu gemilerinde birer yuva.
- Roketler (R-1, R-2, R-3) cephanede; hızlı erişim çubuğunda "Roketler" kategorisinden seçilir. Roketler hedefe güdümlü uçar, sunucu isabeti ve hasarı hesaplar.
- Hangarda Roketatar ve Çoklu Roketatar bölümleri; motorlar artık "Hız Jeneratörü".
- Mağaza yeniden tasarlandı: Gemiler, Dronlar, Silahlar ▾, Jeneratörler ▾, Cephane ▾ menüleri; altta eşya kartları, üstte bilgi paneli, miktar kutusu ve Satın Al.
- Protokol 13.
- Envanterde eşya sınırı kalktı (eskiden 60); tek alışverişte en fazla 100 adet.
- Seçili roketten hiç yoksa (ör. yalnızca R-3 alınmışken varsayılan R-1 seçili kalınca) roketatarlar elde olan rokete kendiliğinden geçer; hızlı erişim çubuğu da bunu gösterir. Protokol 14.
- Dronların burnu artık dizilim dönerken bile her an geminin baktığı yönde (ayrı yayla gecikmeli dönmüyor).
- Dronların kendi dönüşü yumuşatıldı: burunları geminin yönüne hızlı bir yayla döner, birden dönmez.

### Faz 8: Genişleme (dal `faz-8-genisleme`)
- 25 harita: her fraksiyona 8 (kodlar 1-1 .. 3-8), ortada 4-1. Üsler f-1 ve f-8'de. f-4'ten f-5'e 4-1 üzerinden geçilir. Her yerde fraksiyonlar arası savaş (güvenli bölgeler hariç). Ölen oyuncu yakın üssünde doğar.
- Altı yeni yaratık (Skitter, Hornet, Brute, Warden, Ravager, Colossus); güç f-1'den f-7'ye artar, f-8 daha hafif.
- İkinci para birimi Eter: 4-1 ve f-5..f-8'deki (kademe 5+) yaratıklardan düşer; Eter ekipmanları (EL-1, ER-1, EÇ-1, EK-1, EH-1) yalnızca Eter'le alınır ve yükseltilir.
- Hammaddeler (Lümen, Piroks, Egit, Veloks): ölen yaratık, öldürene görünen bir kutu bırakır (60 sn); üstünden geçince toplanır. Hammadde penceresinde (K) "Kullan" açılırsa Lümen 10 lazer mermisini, Piroks bir roketi %10 güçlendirir; Egit kalkanı, Veloks hızı 10 dakika %10 artırır. İstasyonda hepsi tek düğmeyle satılır.
- Yükseltme penceresi (U): eşyalar ve dronlar (dron seviyesi taşıdığı eşyaları güçlendirir) her yerde yükseltilir; hangarda yükseltme yok.
- Hangarda çoklu seçim (Ctrl tek tek, Shift aralık), seçilenleri birlikte sürükleyip takma/çıkarma, Tak/Çıkar/Sat düğmeleri. Eşya ve dron satışı oturum başına bir kez şifreyle açılır ve her satışta onay sorulur; gemiler satılmaz. Hangar ve mağazadaki açıklama yazıları kaldırıldı.
- Protokol 15 (hangar sayıları artık bayt sınırında değil).
- Kutular artık yalnızca tıklanarak toplanır: gemi kutunun tam üstüne gider (protokol 16). Otopilot da kutularını toplar.
- Kamera gemiyi geriden gelmeden takip ediyor.
- Kazanılanlar ekranın üstünde, arkasında panel olmadan alt alta yazılıp kayboluyor.
- Hammadde penceresi sürükle-bırak: üstte hammaddeler, altta lazer/roket/kalkan/hız; hammadde ilgili kutuya bırakılınca kullanılır.
- Hangarda eşyalar panelin herhangi bir yerine bırakılınca takılır/çıkarılır; dronlara toplu takma bütün dronlara dağılır. Yükseltme penceresinde dronlar ızgarada. Hangarda kredi ve Eter yazmıyor.
- Hammadde artık adet seçilerek yatırılıyor (1-1000 ya da hepsi; protokol 17); güçlendirmeye tıklamak onu kapatmıyor.
- Kutular düzlemin biraz altında, üstlerinde el imleci, toplayınca patlama yok. Yükseltme penceresinde dronlar eşya kutusu gibi. "Boş slot yok" uyarısı kaldırıldı.

### Toplu çizim (dal `faz-multimesh`, 2026-12-14)
- Gemiler, yaratıklar, dronlar, lazerler, roketler, patlamalar ve ganimet kutuları mesh ve malzeme başına bir MultiMesh ile çiziliyor (`SpaceRenderer`, `InstanceBatch`, `ModelParts`); görüş dışındakiler nesne nesne atılıyor.
- Can ve kalkan çubukları, isimler ve hasar sayıları 2D katmanda (`SpaceOverlay`).
- FPS testine savaş aşamaları, oyun kodu, çizim CPU ve GPU süreleri ve `--stages` eklendi.
- Sonuç (RTX 4080, en kötü durum): 150 gemi ve 1500 dronda 2416'dan 51'e çizim çağrısı, 324'ten 434'e FPS; savaşta 61'den 277'ye FPS. Ayrıntılar, karmaşıklık ve kısıtlar `docs/TOPLU-CIZIM-RAPORU.md`'de.

### Dron formasyonları (dal `faz-formasyonlar`, 2026-12-14) ✅ (`main`'e birleştirildi)
- 13 formasyon mağazanın Dronlar ▾ Formasyonlar bölümünde: Halka, Ok Ucu, Kama, Mızrak, Elmas, Yıldız, Çift Ok, Kıskaç, Yengeç, Güve (kredi), Yarasa, Kalp, Kalkan Duvarı (Eter). Yalnızca görünüş; bir kez alınır (`FormationCatalog`, `HangarRules.BuyFormation`/`SelectFormation`).
- İlk formasyon alınınca hızlı erişim çubuğunun paletinde "Dron formasyonları" sekmesi açılır: varsayılan (Standart) ve alınanlar; slottan basınca seçilir, kullanılan yanar. İkonları formasyonun kendi çiziminden üretilir (`FormationIcon`).
- Seçilen formasyon `DroneLook`'un üst bitlerinde gider, herkes görür. Az dronla en simetrik yerler dolar (önce gemiye en yakın aynalı çiftler, tek sayıda ortadaki yer). Protokol 19.
- Test için kendine Eter verme: mağazada "+1.000.000 Eter" (yalnızca `--dev` sunucularda); test kredisi düğmesi de 1.000.000.
- Kalkanı olmayan konfigürasyonda gemi üstünde kalkan çubuğu çizilmiyor; can çubuğu yerinde kalıyor.
- Dronlar gemiye yaklaştırıldı ve sıklaştırıldı (referans ekran görüntüleri, goliath_solace boyunda gemi): varsayılan dizilimde arka grup 8,4 m, yanlar 8,6 m; satın alınan formasyonlar ~%72'ye küçüldü, hiçbir dron gemi merkezine 6 m'den yakın değil.
- Formasyonlar 3,2 m'lik kare ızgaraya dizildi (dronlar hizalı, eşit aralıklı); varsayılan dizilimde üç grup da 8,6 m uzakta. Dron takibi değişti: bütün dizilim tek parça halinde sabit açısal hızla (saniyede yarım tur) gemiyi izler; yaylar, içeri çekilme ve dronların tek tek gemiye dönmesi kaldırıldı.
- Formasyonların eski şekilleri geri geldi, yalnızca hizalandı (aynı sütun ve sıradaki dronlar aynı çizgide, gövdeye değmeden); dizilim yine hızlı döner (yarım tur 0,4 sn).
- Formasyon editörü (paneldeki "Formasyon Editörü"): her formasyonun her dron sayısı için dronların yeri 2D düzlemde sürüklenerek ya da koordinat yazılarak ayarlanır; `Assets/Formations/FormationLayouts.json`'a hemen yazılır, açık oyun bir saniye içinde gösterir.
- Yarasa formasyonu kaldırıldı (değeri saklı; alanların hangarından yüklenirken düşer). Dizilimin dönüşü biraz yavaşladı (yarım tur 0,5 sn).
- Dron dizilimi gemiden en fazla 90° geride kalır; gemi hızlı dönünce dizilim ters yöne dönmüyor.
- Dron dizilimi yumuşakça hızlanıp yavaşlayarak döner; geride kaldıkça bütün dizilim şeklini koruyarak gemiye yaklaşır (90°'de %75).
- Dronların gemiye yaklaşması geminin dönüş hızına bağlı: küçük/yavaş dönüşte neredeyse hiç (15°: %98), hızlı ve büyük dönüşte çok (90°: %71, 180°: %67).
- Dronlar tek tek sallanmıyor; boşta duran geminin aşağı yukarı salınımını bütün dizilim birlikte izliyor (yalnızca dikeyde).
- Formasyon editörü geliştirildi: gemi merkezi işaretli; dronlar başka dronlarla, gemi merkeziyle ve pivotla aynı hizaya yapışır (pembe çizgi ve parlama); çoklu seçim, Taşı/Döndür/Ölçekle araçları, pivot (seçimin merkezi, gemi merkezi, dron ya da serbest nokta), açı ve uzaklık adımlarıyla yerleştirme, sürüklerken X/Y eksen kilidi, görünümü kaydırma ve yakınlaştırma, elle ve sınırsız girilen değerler. Düzeni çizim programları gibi: menüler, araç seçenek çubuğu, ikonlu araç kutusu, özellikler paneli, durum çubuğu.
- Editörde yeni taslak formasyonlar açılır, adı değiştirilir ve silinir (`DraftFormations.json`; oyun okumaz); oyunun kendi formasyonları silinemez.
- İstasyon ve kapılar gemilerin düzleminin altına indi (13 m ve 7 m); gemiler ve dronlar artık içlerine girmiyor.

### Prompt.md geliştirmeleri (dal `gelistirmeler`, 2026-12-14)
- Kontroller: Ctrl lazer ateşini açıp keser, Space roket atar (kilitli hedefe, lazer saldırısı olmadan da). Hızlı erişim çubuğunda "Otomasyon" (roketatar ve çoklu roketatarın otomatik atışı için iki anahtar) ve "Hızlı cephane satın alma" (mağazadan "Hızlı erişime ekle") kategorileri. Bedava cephane yok: Standart 1 kredi, yeni pilot 10.000 Standart'la başlar; cephane bitince elde olan başka cephaneye geçilir (protokol 21).
- Yaratıklar: 5. kademeden itibaren daha sert; her türün boss'u (4 kat gövde, 1,6 kat hasar, 5 kat ödül) ve uber'i (12 kat, 3 kat, 15 kat) var. Her haritada birkaç boss; bütün uberler yalnızca yeni 4-2 haritasında (4-1'den gidilir), 4-3 (4-2'den) en güçlü bossların haritası. Yıldız Sistemi penceresi (Y): bütün haritalar ve bağlantıları (protokol 22).
- Pet: mağazadan bir kez alınır; lazer ve kalkan takılır; Savunma, Toplama ve Kamikaze modülleri ayrı alınır; yakıt yok; Yükseltme penceresinde 10 seviye (gövde artar, slotlar açılır). Pet penceresi (L), hızlı erişim çubuğunda Pet kategorisi (protokol 23).
- Testler: 195.
- İkinci tur (2026-12-15): Space yalnızca roketatarla atar (çoklu roketatarı yalnızca otomasyonu ateşler). Mağazada "Hızlı erişimden çıkar". Mağaza penceresi içeriğe göre genişlemiyor (uzun değerler sarılıyor). Pet boştayken pilotun etrafında 1 sn gecikmeyle rastgele yerlere gidiyor, hareket ederken arkadan izliyor. Hangarın Donanım bölümünde Pet sekmesi (lazer, kalkan, modül slotları; sürükle-bırak). Pet penceresi küçük sabit bir panel oldu. Yıldız Sistemi altıgenlerle, fraksiyon bantlarıyla; yakınlaştırılıp kaydırılabiliyor, yeni haritalara yer var. Testler: 196.
- Üçüncü tur (2026-12-17): Hangarın Pet sekmesinde envanterin kendi "Modüller" bölümü (takılı olmayan modüller; sürükle-bırak, çift tıklama ya da basarak takılır). Hızlı cephane satın almalar palette mağaza sırasıyla (cephane, sonra miktar) diziliyor. Toplanacaklar düğmesi yalnızca Toplama modülü seçiliyken görünüyor. Pet onarımı beklemesiz. P peti çıkarır/geri çağırır (Pilot penceresi I'ya geçti). Showroom panelinin genişliği sabit. Ayarlar penceresi sekmeli: Grafik (V-Sync, kare sınırı eklendi), Ses, Kısayollar (bütün tuşlar değiştirilebilir), Arayüz (arayüz boyutu, FPS göstergesi). Yaratıklar kapıdaki oyuncuya, ona ateş etmedikçe saldırmıyor; uzaklık yüzünden bıraktıkları hedefe 10 sn dönmüyor. Testler: 199.
- Dördüncü tur (2026-12-17): Bir eşya bir konfigürasyonda tek yerde kullanılır (etkin gemi, dron ya da pet); kullanılan eşya o konfigürasyonun envanterinde görünmez, pete takılan eşya artık gemiden sessizce alınmaz. "Tümünü Çıkar" petin eşyalarını da çıkarır. Pet penceresi küçüldü. Yaratıklar kapıların 150 m yakınında doğmaz ve devriye atmaz. Hızlı erişime cephane satın alma eklenince yazı çıkmaz. Testler: 201.
- Beşinci tur (dal `roketler-mayinlar`, 2026-12-17): Pet penceresi daraldı. Roketatar ve çoklu roketatar ayrı cephane kullanır (yeni Ç-1/Ç-2/Ç-3 salvo roketleri); hızlı erişim çubuğunda ikisinin ayrı sekmesi var. Seçili roketin slotunda atılan roket başına kutu: doldukça dolar, atınca boşalır; seçili roket slotuna hedef varken basınca roketatar atar, çoklu roketatar dolmuş kadarını atar. Mayın bırakıcı (MB-1, MB-2) ve mayınlar: Patlayıcı (hasar) ve Yavaşlatıcı (etraftakileri 6 sn %50 yavaşlatır); bırakıldıktan 5 sn sonra üstünden geçen gemiyle patlar. Mağazada Silahlar ▸ Mayın Bırakıcı, Cephane ▸ Çoklu Roket ve Mayın; hangarda Mayın Bırakıcı slotu. Protokol 24. Testler: 208.
- Altıncı tur (dal `roketler-mayinlar`, 2026-12-17): Roket kutuları slotun ortası çevresinde çemberde (ilki üstte, 360°/adet aralıkla; hep aynı boyda). Yaratıklar kendilerine ateş etmeyen birini kovalarken kapının çevresine girmez, yalnızca saldırdığımız yaratık kapıya kadar gelir. Kendi petimize tıklayıp saldırabiliyoruz. Mayınlar haritadaki herkese, sonradan gelenlere de görünüyor. Gemilerde ekstra slotları, hızlı erişim çubuğunda Ekstralar sekmesi, mağazada Ekstralar ▸ IŞ-1 Işınlayıcı (5 sn sonra en yakın üsse; 120 sn'de bir); takılınca çubuğa eklenir, çıkarılınca kalkar. Protokol 25. Testler: 213.
- Yedinci tur (dal `roketler-mayinlar`, 2026-12-17): Etkin slotun sarı çerçevesi inceldi. Roket kutuları küçük daireler, dolu ya da boş (dolma animasyonu yok). Hızlı erişim çubuğu ikiye çıktı: üstteki F1-F10 ile kullanılır, Ayarlar penceresi F12'ye geçti, palet iki çubuğun üstünde açılır. Işınlayıcı Yıldız Sistemi penceresini açar, basılan haritaya ışınlar; test için bekleme süreleri 0 (`docs/TEST-NOTLARI.md`). Çoklu roketatarın dolan roketleri harita değişince boşalmıyor. Kendisine ateş edilmemiş yaratıklar kapının 120 m'sine girmez, 90 m'sindeki oyuncuyu bırakır. Mayınları sahibi ve petler de dahil herkes patlatır. Pet hızını pilotun hızına ve uzaklığa göre ayarlar. Formasyon değişince yeni dizilim büyüyerek gelir. Protokol 26. Testler: 217.
- Sekizinci tur (dal `roketler-mayinlar`, 2026-12-17): Işınlayıcı haritayı seçince hemen ışınlamıyor: Yıldız Sistemi penceresinin altındaki Atla düğmesiyle ışınlıyor; ışınlayıcı takılıysa pencere Y ya da sol üstten açılınca da çalışıyor. Hızlı erişim paletinin düğmesi çubuktan ayrıldı, ikinci çubuğun sağındaki boşluk kalktı. Yavaşlatıcı mayın artık istemciye bildiriliyor (`SpeedPacket`): gemi yavaş gidiyor, geri sıçramıyor, Gemi penceresinde hız mavi. Pet dibimizdeyken biraz daha hızlı. Gemi isimleri küçük ve uzaklıktan bağımsız aynı boyda. Protokol 27. Testler: 217.
- Hasar sayıları yalnızca ilgililere: başkalarının savaşında lazerler görünür, sayılar görünmez; sunucu o atışların hasarını göndermez. Kilitli hedefe gelen her hasar ise kimden gelirse gelsin görünür (başkalarınınki soluk).
- Mayınlar bırakıldıkları yerde, gemilerin düzleminde görünüyor. Roket türü değişince roketatarlar baştan doluyor. Boss'lar her şeyde 4 kat, uberler 8 kat (önce 4/1,6/5 ve 12/3/15).
- Yaratıklar yenilendi (2026-12-18): Ikarus, Hermes, Spartakus, Atalanta, Atlas, Attila, Athena, Leonidas, Fenrir, Ymir, Kybele, Korybant, Maya; her birinin boss'u ve uber'i (4 ve 8 kat). Değerler özgün ve geçici, dengeleme sonra yapılacak. Protokol 28. Testler: 218.
- Prompt.md maddeleri (2026-12-18): Hedefi yok olan roket son görüldüğü yere uçup küçük patlamayla biter; mayın sahibi haritadan çıkınca kalır. Her konfigürasyonun kendi kalkanı var. Kalkan jeneratörlerinin emme oranı (KJ-1 %60 … EK-1 %90). Yaratıklar kısa menzilli (24–42 m), hedefe kilitlenince bir an bekleyip ateş eder, hedefin çevresinde bir çembere dağılır. Pet savunurken hedefin çevresinde döner, boştayken pilot 25 m'den yakınsa kıpırdamaz. Kendi gemimize gelen vuruşta kalkan parlaması. Seyir Defteri (N). Sunucular arası geçiş (dal `sunucu-gecisi`): geçici durum `ShipCarry` ile taşınır, istemci için aynı sunucudaki atlama gibi; iki gerçek sunucuyla denendi (3-5 → 4-1, sunucu tarafı 62 ms). Testler: 228.
- Prompt.md, ikinci tur (2026-12-18): Savunan pet hedefin çevresinde dönmüyor, birkaç saniyede bir menzil içinde rastgele bir yere geçiyor. Pet daha yavaş (pilotun 1,1 katı) ve harekete yavaştan başlayıp hızlanıyor. Pet, pilotun yalnızca roketle saldırdığı hedefe de saldırıyor; kamikaze roketle saldırılan hedefe de gidiyor ve yola çıkınca geri dönmüyor. Kalkan parlaması artık geminin çevresindeki çemberin vuruş gelen taraftaki parçası. Roketler hedefin çevresinde tur atmıyor. Haritaya girdikten sonra kapı 5 sn kullanılamıyor.
- Petin ateşi yaratığı kapıya çekmiyor (2026-12-19): yaratık pete karşılık veriyor ama yalnızca pilotun kendisi saldırdıysa kapıya kadar geliyor.
- Korsan haritaları (2026-12-19, dal `korsan-haritalari`): 4-3 → 5-1 → 5-2 → 5-3 → 4-3, tek yönlü kapılarla (çıkış kapıları atlanamaz). Korsan yaratıkları Korsar, Turgut, Barbaros (boss'larıyla) yalnızca bu haritalarda. 5-2'de hangarsız karakol: güvenli bölge, mağaza, hammadde satışı; donanım değiştirilemez. 5-3'te üç kristal alanı: Kuvars, Ametist, Plazmit; tıklayıp üstüne gidilerek toplanır, ilk varan alır. Kristaller karakolda Enerjiye çevrilir (Pilot penceresinde görünür; henüz harcanmıyor). Işınlayıcı korsan haritalarına gitmez. Protokol 29. Ayrı veritabanıyla uçtan uca denendi: 5-3'te 4 kristal toplandı, 5-2'de 6 Enerjiye çevrildi. Testler: 248.
- Korsan haritaları, ikinci tur (2026-12-19, aynı dal): Korsanların boss ve uberi yok. Işınlayıcı korsan haritalarına gitmez, oralardan dışarı da götürmez. Yaratıklar petlere ateş etmez; pete saldırınca pilotunu hedef alır. Yaratıklar önce dümdüz menzile girer, sonra hedefin çevresindeki çemberde boş bir yere geçer.
- Hammaddeler, depo, ticaret noktası, güçlendirme (2026-12-19, aynı dal): Kristaller ayrı tür olmaktan çıktı, hammaddelerle birleşti; bütün hammaddeler gerçek adlarla: Neon (lazer), Hidrazin (roket), Titanyum (kalkan), Ksenon (hız); korsan hammaddeleri Kuvars, Ametist, İridyum (5-3'te kristal) ve Helyum-3, Trityum (korsanlar bırakır), yalnızca 5-2'de Enerjiye çevrilir. Geminin deposu sınırlı (Çaylak 1000, Mızrak 2500, Kale 5000): Hammaddeler ve Gemi penceresinde dolu / sığa görünür, dolunca kutunun kalanı yerinde kalır. Her istasyonda bir ticaret noktası (amber platform): üstüne gelince "Hammadde Sat" düğmesi satış penceresini açar; oradayken Hammaddeler penceresinde de satılır (tür ve adet seçilerek). Hammaddeler penceresi boyutlanır, yalnızca depodakileri gösterir, güçlendirme yapmaz; güçlendirme ayrı pencerede (T): sürükle-bırak ya da basıp küçük pencerede hammadde ve adet seçerek. Kalkan ve hız güçlendirmesi gerçek saatle biter (12:00'de 30 dakikalık, 12:30'da), lazer ve roket kullanıldıkça. Toplayıcı pet kristalleri de toplar, toplama grupları Pet penceresinde sekmelerde. Pet P ile ya da hızlı erişimden fırlatılınca Pet penceresi açılır; modül slotu peti o modülle fırlatır. Protokol 30. Ayrı veritabanıyla denendi (ticaret noktası, satış penceresi, depo, güçlendirme penceresi ekranda görüldü). Testler: 259.
- Prompt.md, üçüncü tur (2026-12-19, aynı dal): Kaçan oyuncunun peşine yaratık hemen düşmüyor, nereye gittiğine saniyede bir bakıyor. Toplamak zaman alıyor: yaratık kutuları 0,8 sn, kristaller türüne göre 2,5–5 sn; ekranda tıklanan kutunun çevresinde dolan bir halka. Pet yeniden yazıldı: izlerken pilotundan hızlı değil, yalnızca geride kalınca yetişip hızını pilotunkine eşitliyor; kamikaze son hızla, durmadan hedefe uçuyor; toplarken kaynaktan kaynağa hızlanıp frenliyor (petin hızı pilotun 1,25 katı). Test ışınlanması: debug istemcide Yıldız Sistemi penceresinde "Test: Işınla" (yalnızca `--dev` sunucuda). Hammadde kutularında bilgi kutusu (üstünde durunca ya da basınca). Güçlendirme penceresinde kutular eşit boyda. Enerji Pilot penceresinde görünmüyor. Miktar kutuları (mağaza, satış, güçlendirme) hazır miktarları alt alta açan, yeniden basınca yazılabilen tek bir kutu; satarken ve kullanırken eldekinden fazlası gösterilmiyor. Hızlı erişime cephane satın alma kutudaki miktarla ekleniyor (yazılmakta olan da sayılıyor). Testler: 261.
- Prompt.md, dördüncü tur (2026-12-19, aynı dal): Paneldeki sunucular önceki turun sunucu değişikliklerinden önce açılmıştı (toplama süresi, pet, test ışınlanması o yüzden görünmüyordu). Toplama süreleri en çok 1 sn (Kuvars 0,6, Ametist 0,8, İridyum 1; yaratık kutusu 0,3). Pet uçan pilota önce dümdüz yaklaşıyor, sonra çevresinde rastgele bir yere yerleşiyor; yaklaşırken 25 m'ye girince durup kalması düzeldi; ivmesi 20 m/s². Miktar kutusu her basışta liste ile yazma arasında değişiyor. Hammadde bilgi kutusu sabit boyutlu, kaydırılıyor. Hızlı erişime eklenen cephane satın alma aynı cephanenin öbür miktarlarının yerini alıyor. Testler: 261.
- Prompt.md, beşinci tur (2026-12-19, aynı dal): Kamikaze pet hedefi geçip zikzak çizmiyor (isabet her tick bakılıyor, hedefin varacağı yere nişan alıyor). Toplayan pet kaynaklar arasında hızlı hızlanıp frenliyor. Pet içerideyken modül seçmek (hızlı erişim ya da Pet penceresi) onu o modülle çıkarıyor; önceden iki komut art arda gittiği için sunucu ikincisini atıyordu. Petin kendi hammadde deposu: topladıkları oraya gidiyor, dolunca toplamayı bırakıyor; Hammaddeler penceresinde ayrı depo olarak görünüyor, satışta kullanılıyor, gemiyle iki yönlü aktarılıyor (pet 30 m yakınken). Pet arkadan izliyor, önümüze geçmiyor. Kristallerin miktarı var (büyükleri seyrek), toplama süresi birim başına 0,25 sn. Mini haritada filtreler: yaratık türleri ve hammaddeler, bulundukları alanları gösteriyor; 5-3'ün kristal alanlarının her birinin kendi kristalleri var. Miktar kutusunda yazarken imleç basılan yere gidiyor, yazı boyanmıyor. Güçlendirmede hammadde yoksa da pencere açılıyor (miktar 0). Protokol 31. Testler: 270.
- Görevler, yetenekler, yeni gemiler (2026-12-19, dal `gorevler-skiller`; Prompt2.md, kaba taslak): Görevler penceresi (Q) ve 5 basit görev (ödül: kredi, XP, Eter, yetenek puanı; en fazla 3 birden). Yetenekler penceresi (V): Savaş, Madencilik, Mühendislik dalları, puanlar yaparak kazanılır (yaratık öldürmek, hammadde toplamak, yükseltmek). Lazer ve roket hassasiyeti ıskaları azaltır, en üstte hiç ıskalanmaz (roketler artık ıskalayabilir); madencilik toplanan miktarı artırır; mühendislik yükseltmeleri ucuzlatır. Yeni gemiler Şahin, Titan, Amiral; gemiler 5 seviyeye yükseltilir (Yükseltme penceresinin Gemiler sekmesi). Protokol 32. Ayrı veritabanıyla denendi (iki pencere ekranda görüldü). Testler: 284.
- Prompt.md, altıncı tur (2026-12-20, dal `gorevler-skiller`): Hammaddeler penceresi ikiye bölündü: solda gemi, sağda pet; ortada "▸" ve "◂" her şeyi (önce seçilenleri) aktarıyor; kutular Ctrl/Shift ile çoklu seçilip öbür depoya sürükleniyor, çift basmak aktarıyor; pet içerideyken de aktarılıyor. Pet daha geriden (12-20 m, ±45°) izliyor, takip ederken sert dönüşte yavaşlıyor. Mini haritanın filtre düğmesi bir kez kapandıktan sonra açılmıyordu (serbest bırakılan liste alanda kalıyordu), düzeldi. Ticaret penceresinin genişliği sabit, miktarlar eldekinin hepsiyle başlıyor. Hangarda K1/K2 yalnızca öbür konfigürasyonda o gemide (ya da dron, pette) kullanılan eşyada. Görevler yalnızca istasyonlarda alınıyor. Dron formasyonları her gemide aynı boyda. Boyutlanan pencereler (hangar, harita, sohbet, mağaza…) artık yalnızca sağ alt köşeden büyüyüp küçülüyor; sahnedeki çapalar yüzünden iki yandan ya da sol üstten değişiyordu. Testler: 285.
- Prompt.md, yedinci tur (2026-12-20, dal `gorevler-skiller`): Hangar yeniden: her geminin her konfigürasyonda dronları ve peti dahil kendi dizilimi var (`ItemFit`); başka gemilerin dizilimi bir gemiyi hiç etkilemez ve hangarda görünmez. Gemiler sekmesinde "Düzenle" (gemi etkin olmadan dizilimini düzenler) ve "Aktif Et". Öbür konfigürasyonda kullanılan eşya K1/K2 yerine ince mor bir çerçeveyle gösteriliyor. Eski kayıtlar taşınıyor (dron ve petteki eşyalar her gemiye aynı yere). Protokol 33. Dron formasyonları her gemide Kale'nin eski boyunda. Harita filtreleri kaldırıldı. Pet daha geriden (20-30 m) izliyor, dönüşte belirgin yavaşlıyor (90°'de %60) ve yavaşça hızlanıyor, pilot durunca yavaşlayarak yanına geliyor. Büyük gemilerin çıplak hızı düşürüldü (Şahin 32, Titan 20, Amiral 12): HJ-2'lerle dolu hiçbir gemi 60 m/s'yi pek geçmiyor. Testler: 288.
- Prompt.md, sekizinci tur (2026-12-20, dal `gorevler-skiller`): Tıklanan noktayı aşma düzeltildi: kısa tıklama da bir kare "basılı tutma" sayılıp geminin 0,4 sn önüne uzatılmış hedef yollanıyordu (91 m/s'de ~36 m öteye); artık 0,18 sn'den kısa basış tam o noktaya gider, basılı tutup bırakınca imlecin altına gidilir. Pet çok yavaştı: basılı tutarak yönlendirilen pilotun rotası her 0,1 sn'de biraz değişiyor, pet her küçük düzeltmede dönüş yavaşlaması alıp 3 m/s'ye düşüyordu; 30°'ye kadar dönüş artık bedava, dönüş yavaşlaması hafifledi (90°'de %72), toparlanma 14 m/s², hızlanma 30 m/s², pilot durunca frenleme 12 m/s², yaklaşırken dönüşte yavaşlamıyor. "Tümünü Çıkar" petin modüllerini de çıkarıyor. Hız jeneratörleri 2-3-4 (HJ-1, HJ-2, EH-1); gemilerin çıplak hızları arttı (Çaylak 36, Mızrak 38, Kale 34, Şahin 36, Titan 28, Amiral 22). Boyutlanabilir pencereler her kenar ve köşeden boyutlanıyor. Testler: 290.
- Prompt.md, dokuzuncu tur (2026-12-20, dal `gorevler-skiller`): Konfigürasyonlar kaldırıldı: her geminin (dronları ve peti dahil) tek dizilimi var (`OwnedItem.Fits`); eski kayıtlarda kullanımdaki konfigürasyonun dizilimi kalıyor. C tuşu, Gemi penceresindeki konfigürasyon numarası, `SwitchConfig`, konfigürasyon kalkanları ve öbür konfigürasyon çerçevesi gitti. Protokol 34. Hangar sekmesiz: Gemiler sayfasıyla açılıyor, "Düzenle" Donanım sayfasını açıyor, sol üstteki "◂ Gemiler" geri dönüyor; Aktif Et üstte, Düzenle altta ve hiç kaymıyorlar. Eşyalar kutuyla seçiliyor, seçili eşyalardan birine çift basınca hepsi takılıyor ya da çıkarılıyor. Gemi her zaman imlecin altındaki noktaya gidiyor (basılı tutmada da öne uzatma yok; basılı tutma 0,25 sn ya da 12 piksel kaymayla başlıyor). Pet pilotla aynı anda kendi yolunun sonuna varıp bir anda duruyordu; artık hedefi frenleme mesafesi kadar ileride, pilot durunca 22 m/s² ile yumuşakça frenleyip 24 m içinde yerleşiyor. Pencerelerin köşesindeki üçgen kaldırıldı. Testler: 290.
- Prompt.md, onuncu tur (2026-12-20): Hangarda petin modül slotları öbür slotlar gibi (`ItemCell` modül de taşıyor); modül seçilip Tak/Çıkar ile, çift basarak ya da sürükleyerek takılıyor. Envanterin sağındaki boşluk kalktı (sütun genişliği ızgaraya, bölüm kenarlarına ve kaydırma çubuğuna göre). Seçim değişti: tek basış yalnızca o eşyayı seçer, Shift+basış aynı eşyaların hepsini (tür ve seviye), Shift basılıyken sürüklemek kutu çizer (en soldaki eşyanın solundan da başlıyor; önceden bölüm kenarı "boş yer" sayılmıyordu), seçili birine çift basmak hepsini takar ya da çıkarır. Uzayda gemilerin düzlemini gösteren ızgara ve gönderilen noktada işaret, gemiden ona çizgi (`MoveGuide`): yoldayken amber, gemi tam üstünde durunca yeşil, başka yerde durursa kırmızı. Ayrı sunucularla ekranda görüldü (ızgara, çizgi, varışta yeşil işaret; petin modül slotları, envanter).
- Prompt.md, on birinci tur (2026-12-20): Hangarda Shift+basış aynı eşyaları basış bırakılınca seçiyor; bırakmadan sürüklenirse kutu seçimi oluyor. Kutu artık pet modülleri dahil her türden eşyayı seçiyor; farklı türde eşyalar birlikte takılınca her biri kendi slotuna gidiyor. Ticaret noktası (amber platform, "Hammadde Sat" düğmesi ve satış penceresi) kaldırıldı: hammaddeler istasyonun güvenli bölgesinde Hammaddeler penceresinden satılıyor, karakolda korsan hammaddeleri "Dönüştür" ile Enerjiye çevriliyor. Ekranda görüldü (istasyonda satış bölümü). Testler: 290.
- Prompt.md, on ikinci tur (2026-12-20): Hangarın envanteri her sekmede aynı: Pet sekmesinde de bütün eşyalar, Gemi ve Dronlar sekmesinde de takılı olmayan pet modülleri görünüyor; takılan her şey kendi yerine gidiyor (modüller petin modül slotlarına, Pet sekmesinde petin taşımadıkları gemiye). Durunca kayma: kendi gemimiz, sunucunun rotası aynı noktada aynı hızla bitiyorsa kendi tahmin ettiği rotayı koruyor; eski kodda `--pointer-test=stop` (kavisli uçuş, kısa tıklamayla durma, donan kare) durduktan sonra 2-5 mm kayma ölçüyordu, şimdi sıfır. Testler: 290.
- Prompt.md, on üçüncü tur (2026-12-20): Hangarın panelleri pencerenin altına kadar uzanıyor (altta boş duran uyarı satırı kalktı; uyarılar yalnızca varken altta küçük bir kutuda). Basılı tutunca gemi önce basılan noktaya gidip sonra imleci izlemeye başlıyordu (basılı tutma 0,25 sn ya da 12 piksel sonra başlıyordu); artık basıldığı andan imleci izliyor. Testler: 290.
- Hangarın Pet ve Dronlar sekmesinde yalnızca onların taşıyabildikleri takılıyor; taşıyamadıkları (roketatar, motor, ekstra; dronlarda modüller de) uyarısız yerinde kalıyor, önceden gemiye gidiyordu.
- Petin hareketi baştan yazıldı (2026-12-20, Prompt.md): gemiler gibi düz çizgide sabit hızla gidiyor, hızlanma, frenleme ve dönüşte yavaşlama yok. Pilotun 10 m arkasında, biraz solunda sabit bir yeri var; pilot uçarken ona paralel, aynı hızla gidip onunla aynı anda duruyor, geride kalınca kendi hızıyla yetişiyor. Savunma pilotun hedefine (yoksa pilota saldırana) pilotun yanından ateş ediyor, menzil dışındaysa menziline kadar yaklaşıyor; toplama pilotun çevresindeki seçilen kaynakları topluyor; kamikaze pilotun hedefine dalıyor. Testler: 287 (eski hareket kurallarının testleri yerine yenileri).
- Prompt.md (2026-12-20): Uzaydaki ızgara, gidilen noktanın işareti ve ona çizilen çizgi kaldırıldı (`MoveGuide` silindi). `MoveState`'e isteğe bağlı başlangıç hızı ve ivme eklendi (protokol 35): pet artık her rotada yumuşakça hızlanıp yavaşlıyor, keskin dönüşte hız kaybediyor. Petin pilotun arkasındaki yeri birkaç saniyede bir sağa sola, yakına uzağa kayıyor; pilot dururken pet çevresinde yavaşça süzülüyor; savaşta hedefin çevresinde birkaç saniyede bir menzil içinde başka bir yere geçiyor. Sunucuların panelden yeniden başlatılması gerekiyor.
- Konfigürasyonlar geri geldi (2026-12-21, dal `konfigurasyonlar`): 20 Aralık'ta kaldırılan iki konfigürasyon, o günden beri yapılan değişiklikler (sekmesiz hangar, kutuyla seçim, gemi hareketi, pet hareketi ve diğerleri) korunarak geri getirildi: `OwnedItem.Fits1/Fits2`, C tuşu, Gemi penceresindeki konfigürasyon numarası, `SwitchConfig` (5 sn'de bir), her konfigürasyonun kendi kalkanı (`ShipCarry` ile taşınıyor), hangarın Donanım sayfasında sağ üstte 1 ve 2 düğmeleri, öbür konfigürasyonda kullanılan eşyaların mor çerçevesi. Konfigürasyonsuz dönemde kaydedilen tek dizilim (`Fits`) yüklenirken iki konfigürasyona da kopyalanıyor (kayıtlı dizilim de). Protokol 36. Testler: 293.
- İşlem kaydı (2026-12-21): `credit_transactions` yalnızca krediyle ödenenleri yazıyordu; Eter'le alınan, yükseltilen ve satılan eşyalar, formasyonlar ve karakolda kazanılan Enerji hiç kayda geçmiyordu (eve dalının sildiği Eter eşyaları bu yüzden geri kurulamadı). Tablo `pilot_transactions` oldu (eski satırlar duruyor), Eter ve Enerji sütunları eklendi; satın alma, satış, yükseltme, görev ödülü, test bağışı ve yaratık ödülleri para birimine bakılmadan yazılıyor (`Payment`, `HangarResult.Spent`, `ZoneServer.Record`). Görev ödülleri artık `sale` değil `quest_reward`. Migration tabloyu siler-kurar yerine yeniden adlandırıyor (veritabanının kopyasında ileri ve geri denendi). Testler: 291.
- Prompt.md (2026-12-21, dal `konfigurasyonlar`): EH-1 hızı 5 m/s. Mağazanın bilgi panelinde fiyat ve eldeki adet yazmıyor (fiyat sağdaki toplamda). Gemiler harita kenarlarının 300 m dışına kadar gidebiliyor; dışarıdaki oyuncu her saniye gövdesinin %5'i kadar hasar alıyor (kalkan durdurmuyor, ölebiliyor), ekranda kırmızı uyarı çıkıyor, küçük haritada kenarda görünüyor. Denemeler kullanıcının ekranından uzak: `--background` (pencere ekranların dışında, odaksız), hangarın kutu seçimi imleci olaydan okuyor (ekransız denenebiliyor). Pilot dururken pet yerine varınca kıpırdamıyor (çevrede gezinmesi kaldırıldı); uçarken rotasını en fazla saniyede bir ayarlıyor (önce saniyede dört kez), yeri 8–15 sn'de bir kayıyor (önce 4–8). Testler: 295.
- Prompt.md (2026-12-21, dal `konfigurasyonlar`): Haritanın dışına gitmenin sınırı kalktı; hasar çıktıktan 3 sn sonra başlıyor. Pet, basılı tutarak yönlendirilen pilotu izlerken hâlâ saniyede ~5 kez rota değiştiriyordu (pilotun hep hemen önündeki hedefe göre frenleyip geride kalıyor, yetişirken her küçük değişimi izliyordu); artık uçuş yönünde 3 sn'lik yol ilerisini hedefliyor, yetişirken de en fazla saniyede bir rota alıyor (testte 16 sn'de 86 rotadan 19'a). Kullanıcının denemesi önceki değişikliklerden önce açılmış sunucularla yapılmıştı (20:17'de açılmış, değişiklikler 20:36'da). Testler: 295.
- Prompt.md (2026-12-21, dal `konfigurasyonlar`): Harita dışı artık radyasyon bölgesi; pete de hasar veriyor (3 sn sonra, her saniye %5). Pet yeniden: pilot kalkınca 1 sn bekleyip peşinden gidiyor, yetişene kadar kendi hızıyla, sonra pilotun hızıyla; rotasını saniyede bir düzeltiyor; artık pilotun arkasında bir yeri yok: her kalkışta pilotun 9–18 m çevresinde rastgele bir dinlenme noktası seçiyor, pilot durunca oraya gidip kalıyor. Testler: 296.
- Pet uçarken yine pilotun tam arkasında (10 m) duruyor; rastgele dinlenme noktası yalnızca pilot durunca seçiliyor (her duruşta yeni).
- Pet uçarken pilotun gideceği yere değil, gemisinin o anki konumuna ve yönüne göre rota alıyor.
- Pet uçarken her zaman geminin o anki konumuna doğru uçuyor (keskin dönüşte pilotun yeni yönüne kırmıyor); yönünü gemiden 3°'den fazla sapınca düzeltiyor (en fazla saniyede dört kez), düz giderken ~2 sn'de bir. Testler: 297.
- Pet uçarken yönünü yalnızca saniyede bir kez, geminin o anki konumuna doğru düzeltiyor; hızı o uzaklığı bir saniyede alacak kadar, böylece geminin bir saniye önceki yolundan geçiyor ve salınmıyor (uçarken ~1 sn'lik yol geride). Testler: 297.
- Envanter koruması (2026-12-21): `konfigurasyonlar` dalı `main`'e birleştirildi.
  - **Kayıt geçmişi:** yeni `hangar_history` tablosu. Bir kayıt pilotun sahip olduklarını değiştirince (gemi, eşya, seviye, dron, pet, formasyon, yetenek, takılı yerler) önceki hâli kopyalanır. Cephane, hammadde, kazanılan Eter/Enerji, seçimler ve ilerleme sayaçları kopya aldırmaz (`HangarJson.SameOwnership`). Saklananlar: son 20 kopya, 30 gün boyunca her günün sonuncusu ve yükleme kayıplarının kopyaları (90 gün, en fazla 20; `HangarHistoryRules`).
  - **Sürüm koruması:** her kayıtta `HangarState.SchemaVersion` damgası (şimdi 1). Daha yeni sürümün yazdığı kaydı açan sunucu pilotu oyuna almaz, kayda dokunmaz, oyuncuya nedenini yazar.
  - **Bilinmeyen veriyi atmama:** yüklemede tanınmayan alanlar ya da `Normalize`'ın attığı şeyler (eksilen gemi, eşya, seviye, dron, formasyon, pet, Eter…) varsa kaydın o hâli önce geçmişe kopyalanır ve sunucu kaydına uyarı yazılır.
  - **Geri yükleme:** paneldeki "Envanter Geçmişi" sekmesi (pilot adı → Kopyaları Göster; kopyayı seç → Seçileni Geri Yükle). API'nin geliştirme uçlarını (`/dev/hangar-history`, `/dev/hangar-restore`) kullanır; oyundaki pilota yapılmaz, değiştirilen hâli de geçmişe kopyalar.
  - Ayrı veritabanıyla uçtan uca denendi: bilinmeyen alan ve formasyon kopyalandı, sürüm 99 reddedildi (kayıt değişmedi), 43 kopyadan budama sonrası 33 kaldı, geri yükleme çalıştı. Kayıtlar ortalama ~0,9 KB, en büyüğü ~2,3 KB. Testler: 305.
- Yetenek sistemi, Adım 1: sadeleştirme (2026-12-22, dal `yetenek-sistemi`, plan `docs/YETENEK-SISTEMI.md`):
  - **Konfigürasyonlar kalktı:** her geminin dronları ve peti dahil tek dizilimi var. C tuşu, hangardaki 1/2 düğmeleri ve Gemi penceresindeki numara yok.
  - **Jeneratörler kalktı:** gövde, kalkan ve hız geminin kendi değeri (Çaylak 3000 kalkan, 38 m/s … Amiral 40.000 kalkan, 36 m/s). Kalkan bütün gemilerde vuruşun %80'ini alır. Gemi yükseltmesi kalkanı da artırır. Petin kalkanı seviyesinden gelir; dronlar yalnızca lazer taşır.
  - **Ekstralar ve ışınlayıcı kalktı:** yalnızca debug derlemedeki "Test: Işınla" kaldı.
  - **Baştan başlama:** kayıt biçimi 2; daha eski hangarlar ilk girişte başlangıç setine döner (Çaylak, 2 LZ-1, 10.000 Standart, 0 kredi; XP kalır). Eski hâl kayıt geçmişine "baştan başlama öncesi" olarak kopyalanır, bakılabilir ama geri yüklenmez.
  - Protokol 37. Ayrı veritabanıyla uçtan uca denendi: eski kayıt sıfırlandı ve kopyalandı, avlanma ve kayıt çalıştı, pencereler görüntülendi. Testler: 293.
- Yetenek sistemi, Adım 2: yeni haritalar (2026-12-22, dal `yetenek-sistemi`):
  - **42 harita:** fraksiyon başına 10 (üsler x-1 ve x-10), 6 ortak, 6 korsan; bağlantılar plandaki gibi. Kimlikler bölge × 100 + numara; eski haritalarda kalan pilotlar ana haritalarına döner.
  - **Harita başına boyut:** ortak haritalar 4000 × 2400 m. Yaratıklar 10 kademeye yayıldı.
  - **Madenler:** Demir, Bakır, Nikel (fraksiyon), Altın, Platin (ortak, en çok 4-2 ve 4-3); rastgele beliren Rodyumlu değerli alanlar. Bugünkü kristaller gibi toplanır, istasyonda satılır. Madenler küçük haritada nokta olarak görünür.
  - Yıldız Sistemi penceresi yeniden dizildi. Protokol 38, kayıt biçimi 3. Ayrı veritabanıyla denendi: atlama, 4-2'de maden toplama, pencereler, eski kimlikten dönüş; 982 varlıkla tick ~0,4 ms. Değerli alanlar yalnızca birim testiyle sınandı. Testler: 296.
- Yetenek sistemi, Adım 3: silah düzeni (2026-12-22, dal `yetenek-sistemi`):
  - **Silah slotları:** her gemide lazer ve roketatar aynı slotlara, istenen karışımda (Çaylak 3 … Amiral 13).
  - **Roketatarlar** birlikte dolar (en yavaşı kadar), saldırırken hepsi birden kendiliğinden atar. Elle atış yok, Space boş. Lazer cephanesi bitince roket varsa saldırı sürer.
  - **Kaldırılanlar:** çoklu roketatar, mayınlar, yavaşlatma ve bunların mağaza, hangar ve hızlı erişim bölümleri. Kayıtlarda kalanlar yüklemede düşer, önceki hâl kayıt geçmişine alınır (`load_loss`).
  - Protokol 39, kayıt biçimi 4. Ayrı veritabanıyla denendi (Amiral'de 8 roketatar, eski biçimde kayıt, pencereler). Testler: 294.
- Yetenek sistemi, Adım 4: deneyim ve kilitler (2026-12-22, dal `yetenek-sistemi`):
  - **Kullandıkça artan yetenekler:** 8 ana yetenek, 6 gemi ve 2 dron modeli; 5 seviye. Deneyim hasardan, emilen vuruştan, savaşta uçulan yoldan, kapılardan ve ganimetten gelir; kötüye kullanmaya karşı tavanlar sunucuda.
  - **Kilitler:** eşya, cephane, gemi, dron, pet modülü ve formasyonların hepsi yetenek ister (`Requirements`); sunucu denetler, mağaza ve hangar kilidi ve gerekeni gösterir. Aynı anda uçan dron sayısı Dron Kontrolü'ne bağlı.
  - **Kapalı hatlar:** roketatar, dron ve pet kapalı başlar (açılış kuralları sonra kararlaştırılacak); `--dev` sunucusunda açık.
  - **Yetenekler penceresi** baştan yapıldı; serbest deneyim (görev ödülü) buradan verilir. Eski yetenek puanları, isabet, verim ve mühendislik bonusları gitti (bonuslar Adım 6'da gelecek). Paralı yükseltme Adım 5'e kadar duruyor.
  - **Baştan başlama:** kayıt biçimi 5; bundan eski bütün hangarlar yeni başlangıç setiyle (Çaylak, 3 LZ-1, 10.000 Standart, 5.000 kredi) başlar, eski hâl geçmişe kopyalanır.
  - Protokol 40. Ayrı veritabanıyla denendi: avlanırken Lazer, Kalkan, Çaylak ve Ganimet Toplama seviye atladı, kapalı hatlar `--dev` olmadan kapalı göründü, pencereler görüntülendi. Oyun içinde elle denenmedi: serbest deneyim verme düğmeleri, kilitli eşyayı takmaya çalışma. Testler: 316.
- Yetenek sistemi, Adım 5: paralı yükseltme kalktı, model ustalığı geldi (2026-12-22, dal `yetenek-sistemi`):
  - **Kalkanlar:** Yükseltme penceresi (U) ve eşya, dron, pet, gemi yükseltmeleri. Eski seviyeler yüklemede düşer (kayıt biçimi 6, önceki hâl geçmişe kopyalanır); baştan başlama yok.
  - **Model ustalığı:** her lazer ve roketatar modelinin 0–5 ustalığı; kullandıkça artar, bütün kopyaları seviye başına %4 güçlendirir. Hangarda eşya kutusunda ve bilgi yazısında, mağazada bilgi panelinde görünür.
  - **Pet seviyesi** = 2 × Pet Kontrolü.
  - Protokol 41. Ayrı veritabanıyla denendi: avlanırken LZ-1 ustalığı 3'e çıktı, hangar ve mağaza görüntülendi. Testler: 318.
- Yetenek sistemi, Adım 6: seviye bonusları ve destek yetenekleri (2026-12-22, dal `yetenek-sistemi`):
  - **Bonuslar** (`SkillBonuses`, tek tablo): her seviye lazer ve roket hasarını, kalkanı, hızı, kapı beklemesini ya da kutulardaki hammaddeyi iyileştirir; gemi ve dron modeli yetenekleri kendi modellerini.
  - **Altı destek yeteneği:** Atış Kontrolü, Keskin Nişancı, Güdüm, Hızlı Dolum, Kalkan Yönetimi, Gövde Dayanımı. Ana yetenek 1 ya da 2 olunca açılır, hattın o yönü kullanıldıkça gelişir.
  - Yetenekler penceresinde her seviyenin ne verdiği ve şimdiki toplam yazar. Sunucu kaydındaki saatlik ölçümde öldürme, ölüm, hasar ve isabet de var.
  - Protokol 42, kayıt biçimi 7 (baştan başlama yok). Ayrı veritabanıyla denendi: avlanırken lazer ve savunma destek yetenekleri yükseldi; roketinkiler yalnızca testlerle denendi. Testler: 331.
- Yetenek sistemi, Adım 7: katalog genişledi (2026-12-22, dal `yetenek-sistemi`):
  - **Yeni modeller:** LZ-4, LZ-5, RA-3, RA-4 ve üç yuvalı Muhafız dronu (Nöbetçi 4 ve Dron Kontrolü 3; şimdilik büyük, mor Nöbetçi modeliyle çizilir). Lazer ve Roketatar'ın her seviyesi bir şey açar: LZ-2 artık Lazer 1, LZ-3 Lazer 2 ister.
  - **Değişen değerler:** EL-1 116–160 hasar (LZ-5'in üstünde kalsın diye), RA-2 2,7 sn dolum (2,4 sn artık RA-3).
  - Eşya renkleri kademeye göre beş renk, Eter eşyaları kehribar.
  - Protokol 43, kayıt biçimi 8. Ayrı veritabanıyla mağaza, hangar ve Muhafızlı dizilim görüntülendi. Testler: 333.
- Yetenek sistemi, Adım 8: madencilik (2026-12-22, dal `yetenek-sistemi`; yol haritasının son adımı):
  - **Asteroitler:** her maden ve kristal alanında, elle toplanan küçük parçaların yanında. Basınca gemi 40 m menzile girer, araçlar 4 sn'lik döngülerle kazar, birimler depoya gider; uzaklaşınca, depo dolunca ya da asteroit bitince durur. Aynı asteroidi birçok gemi birlikte kazabilir.
  - **Araçlar** silah yuvasına takılır: Maden Lazeri ML-1–4, Kristal Kesici KK-1–3 (öbür türde yarı verim). Mağazada Silahlar ▾ Maden araçları. Dron ve pet taşımaz.
  - **Yetenekler:** Madencilik (döngü hızı), Asteroit Kazısı ve Kristal Kesimi (verim), araçların model ustalığı. Hat kapalı başlar (`SkillLine.Mining`), `--dev` sunucusunda açıktır.
  - **Gemiler** (adlar taslak): Köstebek, Katır, Mamut; az silah, büyük depo. Kendi modelleri yok.
  - Gaz toplama ertelendi. Protokol 44, kayıt biçimi 9. Ayrı veritabanıyla kazma, mağaza, hangar ve yetenekler denendi. Testler: 339.
- Yetenek sistemi: baştan sona gözden geçirme (2026-12-22, dal `yetenek-sistemi`). Bulunup düzeltilenler:
  - **Madencilik:** asteroidin yanından geçerken basınca gemi durmuyor, menzilden çıkıp kazmayı sessizce bırakıyordu; artık olduğu yerde durup kazıyor.
  - **Atlarken yükselen yetenek:** Navigasyon kapıda seviye atlayınca "Ustalaşma" görevi ilerlemiyordu.
  - **Dron lazerleri:** boş yer ararken artık önce uçan dronlar dolar; eskiden lazer hangarda bekleyen drona gidebiliyordu.
  - **Oyuncuyla savaş:** alınan vuruşların saatlik deneyim sınırı verilen hasarınkinden ayrıldı; eskiden biri öbürünü tüketiyordu.
  - **Serbest deneyim:** Yetenekler penceresi açıkken deneyim gelince "Ver" düğmesi kapalı kalıyordu.
  - **Kayıt geçmişi:** petin deposu değiştikçe gereksiz kopya alınıyordu (dalın öncesinden kalma).
  - **Hız:** roketatar listesi her tick yeniden kurulmuyor, maden araçlarına yalnızca döngü başında ve sonunda bakılıyor.
  - Eskimiş görev yazısı ve kod yorumları düzeltildi. Ayrı veritabanıyla 60 yük botu, avlanan, kazan ve kapıdan atlayan istemcilerle denendi. Testler: 344.
- Madenler yalnızca araçla, yaratıklar 10 sn sonra bırakır (2026-12-22, dal `yetenek-sistemi`).
  - **Madenler:** küçük, büyük bütün madenler ve kristaller yalnızca maden araçlarıyla kazılır; üstüne gidip beklemek yalnızca yaratıkların bıraktığı kutularda kaldı. Petin Toplama modülü de artık maden toplamaz ("Kristaller" grubu kalktı).
  - **Yaratıklar:** son 10 sn'de ne biz (ya da petimiz) ona ne o bize ateş edebildiyse peşimizi bırakıp evine döner; ateş edebildikçe sürdürür, yeniden saldırırsak yeniden döner.
  - Paketler ve kayıt biçimi değişmedi. Testler: 343.
- Roketle saldırı, madenlerin yeni görünüşü, fikirler dosyası (2026-12-22, dal `yetenek-sistemi`).
  - **Roketle saldırı:** roket slotu artık yalnızca roketi seçmiyor, hedefe onunla saldırıyor; lazer gerekmiyor, yeniden basınca duruyor. Otomasyon anahtarı yalnızca roketlerin lazer saldırısına kendiliğinden katılıp katılmayacağını belirler.
  - **Salvo:** art arda çıkan roketlerin her biri geminin o anki yerinden çıkıyor (sunucuda ve ekranda); eskiden hepsi ilk roketin yerinden çıkıyordu.
  - **Madenler:** eski kristal görünüşü kalktı. Küçük büyük bütün madenler taş öbekleri; metaller damar ve külçe, kristaller taş aralarından çıkan kümeler olarak görünüyor.
  - **Fikirler:** sonraya bırakılan fikirler ve karar bekleyen konular `docs/FIKIRLER.md`'de toplandı.
  - Protokol 45. Ayrı veritabanıyla yalnızca roketle avlanma ve iki haritada kazma denendi. Testler: 347.
- Madene ateş etme, madencilik gemilerinin üstünlüğü, sadeleşen yetenekler (2026-12-22, dal `yetenek-sistemi`).
  - **Kazma savaş gibi:** maden bir yaratık gibi hedef alınıyor (ilk basış), ikinci basış ya da Ctrl maden araçlarını ateşliyor. Gemi artık kendiliğinden yaklaşmıyor; kazarken burnu madene dönük. Aynı anda ya maden ya gemi hedef alınır. Madenin altındaki miktar yazısı kalktı.
  - **Miktarlar:** küçük madenler 15–150, asteroitler 250–2500 birim; araçların verimi 4 katı. Birim fiyatları ve birim başına deneyim 5'te birine indi ki kazanç patlamasın; kristallerin Enerji değeri değişmedi.
  - **Depolar ve gemiler:** savaş gemilerinin deposu 500–2400, madencilik gemilerininki 8000–50.000. Maden araçları madencilik gemilerinde 3,5 kat verimli.
  - **Yetenekler:** Motor ve Navigasyon kaldırıldı; eski kayıtlardaki deneyimleri silinir.
  - **Arayüz:** hangarda geminin deposu, avantajları ve yeteneklerden gelen güçlendirmeler; showroom paneli küçük bir düğmeyle gizlenir.
  - Protokol 46. Ayrı veritabanıyla kazma, hangar ve yetenek penceresi denendi. Testler: 345.
- Maden ışını ve hızlı erişim (2026-12-22, dal `yetenek-sistemi`): ışın artık madenin üstünde gezinmiyor, her döngüde rastgele başka bir noktaya odaklanıyor. Hızlı erişim çubuğuna "Maden silahları" sekmesi geldi; slotu hedefteki madeni kazmaya başlar, yeniden basınca durdurur.
- Ölünce kayıp ve test deneyimini geri alma (2026-12-23, dal `yetenek-sistemi`):
  - **Ölüm:** gemisi yok olan pilot bütün gemilerini ve bütün eşyalarını (lazer, roketatar, maden aracı; dronlardaki, petteki ve envanterdekiler dahil) o anda kaybeder, 3 LZ-1'li yeni bir Çaylak'la doğar. Krediler, Eter, dronlar, pet ve modülleri, formasyonlar, cephane, hammaddeler, yetenekler ve görevler kalır. Kaybedilenler `pilot_transactions`'a (`fleet_lost`), önceki hangar kayıt geçmişine yazılır.
  - **Test:** Yetenekler penceresinde verilen deneyim tek yetenekten ya da hepsinden serbest deneyime geri alınır, serbest deneyim de silinebilir.
- EVE gibi ölüm, sigorta ve yeniden alma (2026-12-23, dal `yetenek-sistemi`): yukarıdaki "her şeyi kaybetme"nin yerine geçti.
  - **Kayıp:** uçulan gemi, üstündeki her şey, uçan dronlar, pet ve depolardaki hammaddeler gider; hangardakiler güvendedir. Yedek gemi hazırsa pilot onunla, değilse Çaylak'la doğar.
  - **Denge:** bedava sigorta kaybın ilk 100.000 kredisinin %80'ini, kalanının %50'sini öder. Kalanı kazanmak ideal avla: Mızrak ~2, Kale ~3, Şahin ~5, Titan ~8, Amiral ~4 dakika (`ShipLossTests`; madencilik gemileri hesaba katılmadı).
  - **Yeniden Al:** son 3 kayıp hangarda listelenir; tek düğme gemiyi, silahları, dronları ve peti alıp eski yerlerine takar. Gemi ayrıntısında kaybedilirse ne gideceği ve sigortanın ne ödeyeceği yazar.
  - Protokol 47, kayıt sürümü 10.

### Takılma: açık pencereler savaşta baştan kuruluyordu (2026-12-23)
- Neden: hangar, mağaza ve yetenek pencereleri `PlayerHangar.Changed` geldikçe (her atış, her ödül, saniyede bir deneyim) bütün hücrelerini silip baştan kuruyordu. Pencere açıkken bu her seferinde 15–24 ms sürüyor, 144 Hz'de 2–3 kare kaybettiriyordu.
- Çözüm: `PlayerHangar.Version` (sahip olunanlar ve seviyeler); pencereler yalnızca o değişince baştan kurulur, yoksa değişen yazılar yenilenir. Seyir defteri açıkken yalnızca yeni satırı ekler ve dosyasını 2 sn yerine 30 sn'de bir yazar.
- Ölçüm (aynı deneme, beş pencere açık, savaş): betiklerin en uzun karesi 24,2 ms → 2,3 ms. Pencereler kapalıyken düzenli bir takılma ölçülmedi (uçuş, savaş, madencilik, editör hata ayıklayıcısına bağlı).
- Araç: `--frame-probe` (`Core/Dev/FrameProbe`), `--pointer-test` için `--hold`.

### Aynı gemiden birden fazla, dron ve pet gemi başına (2026-12-23)
- Aynı modelden istenen kadar gemi alınır; her biri kendi dizilimiyle ayrı durur ("Mızrak", "Mızrak 2").
- Yeni gemi dronsuz ve petsiz gelir. Dronlar ve pet hangara alınır, üs istasyonunda istenen gemiye eklenir ya da kaldırılır; aynı dron ve pet birden çok gemiye eklenebilir. Eski kayıtlarda bütün dronlar ve pet her gemiye ekli kalır.
- Ölünce pet ancak kaybedilen gemiye ekliyse gider. En çok 50 dron (gemi başına 10), 100 gemi.
- Protokol 48, kayıt sürümü 11. Testler: 365.

### Silahları tek tek ve gruplayarak ateşleme (2026-12-23)
- Hızlı erişim çubuğunda "Silahlar" sekmesi: gemideki her silah yan yana, başta kurulan gruplar. Her biri 1–0 ve F1–F10 slotlarına konur; basınca yalnızca o silah ya da grup açılır, yeniden basınca durur.
- Grup kurma: "Grup Kur" ile silahlar seçilir ya da bir silah öbürünün üstüne bırakılır; "Lazerler", "Roketler", "Hepsi" tek basışta kurar.
- Tek tek ateşlenen roketatarlar ayrı ayrı dolar. Dronların lazerleri birlikte tek silahtır.
- Protokol 49. Ayrı veritabanıyla gerçek istemcide grup kurma, slota sürükleme ve ateşleme denendi; maden araçlarının tek tek açılması yalnızca testlerle denendi. Testler: 373.

### Gelir simülasyonu (2026-12-24)
- `tools/SpaceMMO.EconomySim`: savaşarak ve kazarak bir saatte ne kazanıldığını sunucunun gerçek haritalarında ölçer. Sonuç ve öneriler `docs/GELIR-RAPORU.md`: savaş çoğu aşamada 2–5 kat önde. Değerler değiştirilmedi.

### Yetenek sistemi `main`'de (2026-12-24)
- `yetenek-sistemi` dalı `main`'e birleştirildi (çatışmasız, ileri sarma). Yeni işler güncel `main`'den açılan dallarda ilerler. Testler: 373.

### Üretimin temeli: istasyon deposu ve rafineri (2026-12-24, dal `claude/project-thread-84th8p`)
- Üretim penceresi (U): üs istasyonunda hammadde gemiden sınırsız depoya konur ve geri alınır; rafineri depodaki hammaddeyi altı parçadan birine çevirir (%30 kayıp). Depo iki üste ortaktır, gemi kaybedilince güvendedir.
- Parçalar henüz bir işe yaramaz: planlar ve işler sonraki adımda gelir.
- Protokol 50, kayıt sürümü 12. Testler: 380. Ayrı veritabanıyla gerçek istemcide depoya koyma, geri alma ve rafine etme denendi.

### Güç ve CPU: `eve-fitting`'in uyarlanması (2026-12-24, dal `claude/project-thread-rbvohj`)
- `eve-fitting`'deki (21 Aralık) EVE tarzı donanım güncel `main`'e taşındı: her geminin gücü ve CPU'su, her silahın güç ve CPU ihtiyacı var. Silahlar takılma sırasıyla açılır; sığmayan takılı kalır ama "KAPALI"dır, başka bir silah çıkarılınca açılır.
- O daldan alınmayanlar: üç gemiye inme, dron ve petin kaldırılması, gemi başına tek roketatar türü. `main`'deki dokuz gemi, dronlar, pet, yetenekler ve üretim aynen duruyor. Dronlar ve pet kendi gücüyle çalışır.
- Hangarda güç ve CPU çubukları ve kapalı silah işareti, Gemi penceresinde güç ve CPU, mağazada gemilerin verdiği ve silahların istediği değerler. Kapalı silah hızlı erişimde soluktur, basınca nedeni yazar.
- Eski kayıtlarda takılı silahlar en güçlüden başlayarak sıraya girer. Gelir simülasyonunun sonucu eskisiyle birebir aynı: standart dizilimler gemilerin gücüne sığıyor.
- Protokol 51, kayıt sürümü 13. Testler: 399. Ayrı veritabanıyla gerçek istemcide hangar, mağaza, Gemi penceresi ve hızlı erişim görüntülendi; elle takıp çıkarma ve savaş yalnızca testlerle denendi. Değerler dengelenecek.

### Temel üretim: planlar, işler ve Üretim yeteneği (2026-12-24, dal `claude/project-thread-84th8p`)
- Üretim penceresine (U) iki sekme geldi. Üret: 34 üründen (silah, maden aracı, cephane, gemi, dron, pet) biri seçilir, planı satın alınır, parçaları hazırsa iş başlatılır. İşler: süren iş, kalan süresi, teslim alma ve iptal.
- İşler gerçek saatle sürer, oyundan çıkınca da devam eder. Şimdilik aynı anda bir iş yapılır.
- Yeni Üretim yeteneği teslim alınan işlerle gelişir: üst modellerin üretimini açar, süreyi seviye başına %4 kısaltır.
- Panel sunucularında işler 60 kat hızlıdır. Mağaza değişmedi.
- Protokol 52, kayıt sürümü 14. Testler: 413. Ayrı veritabanıyla gerçek istemcide plan alma, rafine etme, iş başlatma, çevrimdışıyken sürme, teslim alma ve iptal denendi. Değerler dengelenecek.

### Plan geliştirme: araştırma, kopya planlar, destek yetenekleri ve sökme (2026-12-24, dal `claude/project-thread-84th8p`)
- Üretim penceresine (U) iki sekme daha geldi. Planlar: özgün planın malzemesi ve süresi 10'ar seviye araştırılır (en çok %10 az parça, %20 kısa süre), plan kopyalanır. Sökme: takılı olmayan eşya, parçalarının yarısını geri verir.
- Kopya plan 1–10 üretimliktir ve biter. Boss, uber ve korsanların kutularından da düşer (mavi parlayan kutu). Üret sekmesinde hangi planın kullanılacağı seçilir.
- Üç destek yeteneği: Rafine (verim %70'ten %90'a), Seri Üretim (aynı anda 6 üretime kadar), Araştırma (araştırma ve kopyalama %25'e kadar kısa).
- Araştırma ve kopyalama üretimden ayrı tek bir yer tutar, böylece uzun araştırma üretimi durdurmaz.
- Protokol 53, kayıt sürümü 15. Testler: 430. Ayrı veritabanıyla gerçek istemcide araştırma, kopyalama, kopyayla üretim, sökme, kopya silme ve ganimetten kopya bulma denendi (bulma, düşme şansı geçici olarak yükseltilerek). Değerler dengelenecek.

### Yıldız sistemleri, 1. adım: gezegenler (2026-12-24, dal `claude/project-thread-amyneh`)
- 42 harita sekiz yıldız sisteminin gezegenleri oldu (`StarSystemCatalog`). Üsler en iç yörüngede, sistemden çıkış yalnızca en dış gezegenden: x-5 ↔ x-6, x-6 ↔ 4-1, 4-1 ↔ 5-1.
- x-5 ↔ 4-1, x-9 ↔ 4-4 ve x-2 ↔ x-4 kapıları kalktı; x-4 artık x-3 ve x-5'e bağlı. Korsanlara 4-1'den girilir, 5-5 ve 5-6'dan 5-1'e dönülür. 4-1'de ölen x-10'da doğar.
- Yıldız Sistemi penceresi (Y) galaksiyi çiziyor: bulunulan sistemle açılır, sisteme basınca yaklaşır. Sistemler arası kapıların üstünde sistemin adı da yazar.
- Arkadaş, klan ve grup listesinde 3-x, 4-x ve 5-x haritalarının adı artık görünüyor (kimlik tek bayt gönderiliyordu).
- Protokol 54, kayıt sürümü aynı. Testler: 434. Ayrı veritabanı ve iki sunucuyla gerçek istemcide pencere, test ışınlanması, kapılardan geçiş ve 3-6 → 4-1 sunucu geçişi denendi. Gelir simülasyonu uydulardan sonra yeniden çalıştırılacak.

### Yıldız sistemleri, 2. adım: uydular (2026-12-24, dal `claude/project-thread-amyneh`)
- 42 uydu haritası: sayıları gezegen başına rastgele (0–3), işleri maden (korsanlarda kristal) ya da av. Kapıları gezegenlerindedir, tek kapıları geri döner.
- Yıldız Sistemi penceresinde uydular gezegenlerinin çevresinde; kapıların üstünde türleri yazar. x-4'teki iki kat maden alanı maden uydularına geçti.
- Protokol 55, kayıt sürümü aynı. Testler: 436. Gerçek istemcide pencere (sekiz sistem) ve 5-2'nin iki uydusuyla gezegeni arasında gidip gelme denendi.
- Yük: bütün haritalar tek süreçte, neredeyse boşken (Release) tick 0,52 ms'den 0,77 ms'ye çıktı (sınır 50 ms); boş haritaları seyrek işlemeye gerek yok. Gelir yeniden ölçüldü (`docs/GELIR-RAPORU.md`).

### Silah grupları sağ tıkla, yaratıkların kovalaması (2026-12-24)
- Silah grupları artık silahlara, gruplara ya da Silahlar sekmesindeki boş yere sağ tıklayınca açılan menüden kurulur, değiştirilir (silah ekle/çıkar) ve dağıtılır; sekmenin üstündeki düğmeler kalktı. Çubuktaki silah slotunun boşaltılması da bu menüde.
- Yaratıklar hedeflerini gördükleri sürece (150 m, ekranın en uzak köşesi kadar) haritanın her yerine kovalar. Eskiden doğdukları alanın 250 m dışında ya da 10 sn ateş edilmeyince bırakıyorlardı. Kapı ve istasyon korumaları aynı.
- Protokol ve kayıt sürümü aynı. Testler: 437. Menü gerçek istemcide denendi.

### Küçük dönüşlerde gemi yatmıyor (2026-12-24)
- Yatma artık dönülen açıya da bağlı: yaklaşık 30 dereceye kadar düz, 90 derecede eskisi gibi (`ShipView`). Açı açı hesaplandı, oyunda gözle denenmedi.
- Geri alındı (2026-12-27): gemi yeniden küçük dönüşlerde de yatıyor; yatma yalnızca dönüş hızına bağlı.

### Yıldız haritası EVE gibi yakınlaşıyor (2026-12-26, `main`'e birleştirildi)
- Yıldız Sistemi penceresinde (Y) uzaklaştıkça gezegenler, uydular, yörüngeler ve sistem içi bağlantılar yavaşça kaybolur; yalnızca yıldız noktaları, adları ve aralarındaki bağlantılar kalır. Yaklaşınca geri gelirler.
- Yakınlaşma yumuşadı (tekerlek ve düğmeler). Uzaktan yıldızın üstüne gelince sistemin bilgisi yazar, basınca o sisteme uçulur.
- Sistem görünümü EVE'ninki gibi yeniden çizildi: yalnızca odaktaki sistem, eğik açıyla, gerçekçi AU uzaklıklarındaki yörüngelerle (Aurelia: 1, 1,52, 5,2, 9,58, 19,2 AU; sol altta ölçek). Gezegenler uzaktan parlak nokta, yaklaşınca aydınlanan küre; uydular gezegene yaklaşınca belirir. Gezegene basınca yaklaşır, "Sistem" düğmesi bütün sisteme döner.
- Bütün sistemler gerçek ölçekte (2026-12-25): 8 yıldızın, 42 gezegenin ve 42 uydunun çapları ile uyduların uzaklıkları gerçekçi değerler aldı (`StarSystemBodies`; 1-1 Dünya, 1-1-1 Ay kadar) ve hepsi tek ölçekte çiziliyor. Yakınlaştırma sınırı küreye kadar uzadı ve gök cisimlerine yöneliyor; uydulara ve yıldıza da uçuluyor. 4-3 (çöl) ve 4-4 (gaz devi) uzaydaki görünüş planıyla aynı türe alındı.
- Yalnızca istemci değişti. Testler: 437. Pencere tek başına, sunucusuz bir deneme sahnesinde sahte fare olaylarıyla denendi; birleştirmeden sonra çalışan oyunda da bakıldı (sistem, gezegen ve galaksi görünümü, test ışınlanması).

### Arayüz EVE tarzında (2026-12-25, `main`'e birleştirildi)
- Bütün pencereler, giriş ekranı, menüler, onay kutuları, pencere çubuğu ve hızlı erişim çubuğu EVE Online'daki gibi sade ve ince: siyaha yakın köşeli pencereler, çerçeve yerine hafif dolgular, altı çizili sekmeler, ince kaydırma ve ilerleme çubukları, tek vurgu rengi (turkuaz), dar ve teknik bir yazı tipi (Saira Semi Condensed).
- Son kullanılan pencerenin üst kenarı turkuaz çizgili. İşlevler, kısayollar ve pencerelerin yeri aynı. Yıldız Sistemi penceresinin yalnızca çerçevesi değişti, haritası değil.
- Protokol ve kayıt sürümü aynı. Testler: 437. Gerçek istemcide pencereler tek tek görüntülendi; Seyir Defteri, davet kutusu ve formasyon editörüne ayrıca bakılmadı.

### Hangarda dron ve pet sekmeleri (2026-12-25, `main`'e birleştirildi)
- Donanım sayfasında Dronlar sekmesi yalnızca gemiye ekli dron, Pet sekmesi yalnızca gemiye ekli pet varken görünür; dronlar ve pet orada düzenlenir.
- Gemide dron ya da pet yoksa eldekiler Gemi sekmesinde, silahların altından eklenir; ilki eklenince kendi sekmesi açılır, sonuncusu kaldırılınca Gemi sekmesine dönülür.
- Protokol ve kayıt sürümü aynı. Testler: 437. Ekleme ve kaldırma gerçek istemcide denendi.

### Ayrı hangar pencereleri, sınırsız dron ve pet, sürükleyerek gruplama, sade arayüz (2026-12-25, dal `hangar-pencereleri`)
- Hangar üç pencereye ayrıldı, sekmeler kalktı: Hangar (H, gemi seçme), Ekipman (E, seçilen geminin silahları, dronları ve peti tek sayfada), Envanter (R). Eşya, dron, pet ve modüller Envanter'den Ekipman'a sürüklenir.
- Dron, pet ve pet modülü istenen sayıda alınır. Çaylak, Mızrak ve Köstebek dron ve pet taşımaz; eski kayıtlarda onlara ekli olanlar hangara iner.
- Hızlı erişimde gemideki her silah kendiliğinden bir slot alır; bir silahı öbürünün üstüne bırakmak gruplar, gruba sağ tık ▸ "Grubu boz" dağıtır. Dizilim gemi başına saklanır. Eski gruplar taşınmadı.
- Bütün pencereler gri ve sade: mavi çerçeveler kalktı, iç çerçeveler azaldı, sekmeler altı çizili yazı oldu.
- Protokol 56, kayıt sürümü 16. Testler: 445. Ayrı veritabanıyla gerçek istemcide takma, çıkarma, gruplama, grupla ateş, gemi kaybı ve yeniden alma denendi; bütün pencereler görüntülendi. Gelir yeniden ölçüldü (`docs/GELIR-RAPORU.md`).

### Üç hangar penceresi EVE görünüşüyle (2026-12-26, `main`'de birleştirildi)
- `hangar-pencereleri` `main`'e birleştirildi: işleyiş ondan (üç pencere, istenen sayıda dron ve pet, sürükleyerek gruplama), görünüş EVE tarzından (turkuaz vurgu, yazı tipi, ikonlar, kesik köşeli düğmeler). Gri görünüş ve hangarın dron ve pet sekmeleri kalktı.
- Protokol 56, kayıt sürümü 16. Testler: 445. Ayrı veritabanıyla gerçek istemcide Hangar, Ekipman, Envanter, Mağaza, Pet, Hammaddeler, Üretim, Yetenekler ve hızlı erişim çubuğu görüntülendi; sürükleme birleştirmeden sonra elle denenmedi.
- Silahlar hızlı erişim çubuğunda yalnızca çubuk genişletilmişken (palet açıkken) sürüklenip gruplanır, öbür slotlar gibi.
- Çözüm dosyası `SpaceMMO.slnx` oldu (`SpaceMMO.sln` kalktı); sunucular ve `SpaceMMO.Servers.slnf` onu kullanır.

### Ekipman penceresinde Gemi, Dronlar ve Pet sekmeleri (2026-12-26)
- Birleştirmede kalkan sekmeler geri geldi, bu kez Ekipman penceresinde; Hangar, Ekipman ve Envanter ayrı pencereler olarak kaldı. Dronlar ve Pet sekmesi yalnızca gemide dron ya da pet varken görünür.
- Takılan eşya önce açık sekmenin gösterdiğine gider; sürüklerken bir sekmenin üstünde beklemek onu açar.
- Protokol ve kayıt sürümü aynı. Testler: 446. Takma, sürükleme, ilk dronu ve peti ekleme ve kaldırma ayrı veritabanıyla gerçek istemcide denendi.

### Otomatik roket kalktı, katlanır bölümler, boş sekmeler gizli (2026-12-26)
- Roketler artık lazer saldırısına kendiliğinden katılmıyor; yalnızca roket ya da silah slotuyla atılır. Hızlı erişimdeki Otomasyon sekmesi ve ayarı kaldırıldı.
- Ekipman penceresinde Silahlar, Dronlar ve Pet bölümleri başlığına basınca katlanır.
- Hızlı erişim paletinde bir sekme yalnızca karşılığı varsa görünür (ör. maden aracı takılı değilse Maden sekmesi yok).
- Protokol 57, kayıt sürümü aynı (16). Testler: 446. Ayrı veritabanıyla gerçek istemcide sekmeler ve katlama denendi.

### Sistem içi warp ve portallar (2026-12-26)
- Sistem içindeki bütün kapılar kalktı. Her gezegende ve uyduda iki korumalı warp kulesi var; J menüsünden sistemdeki başka her yere warp yapılır. Hazırlık güvenli bölgede 2 sn, açıkta 6 sn; bitince gemi hemen hedeftedir.
- Dış gezegenlerin ortasında tek, korumalı portal var; gidilen gezegenler J menüsünün en üstünde durur, 3 sn hazırlıkla geçilir. Korsanların tek yönlü yolu kalktı.
- Kullanıcı ilk hâlini deneyince değişenler: yolculuk görüntüsü ve J J kısayolu kalktı, bulunulan haritaya warp yok, açıkta alınan her hasar warp'ı bozar, hazırlıkta hedef değişince süre baştan başlar, portalda da hazırlık var (5 sn'lik portal bekleme süresinin yerine).
- J ve rakam o sıradaki gezegene götürür. Yıldız Sistemi penceresinden de warp yapılır.
- İkinci denemeden sonra: küçük haritada kule ve portal yazıları kalktı, J panelleri sabit genişlikte, üs ve portal ikonla gösteriliyor, dalgalar varışta tersine oynuyor.
- Protokol 60, kayıt sürümü aynı (16). Testler: 460. Ayrı veritabanı ve iki sunucuyla gerçek istemcide menüler, hedef değiştirme, hasarla bozulma (radyasyonla), portal hazırlığı ve sunucu değiştirerek geçiş denendi. Gelir yeniden ölçüldü.

### Kama, Girdap ve EL-1 modelleri (2026-12-26, `main`'e birleştirildi)
- Projeye üç gemi modeli (Kama: 10 silah yuvası üstte; Kama Alt: 10 yuva kanatların altında; Girdap: dönen parçalı) ve EL-1 lazerinin modeli eklendi.
- Showroom artık projedeki bu modelleri de gösterir (yerel klasör olmasa da açılır): PageUp/PageDown ile Kamalar 10 EL-1'le ya da silahsız, Girdap dönen parçalarıyla denenir. Hiçbiri henüz bir gemi tipine bağlı değil; oyuncunun taktığı silaha göre gösterme yok.
- Protokol ve kayıt sürümü aynı. Testler: 460. Gerçek istemcide Kama (silahlı ve silahsız), silahlı Kama Alt ve Girdap görüntülendi; ekran kartlı bilgisayarda FPS ölçülmedi.
- Lazer atışları modelde görünen silahların namlu uçlarından çıkar: silah başına ince bir ışın, tek hasar sayısı. Gerçek istemcide iki Kama ile avlanırken görüntülendi.

### Yıldızlardan sisteme geçiş (2026-12-26, `main`'e birleştirildi)
- Yıldız haritasında yıldızların arası sistemlerin boyuna göre 20 kat açıldı; sistemlerin boyu ve uzaktan bakınca haritanın görünüşü aynı. Sistem artık yaklaşana kadar parlak bir nokta, sonra küçükten başlayarak belirir: önce dıştaki gezegenler, sonra içtekiler, en son adları.
- Yıldız haritasındaki yıldız noktaları yarı boya indi (`StarDot`); sistemin içindeki yıldızın boyu aynı.
- Tekerlek yıldızlar arasında imlece en yakın yıldıza gider; uzaklaşınca sistem yıldız haritasındaki yerine döner. Yıldıza basınca olan uçuş yavaş başlar.
- Yalnızca istemci değişti. Pencere sunucusuz bir deneme sahnesinde sahte fare olaylarıyla denendi.

### "Sunucu" editörün üst menüsünde (2026-12-26)
- Alttaki "Sunucu" sekmesi üste, 2D, Script ve Asset Store'un yanına taşındı: solda bölümlere ayrılmış araçlar, sağda kayıt.
- Sadeleşti: Başlat ve Durdur tek düğme; istemcileri, yük botlarını ve her şeyi kapatan üç düğmenin yerine "Oyuncuları Kapat". "Gezgin", "Pencereli" ve "F5'te sunucuları başlat" kutusu kaldırıldı (F5 hep başlatır; gezen oyuncu komut satırında `--autopilot=jump` ile duruyor).
- Projenin geçici bir kopyasında gerçek editörde açılışı, görünüşü ve kapanışı denendi; sunucu başlatma düğmesi orada denenmedi.

### "Sunucu" ekranı düzenlendi ve uzun kullanıma uyarlandı (2026-12-26)
- Üstte her zaman görünen durum ve Başlat/Durdur, Yeniden Başlat; altında Sunucular, Oyuncular, Araçlar, Envanter Geçmişi sekmeleri; en altta kayıt.
- Sunucuların açık kaldığı süre, oyuncu sayısı, adım süresi, işlemci ve belleği tabloda; oyuncular tek tek kapatılabilir; envanter kopyası listeden seçilip onayla geri yüklenir.
- Kayıt süzülür (kaynak, uyarı ve hatalar, arama), 10 sn'lik ölçümler gizli, en çok ~5.000 satır tutulur, yukarı kaydırılınca okunan yer kaymaz. Eski oturumların kaydı artık gösterilmez.
- Durdurma ve yeniden başlatma editörü bekletmez (F5 bekletir). Kendiliğinden kapanan sunucu bildirilir. Ekran gizliyken 2 sn'de bir yenilenir.
- Düzelen hatalar: editör kapanınca sunucular ve test oyuncuları açık kalıyordu; iki yük botu grubu aynı kayıt dosyasına yazıp satırları bozuyordu.
- Ayrı veritabanı ve portlarla, projenin geçici bir kopyasında gerçek editörde denendi (40.000 satır, çalışırken yeniden derleme, sunucu çökmesi, geri yükleme, editörü kapatma).

### Gemi ve istasyon envanteri, 1. adım (2026-12-26)
- Her silah, dron, pet, modül ve hammadde tek yerdedir: bir istasyonda, bir geminin deposunda ya da bir gemide takılı. Yalnızca bulunulan istasyondaki ve uçulan gemideki şeyler kullanılır, takılır, satılır, sökülür; başka istasyona gemiyle taşınır. Uçulmayan gemiler bırakıldıkları istasyonda, depolarıyla durur.
- Pencereler: Envanter (R; yerlerin listesi, arama, filtre, sürükleyerek taşıma, ayrı pencerede açma), Ekipman (E; solda envanter, ortada gemi, sağda değerler), yeni Varlıklar (A; her istasyonda ne var, arama, haritada gösterme). Hangar yalnızca buradaki gemileri gösterir. Hammaddeler (K) penceresi ve Üretim'in Depo sekmesi kalktı, işleri Envanter'e geçti.
- Eski kayıtlar ilk girişte kendiliğinden taşınır, eşya silinmez; ortak takılı eşyalar tek gemide kalır, bir pencere bunu anlatır.
- Ölünce doğulan istasyonda duran en pahalı silahlı gemiyle çıkılır, orada yoksa Çaylak verilir.
- Protokol 61, kayıt sürümü 17. Testler: 472. Ayrı veritabanıyla gerçek istemcide eski bir kaydın açılması, takma, çıkarma, taşıma, gemi değiştirme, öbür üsse geçince eşyaların geride kalması ve gemi kaybı denendi.

### Cephane depoda, enkaz ve sigorta: envanterin 2. adımı (2026-12-26)
- Gemi yalnızca kendi deposundaki cephaneyi atar (1.000 mermi ya da 100 roket 1 birim yer tutar). İstasyona gelince oradaki cephaneden kendiliğinden tamamlanır; miktar Ekipman'ın yeni "Cephane" bölümünden ayarlanır. Cephane yalnızca istasyonda alınır ve oranın envanterine gelir; hızlı satın alma geminin deposuna koyar.
- Yok olan geminin üstündekilerin ve deposundakilerin her biri yarı olasılıkla enkazda kalır; enkaz 10 dakika durur, ilk alanındır. Sigorta yalnızca geminin kendisini öder, "Yeniden Al" mağaza fiyatıyla alır.
- Hangar'da bedava "Çaylak Al". Bedava verilen LZ-1'ler satılmaz, sökülmez, enkaza düşmez.
- Kaybı geri kazanma süresi (ideal avla, enkaz alınınca / alınmayınca): Mızrak 4 / 7, Kale 3 / 6, Şahin 5 / 11, Titan 8 / 16, Amiral 4 / 7 dakika. Gelir simülasyonu uyarlandı ama yeniden çalıştırılmadı (3. adımda).
- Protokol 62, kayıt sürümü 18. Testler: 485. Ayrı veritabanıyla iki gerçek istemcide eski bir kaydın açılması, cephane taşıma, doldurma ayarı, istasyona dönünce doldurma, hızlı satın alma, gemi kaybı, enkazı başka pilotun alması, Yeniden Al ve Çaylak Al denendi.

### Adlı dizilimler, deneme modu ve üslere bağlı üretim: envanterin 3. adımı (2026-12-27)
- Parça, plan ve üretim işleri artık bulundukları üssün. Başka üste kullanmak için parça ve plan gemiyle taşınır (1'er birim), iş başladığı üste teslim alınır. Özgün plan üste alınır; düşen kopyalar geminin deposuna girer. Gemi kaybedilirse deposundaki plan ve parçalar da kaybolur ya da enkaza düşer.
- Ekipman'ın solunda Dizilimler sekmesi: donanım adla kaydedilir (en çok 50), o modeldeki her gemiye takılır, eksikler tek düğmeyle alınıp takılır. Eski "Kaydet" ve "Geri Yükle" kalktı.
- Deneme modu: istenen gemi modeli mağazadaki her eşyayla, almadan ve her yerde donatılıp değerleri görülür, dizilim olarak kaydedilebilir.
- Envanter parça ve planları, Varlıklar planları ve süren işleri üslerinin altında gösterir. Eski kayıtların parça, plan ve işleri tek üsse iner, eski kayıtlı dizilim adlı dizilime döner.
- Protokol 63, kayıt sürümü 19. Testler: 505. Ayrı veritabanıyla gerçek istemcide eski bir kaydın açılması, dizilim kaydetme, eksikleri alma, deneme, planı başka üsse taşıma, iptal ve araştırma denendi. Gelir yeniden ölçüldü, değişmedi (`GELIR-RAPORU.md`).

### Pencere sistemi EVE gibi (2026-12-27, `main`'de)
- Pencere düğmeleri sol üstten sol kenardaki dikey çubuğa geçti: üstte bütün pencerelerin menüsü, altta warp, çıkış ve saat. İkonlar sürüklenerek sıralanır, sağ tıkla kaldırılır.
- Pencereler ekran kenarlarına ve birbirine ancak bırakınca yapışır; sürüklerken imleci izler, yapışacağı yeri küçük oklar gösterir (Alt yapıştırmaz), Shift ile bitişik olanlar birlikte taşınır.
- Pencerelerin birbirine sekme olması da yapılmıştı; kullanıcı istemedi, kaldırıldı.
- Pencere menüsü: kilitle, saydam zemin, katla, tam ekran, sıfırla. Başlığa çift basmak artık tam ekran değil, katlar. Ctrl+W ve Ctrl+Shift+W kapatır.
- Arkada kalan pencerenin tuşu onu kapatmaz, öne getirir. Biten üretim, tamamlanan görev ve özel mesaj ilgili ikonu yakar.
- Ayarlar ▸ Arayüz: pencere zemininin koyuluğu ve pencereleri ilk yerlerine getirme.
- Yalnızca istemci değişti; protokol ve kayıt sürümü aynı. Ayrı veritabanıyla gerçek istemcide `--window-test` geçti.
- Kullanıcının isteğiyle (2026-12-27) envanter dalı `claude/project-thread-0c0z7v` (`581af59`) bu dala alındı: Envanter, Ekipman ve Varlıklar yeni pencere sistemiyle çalışır; protokol 63, kayıt sürümü 19. Aynı gün ikisi birden `main`'e birleştirildi (Sunucu ekranı ve gemi modelleriyle birlikte).

### Oynanış raporu (2026-12-27)
- `SpaceMMO.EconomySim --careers`: yapay pilot sıfırdan başlayıp savaşarak, kazarak ya da karma oynar; saat saat para, deneyim ve açılanlar yazılır. Sonuç ve denenmiş denge paketi `docs/OYNANIS-RAPORU.md`. Oyunun değerleri değişmedi; paket kullanıcının kararını bekliyor (`FIKIRLER.md`).
