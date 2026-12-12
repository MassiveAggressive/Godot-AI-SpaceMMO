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
