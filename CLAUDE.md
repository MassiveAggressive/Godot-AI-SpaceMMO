# Godot-AI-SpaceMMO

Üstten bakışlı, tıkla-hareket et / tıkla-hedefle-ateş et mekanikli, 3D görselli uzay MMO'su. Sunucu otoriter; binlerce eşzamanlı oyuncu hedefi. Şimdilik PC, ileride mobil. Tür bilinen oyunlara benzese de tüm içerik özgün: isimler, fraksiyonlar, gemiler, haritalar, görseller. Başka bir oyunun içeriğini kopyalama.

## Her oturumda
- Mimari, kararlar ve yol haritası: `docs/PLAN.md`. Nerede kaldık: `docs/PROGRESS.md` (faz bitince veya önemli bir şey eklenince güncelle).
- Her kod veya planlama adımından sonra (derleme ve testler geçince) sormadan commit'le. Push ancak istenince yapılır. Her faz kendi dalında ilerler (`faz-N-...`); kullanıcı fazı onaylayınca `main`'e birleştirilir.
- Kullanıcı testleri terminal açmadan, editördeki "Sunucu" panelinden yapar (`client/addons/DevLauncher`). Test etmesi gereken yeni bir şey çıkınca panelden yapılabilir hâle getir; terminal komutu yazmasını isteme.

## Yapı
- `client/`: Godot 4.7.2 .NET istemcisi (`SpaceMMO.Client`, net9.0). Kod ve sahneler `Core/`, namespace `SpaceMMO.Client.<SistemÜstBaşlığı>`. Ana sahne `Core/Game/Main/Main.tscn`. Ağ bağlantısı: autoload `Core/Net/NetworkClient/NetworkClient.tscn`.
- `shared/SpaceMMO.Shared/`: İstemci ve sunucunun ortak kodu (net9.0; Godot sürümüyle uyumlu kalmalı). Protokol `Protocol/`, ağ sabitleri `Net/NetConfig/`. Godot'ya bağımlı olamaz.
- `server/SpaceMMO.ZoneServer/`: Gerçek zamanlı harita sunucusu (net10.0), tek namespace `SpaceMMO.ZoneServer`. Tek iş parçacığı ve kilitsiz oyun mantığı. Paketler geldiği anda işlenir (döngü ~1 ms'de bir uyanır, Windows'ta zamanlayıcı 1 ms'ye çekilir), simülasyon 20 Hz'de adım atar. Oyun durumu (`World/Map`) ağdan bağımsızdır ve doğrudan test edilir.
- Haritalar: Tanımlar `Shared/World/MapCatalog` içinde. Üç fraksiyon ana haritası istasyonludur ve oyuncuya saldırıya kapalıdır; ortak Kesişim Kuşağı istasyonsuzdur ve farklı fraksiyonlar savaşabilir. Bunları birbirine atlama kapıları bağlar.
  - Bir sunucu süreci birkaç haritayı (`--maps`) aynı iş parçacığında çalıştırır. Her harita bir `Server/MapHost`'tur (`Map` + `InterestManager`); varlık numaraları süreç içinde tektir.
  - Hangi haritanın hangi süreçte olduğunu veritabanındaki `map_servers` tablosu tutar (`Persistence/MapDirectory`: açılışta kayıt, 5 sn'de bir sinyal, kapanışta silme). API bilet verirken pilotu haritasının sunucusuna yollar.
  - İstemcide `Core/UI/Minimap`: bulunulan harita, gemi ve rotası, istasyon, kapılar, görüşteki gemiler ve her zaman kilitli hedef. Üstüne basınca gemi oraya gider.
  - Aynı süreçteki haritaya atlayan oyuncuya yeni `Welcome` gider. Başka süreçteki haritaya atlayanın önce kaydı yazılır, sonra ona `Transfer` (adres ve sunucunun imzaladığı bilet) gider.
- Görüş alanı (`World/Interest`): Oyuncu yalnızca yakınındaki gemileri görür (260 m'de girer, 320 m'de çıkar, en fazla 150 gemi; kendi gemisi ve kilitli hedefi her zaman). `InterestManager` ızgarayla hesaplar, her oyuncuyu 500 ms'de bir yeniler; görüşe giren gemi için spawn, çıkan için despawn gider. Bir gemiyle ilgili paketler yalnızca onu görenlere (`ship.Observers`) gider. İstemci kamerası görüş yarıçapını aşmayacak kadar uzaklaşabilir (`SpaceCamera.MaxDistance`); en yakın 12 m (`MinDistance`). Kamera uzakta 45°, yaklaştıkça 30°'ye kadar yataya iner (`FarPitchDegrees`, `NearPitchDegrees`); en yakın açıda bile ekranın üstü ufkun altında kalmalı ki görüş alanı dışındaki gemiler görünmesin. Gemi üstündeki can çubukları ve isim kameraya döner ve ekranda hep aynı boyutta kalır (`ShipView.FaceCamera`).
- Gönderim: Dünya olayları oyuncu başına toplanır ve tick sonunda tek bir `PacketBatch` (`PacketType.Batch`) olarak gider. Oyuncunun kendi komutlarına cevaplar (kendi rotası, `CombatState`, ödül, saat senkronu) hemen gider; önce bekleyen toplu paket yollanır ki sıra bozulmasın. Sunucu her 10 sn'de tick süresini (harita, görüş, gönderim), işlemciyi, belleği ve bant genişliğini kayda yazar.
- Sosyal (`Shared/Social`, sunucuda `Server/SocialHub`, `Social/SocialService`, `Persistence/SocialStore`, `Cluster/ClusterBus`; istemcide `Core/Social/PlayerSocial`, `Core/UI/ChatPanel`, `SocialWindow`, `InvitePanel`):
  - Sohbet kanalları: Genel, Harita, Grup, Klan, Özel (`/w Ad mesaj`, `/r mesaj`). Gruplar (6 kişi, oyundan çıkınca biter), klanlar (etiket gemi adının önünde), tek yönlü arkadaş listesi.
  - Sunucular arası mesajlar PostgreSQL LISTEN/NOTIFY ile gider (`ClusterBus`). Her sunucu her mesajı alır ve kendi pilotlarına dağıtır.
  - `online_pilots`, aynı pilotun iki süreçte açılmasını önleyen kilittir. Pilot yüklenmeden önce satırı alınır; başka sunucu tutuyorsa ondan bırakması istenir. Çıkış ve aktarım kaydıyla satır silinir.
  - Veritabanı işleri `SocialStore`'un iş parçacığında, transaction ve küme çapında kilitle yapılır.
- Hareket: `Shared/Movement/MoveState` (başlangıç, hedef, hız, sunucu zamanı). Konum her zaman bundan hesaplanır; sunucu yalnızca rota değişince paket yollar. İstemci sunucu saatini `ClockSync` ile tahmin eder ve kendi gemisini önceden hareket ettirir (`ShipView`). Gemiler `NetworkClient.FrameServerMs` ile çizilir: kare süresiyle düzgün ilerleyen, gerçek saate yavaşça çekilen saat (anlık saatle çizince gemi kameraya göre titriyordu).
- Savaş: Hedef, ateş, isabet, hasar ve ödül tamamen sunucuda (`World/Map`, NPC'ler `NpcBrain`). İstemcide `Core/Combat/PlayerCombat` komutları yollar ve sunucunun `CombatState`'ini uygular; efektler (`LaserBolt`, `DamageNumber`, `Explosion`) yalnızca görseldir.
- 3D modeller `client/Assets/<Tür>/<Ad>/<Ad>.glb` (ör. `Assets/Ships/Cyborg/Cyborg.glb`). 1 birim = 1 m, burun −Z'de (Blender'da +Y), merkez gövdenin ortasında. Gemi modelleri `ShipView`'de tipe göre bağlanır (`StarterModel`); modeli olmayan tip geçici üçgen gövdeyi gösterir. Model showroom (`Core/Dev/ModelShowroom`, yalnızca editörden çalışırken): `Assets/_Reference/Showroom/*.glb` modelleri arasında oyuncunun gemisinin görünüşünü değiştirir (PageUp/PageDown veya üstteki oklar; sunucu, istatistik ve mağaza etkilenmez).
- Ayarlar (`Core/Settings`): `ClientSettings` oyuncunun yerel tercihlerini `user://settings.cfg`'de tutar (tam ekran, pencere boyutu, mini harita ve sohbet açık mı). `GameWindow` pencereyi uygular; tam ekran F11 (her ekranda, `Main`), çözünürlük `Core/UI/SettingsWindow`'dan (F10, HUD'daki Ayarlar). Komut satırı pencereyi ayarlıyorsa (`--resolution`, `--write-movie`, headless), oyun editöre gömülüyse veya `--default-window` verildiyse (panelin ek oyuncu pencereleri) kayıtlı pencere uygulanmaz ve değişiklik kaydedilmez. Hiç seçim yoksa pencere ekrana sığan en büyük standart boyutta açılır. Editörün Oyun sekmesine gömülü oyunda pencere değişmez; bu yüzden panel eklentisi projede bir kez `game_view/embed_on_play`'i kapatır (F5 oyunu kendi penceresinde açar; editör yeniden başlayınca geçerli). HUD'da mini harita (M) ve sohbet (C) kapatılıp açılır; ikisinin köşesinde X var, Enter sohbeti geri açar.
- Işık (`SpaceScene.tscn`): Güneş yukarıdan, kameranın arkasından gemilerin üstüne vurur; mavimsi kenar ışığı (`RimLight`) kameraya doğru, alçaktan gelir. Glow açık, karışımı "screen". Tonemap eğrisi bilerek yok (Linear): can çubukları, seçim halkaları ve isimler de 3D sahnede olduğu için Filmic ve AgX onları soldurur.
- `.tscn` içindeki `Transform3D(...)` dönüşümü satır sırasıyla yazılır (ilk üç sayı birinci satır, birinci sütun değil).
- Hesaplar: `server/SpaceMMO.AccountApi` (ASP.NET Core Minimal API, http://localhost:5080). Kayıt, giriş, pilot ve oyun bileti (adresi harita dizininden); açılırken migration'ları uygular. Geliştirme ortamında (`ASPNETCORE_ENVIRONMENT=Development`) botlar için `/dev/bot-tickets`.
- Veri: `server/SpaceMMO.Data` (EF Core + Npgsql, snake_case tablolar). Varlıklar, `SpaceMmoDbContext`, jetonlar (`Tokens/GameTokens`) ve ayarlar (`Config/ServerConfig`) burada. Migration'lar `Migrations/` klasöründe toplu durur; klasör kuralının istisnası, araç böyle üretir.
  - Ekleme: `dotnet ef migrations add Ad --project server/SpaceMMO.Data` (araç `dotnet-tools.json`'da).
- Ayarlar: bağlantı `SPACEMMO_DB` ya da `.dev/db-connection.txt`; jeton anahtarı `SPACEMMO_TOKEN_KEY` ya da `.dev/token-key.txt` (yoksa oluşturulur). `.dev/` git'e girmez; sırlar yalnızca orada durur.
- PostgreSQL 18, Windows hizmeti `postgresql-x64-18`, port 5432. Süper kullanıcı şifresi `.dev/postgres-superuser.txt`. `psql`: `C:\Program Files\PostgreSQL\18\bin\psql.exe`.
- Giriş akışı: İstemci önce API'den oturum jetonu (12 saat), sonra oyun bileti (60 sn, tek kullanımlık) alır. Bileti Hello ile oyun sunucusuna verir. Sunucu pilotu `Persistence/PilotStore` ile ayrı iş parçacığında yükler ve kaydeder (30 sn'de bir, çıkışta, kapanışta). İstemcide `Core/Net/AccountClient` ve `Core/UI/LoginScreen`; debug derlemede `--name=X` X hesabına kendisi girer (yoksa açar).
- Ekonomi: Fiyatlar, gemi ve eşya değerleri, hangar kuralları ve donanımla hesaplanan gemi değerleri `Shared/Economy` içinde (`ItemCatalog`, `AmmoCatalog`, `HangarRules`, `LoadoutMath`; gemiler `Gameplay/ShipCatalog`). Çevrimiçi pilotun kredisini ve envanterini yalnızca oyun sunucusu değiştirir. Hangar komutları (`HangarActionPacket`) yalnızca üs istasyonunda (`WorldConfig.StationPosition`, güvenli bölge) kabul edilir. Envanter `pilots.hangar` (`jsonb`) sütununda, kredi ayrı sütunda durur. Satın alma hemen kaydedilir ve `credit_transactions`'a satır yazar. İstemcide `Core/Economy/PlayerHangar` ve `Core/UI/HangarWindow`.
- `server/SpaceMMO.Tests/`: xUnit testleri.
- `tools/SpaceMMO.Bots/`: Yük testi (net10.0). Yüzlerce sahte oyuncu, gerçek protokolle; LiteNetLib'in elle güncelleme moduyla hepsi tek iş parçacığında. Biletlerini API'nin geliştirme ucundan alır. Paneldeki "+100 Yük Botu" ile çalışır, kaydı `.dev/bots.log`.
- `client/addons/DevLauncher/`: Editör eklentisi, alt paneldeki "Sunucu" sekmesi. Sunucuları (oyun sunucusu ve API) `SpaceMMO.Servers.slnf` ile birlikte derleyip başlatır; F5'te kapalıysa kendisi yapar. İki oyun sunucusu süreci açar (`DevZone`: A, UDP 7777, Aurelia, Noktis ve Kesişim; B, UDP 7778, Ferrum). Onları dur dosyalarıyla (`.dev/zone.stop`, `.dev/zone-b.stop`) kapatır ki pilotlar kaydedilsin. Test oyuncusu, kapıları gezen "Gezgin" ve oyuncu penceresi ekler. Sunucu kayıtlarını (`.dev/zone.log`, `.dev/zone-b.log`) gösterir. Sunucu derlemesi arka planda çalışır, editörü dondurmaz (hatalar `.dev/build.log`'a UTF-8 yazılır; F5'te ise oyunun derlemesiyle çakışmasın diye beklenir). Süreç kimlikleri `.dev/processes.txt`'te tutulur, çünkü editör her derlemede C# kodunu yeniden yükler. Bu yüzden eklentide arka plan iş parçacığı, pipe okuma ve lambda ile sinyal bağlama yok; tüm kod `#if TOOLS` içindedir. `[Tool]` sınıflarında yeniden yüklemede yalnızca Variant'a çevrilebilen alanlar korunur (Godot nesneleri, sayılar, metinler); düz C# nesnesi tutan alanlar boş gelir. Bu tür alanlar gerektiğinde yeniden oluşturulur (`Processes => _processes ??= new ...`). İstemci bağlantı koparsa 1,5 sn'de bir yeniden dener (sunucudan atılmadıysa).
- Kök `SpaceMMO.sln` her şeyi içerir. `client/SpaceMMO.Client.sln` Godot editörü içindir.

## Kurallar
- Sunucu otoriterdir: istemci yalnızca niyet gönderir, sunucu her komutu doğrular. Konum, hasar ve ödülde istemciye güvenme.
- Protokol: Her paket `IPacket` uygular ve `Shared/Protocol` içinde durur. `PacketType` değerleri değiştirilmez veya yeniden kullanılmaz; paket değişince `NetConfig.ProtocolVersion` artırılır ve gidiş-dönüş testi eklenir.
- Ağ: LiteNetLib 2.x (1.x örnekleri birebir uymaz). Bağlantıyı keserken hata mesajı `DisconnectPeer(peer, writer)` ile kesme paketinin içinde gönderilir.
- Mobil uyumu: Girdi tek bir katmandan geçer (fare veya dokunma). Her kısayolun ekranda bir butonu da olur. Arayüz ölçeklenir. Renderer `mobile`.
- Kod yorumları İngilizce, dokümanlar Türkçe.

## Klasör
- İstemcide oyun kodu ve sahneleri `client/Core/` altında durur: `Core/<SistemÜstBaşlığı>/<SistemVeyaSınıfAdı>/<SistemVeyaSınıfAdı>.cs` (+ `.cs.uid`) veya `.tscn`. Örnek: `Core/Net/NetworkClient/NetworkClient.cs`, `Core/Net/NetworkClient/NetworkClient.tscn`.
- `shared/` ve `server/` projelerinde de aynı düzen geçerlidir; orada proje kökü `Core/`'un yerini tutar. Örnek: `SpaceMMO.Shared/Protocol/HelloPacket/HelloPacket.cs`. İstisna: giriş noktası `Program.cs` proje kökünde durur. Testler test ettikleri sistemin başlığı altındadır (`SpaceMMO.Tests/Protocol/ProtocolTests/ProtocolTests.cs`).
- Her sınıf kendi klasöründe durur. Sınıfı klasöründen çıkarıp üst klasöre düz koymak yok. Bir sistem büyürse kendi klasörü içinde alt sınıf klasörleri açar (`Core/Combat/Weapon/WeaponData/WeaponData.cs`).
- Sahne (`.tscn`), kök düğümünün sınıfıyla aynı klasörde ve aynı adla durur.
- Yeni sınıf, ait olduğu sistemin altında kendi klasörünü açar. Gerekirse yeni bir sistem üst başlığı sormadan açılır.
- Dosya adı = sınıf adı (`PascalCase`). Dosya başına tek ana tip; sınıfa ait küçük `enum`/`struct` ayrı dosyada, yanında durur (`ErrorPacket/ErrorCode.cs`). İstemcide her `.cs`'nin `.cs.uid`'i yanındadır ve commit'lenir.

## Sahne
Önce `Node`/`Node2D`/`Control` ekleyip sonra script bağlamak yasak. Düğüm doğrudan sınıfından yaratılır (sınıf `[GlobalClass]`):
```ini
[ext_resource type="Script" uid="uid://dk74pd4dtpi23" path="res://Core/UI/ConnectionStatus/ConnectionStatus.cs" id="1_status"]

[node name="Status" type="Label" parent="."]
script = ExtResource("1_status")
metadata/_custom_type_script = "uid://dk74pd4dtpi23"
```
- UID, `.cs.uid` dosyasındakiyle birebir aynı olmalı; uydurma. Dosya yoksa Godot'a ürettir: açık editör yeni dosyada kendisi üretir, değilse `--headless --path client --import`.
- Autoload'a .cs dosyası değil, böyle kurulmuş ve sınıfının yanında duran bir sahne verilir.

## Komutlar
- Derle ve test et: `dotnet test SpaceMMO.sln`
- Sunucu: `dotnet run --project server/SpaceMMO.ZoneServer [-- --port 7777 --maps 1,2,4 --public-host 127.0.0.1 --name zone-a --max-players 2000 --log-file .dev/zone.log --stop-file .dev/zone.stop --dev]`
  - `--maps` verilmezse bütün haritalar. Her harita yalnızca bir canlı süreçte olabilir.
  - `--dev` test kredisi verir.
  - Haritası hiçbir süreçte olmayan pilot giremez; API "haritan kapalı" der.
- Hesap API: `ASPNETCORE_ENVIRONMENT=Development` ile `dotnet run --project server/SpaceMMO.AccountApi [-- --urls http://localhost:5080 --log-file .dev/api.log]`
- Yük botları: `dotnet run --project tools/SpaceMMO.Bots [-- --server 127.0.0.1:7777 --api http://localhost:5080 --count 1000 --hunters 0.3 --connects-per-second 50 --log-file .dev/bots.log]`. Ölçüm için sunucu ve botlar Release derlenir (`-c Release`); Debug yaklaşık iki kat yavaştır.
- İstemci (editör): `client/project.godot`. Komut satırı: `Godot_..._console.exe --path client -- --name=Pilot1 --server=127.0.0.1:7777`
- İstemci argümanları (`--` sonrasında): `--name=Ad` (debug: o hesaba kendiliğinden giriş), `--open-hangar[=sekme]` (debug: istasyondaysa hangar penceresini açar), `--open-social[=sekme]` (debug: Sosyal penceresini açar), `--open-settings` (debug: Ayarlar penceresini açar), `--zoom=m` (debug: kamera bu uzaklıkta başlar), `--default-window` (kayıtlı pencere boyutu ve tam ekran kullanılmaz), `--api=url`, `--server=host:port` (API'nin söylediği sunucuyu ezer), `--autopilot` (en yakın NPC'yi, önce Drifter'ları, avlar; av yoksa rastgele noktalara uçar; ikinci istemciye izleyecek bir şey sağlar), `--autopilot=jump` (kapıdan kapıya uçup atlar, bütün haritaları gezer), `--verbose-net` (başka gemilerin hareket paketlerini yazdırır).
- Ekransız uçtan uca deneme: `... --headless --path client --max-fps 60 --quit-after 600 -- --name=Alpha --autopilot`. İkinci istemci aynı anda `--verbose-net` ile çalıştırılır.
- Test için ayrı portlarda kendi API'ni (`--urls http://localhost:5090`) ve oyun sunucularını açabilirsin; istemciye `--api=http://localhost:5090` ver. Test sunucuları panelinkilerle aynı harita dizinini kullanır:
  - Panelin sunucuları çalışırken aynı haritaları açan test sunucusu açılmaz (bir harita yalnızca bir canlı süreçte olur). O durumda test istemcilerini panelin sunucularına (API 5080) bağla.
  - İşin bitince test sunucularını dur dosyasıyla kapat ki dizindeki satırlarını silsinler.
  - Panelin sunucuları açıkken tam bir deneme gerekirse ayrı bir veritabanı aç (`CREATE DATABASE spacemmo_e2e OWNER spacemmo`). Kendi süreçlerine `SPACEMMO_DB` ile onu ver; API migration'ları uygular. İş bitince veritabanını sil.
- Görsel kontrol: `... --path client --resolution 1280x720 --write-movie <klasör>/f.png --quit-after 240 -- --autopilot` kareleri PNG olarak yazar. Pencere açar; test için başlatılan süreçler yalnızca kendi PID'leriyle kapatılır, kullanıcının açık Godot editörüne dokunulmaz. Git Bash'te `$!` Windows PID'i değildir; test sunucusunu PowerShell'de `Start-Process -PassThru` ile başlatıp `Stop-Process -Id` ile kapat, iş bitince `SpaceMMO.ZoneServer` sürecinin kalmadığını kontrol et (kalan sunucu panelin derlemesini kilitler).
- Godot: `C:\Users\omerh\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe`
