# İlerleme

## Faz 0: Kurulum ✅ (2026-12-12)
- Git deposu, `SpaceMMO.sln`, klasör yapısı (`client`, `shared`, `server`, `docs`).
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

## Faz 3: Ölçek 🔶 (dal `faz-3-olcek`, kullanıcı denemesi bekleniyor)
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
