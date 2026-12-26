# SpaceMMO: Teknik Plan (taslak v0.1)

> Üstten bakışlı, tıkla-hareket et / tıkla-hedefle-ateş et mekanikli, 3D görselli bir uzay MMO'su.
> Binlerce oyuncu aynı anda farklı haritalarda oynar; hesap açar, gemisini geliştirir.
> Tür ve mekanikler bilinen oyunlara benzese de tüm içerik bize ait olacak: isimler, fraksiyonlar,
> gemiler, haritalar ve görseller.

---

## 1. Seçilen teknolojiler (özet)

| Katman | Seçim | Neden |
|---|---|---|
| İstemci | **Godot 4.7 .NET (C#)** | Zaten kullandığın sürüm ve dil. |
| Ortak kod | **SpaceMMO.Shared** (C# class library) | Paket tanımları, gemi/eşya verileri ve formüller istemci ile sunucuda **aynı kod** olur. |
| Gerçek zamanlı sunucu | **.NET 10 konsol uygulaması (Zone Server)** | Motor gerekmez: oyun mantığı 2B düzlemde ve basit. C# hızlı, tek dil. |
| Ağ | **LiteNetLib** (UDP, güvenilir ve güvenilmez kanallar) | Oyunlarda yıllardır kullanılan, saf C# bir kütüphane. Hem Godot'da hem sunucuda çalışır. |
| Hesap/Giriş servisi | **ASP.NET Core Minimal API** + JWT | Kayıt, giriş, oturum bileti ve sunucu listesi. Standart ve iyi belgelenmiş. |
| Veritabanı | **PostgreSQL** + **EF Core (Npgsql)** | Ücretsiz ve sağlam. Ekonomi için gereken transaction desteği var. Migration'larla şema yönetimi yapılır. |
| Sunucular arası mesajlaşma | **PostgreSQL LISTEN/NOTIFY** (Faz 7) | Sunucular arası sohbet, davetler, "kim online" bilgisi. Ek kurulum gerekmez. Redis ancak bu yetmezse gelir (bkz. Faz 7 tasarımı). |
| Yerel geliştirme | PostgreSQL 18 Windows kurulumu (winget ile, Windows hizmeti) | Docker gerekmez. Kurulum `--locale C` ile yapılır (Türkçe yerel ayarın adı `initdb`'yi bozuyor). |
| Yayın | Linux sunucu + Docker Compose | Başlangıçta tek makine yeter. Oyuncu sayısı arttıkça makine eklenir. |
| Test | xUnit (birim testleri) + **bot istemci** (yük testi) | "Binlerce oyuncu" hedefini erkenden ölçerek doğrularız. |

### Değerlendirilip seçilmeyenler
- **Godot'nun kendi multiplayer API'si** (RPC, MultiplayerSynchronizer) ve **headless Godot sunucu**: Küçük oturumlu oyunlar için çok iyi. Ancak her harita için tam bir motor çalıştırır ve sahne ağacı senkronizasyonu yüzlerce oyuncuya, görüş alanı filtrelemeye göre tasarlanmamış. MMO ölçeğinde bizi kısıtlar.
- **Nakama**: Hesap, cüzdan ve sohbet hazır gelir. Ama harita mantığını Go veya TypeScript ile yazmak gerekir (ikinci bir dil), açık kaynak sürümü de tek sunucuda çalışır. Sosyal özellikler için ileride yeniden bakılabilir.
- **SpacetimeDB**: İlginç bir yaklaşım ve C# modül desteği var. Ama yeni ve alışılmadık bir paradigma; ilk MMO için riski yüksek.
- **Photon ve benzeri hazır servisler**: Unity odaklılar, CCU başına ücretlendiriyorlar ve sunucu tarafı mantığı üzerinde kontrol azalıyor.

---

## 2. Mimari

```
                         HTTPS (REST/JSON)
   ┌───────────────┐   kayıt / giriş / bilet   ┌────────────────────┐
   │ Godot İstemci │ ────────────────────────► │ Account API        │
   │ (C#, 3D)      │                           │ (ASP.NET Core)     │──┐
   └───────┬───────┘                           └────────────────────┘  │
           │  UDP (LiteNetLib) + oyun bileti                            ▼
           │                                   ┌────────────────────┐ ┌────────────┐
           └─────────────────────────────────► │ Zone Server(lar)   │►│ PostgreSQL │
                                               │ haritalar, savaş,  │ └────────────┘
                                               │ NPC, hangar/mağaza │
                                               └────────────────────┘
```

### 2.1 Giriş akışı
1. İstemci, Account API'ye `POST /auth/login` gönderir. Şifre hash ile doğrulanır.
2. API, kısa ömürlü (~60 sn) imzalı bir **oyun bileti** (JWT) ve bağlanılacak Zone Server adresini döner.
3. İstemci UDP ile Zone Server'a bağlanır ve bileti yollar.
4. Zone Server, bileti imzasından kendisi doğrular (API'ye sormaz). Pilotu DB'den yükler ve haritaya yerleştirir.

### 2.2 Zone Server'ın iç yapısı
- Bir süreç **birden fazla harita** barındırabilir. Her harita kendi döngüsünde, **tek iş parçacığında** çalışır, bu yüzden oyun mantığında kilit (lock) gerekmez.
- **Tick hızı: 20 Hz** (50 ms). Her tick sırası:
  1. Gelen komutları kuyruktan al.
  2. Simülasyonu ilerlet: hareket, savaş, NPC yapay zekâsı.
  3. Olayları görüş alanındaki oyunculara gönder.
- Ağ iş parçacığı yalnızca paketleri alıp ilgili haritanın `ConcurrentQueue`'suna koyar.
- **Sunucu otoriterdir**: İstemci yalnızca *niyet* gönderir ("şuraya git", "şunu hedefle"). Konumu, hasarı ve ödülleri sunucu hesaplar. Hız hilesi ve hasar hilesi bu modelde baştan imkânsız olur.

### 2.3 Ağ modeli: neden binlerce oyuncu taşıyabilir
Bu oyun türü ağ açısından çok avantajlı:
- **Hareket olay tabanlı.** Her tick'te konum göndermeyiz. Gönderilen paket şudur: `MoveUpdate(id, başlangıç, hedef, hız, sunucuZamanı)`. Gemi düz çizgide gittiği için istemci konumu bu bilgiden kendisi hesaplar. Paket yalnızca yön değişince gider.
- **Savaş kilitlenmeye dayalı.** Mermi fiziği yok. Sunucu her atış döngüsünde (ör. 1 sn) isabeti ve hasarı hesaplar, sonucu `Shot(saldıran, hedef, hasar, isabet)` olarak yollar. Lazer efektini istemci sadece görsel olarak çizer.
- **Görüş alanı (AOI, Area of Interest).** Harita bir ızgaraya bölünür. Oyuncu yalnızca kendi hücresindeki ve komşu hücrelerdeki (3×3) varlıkların paketlerini alır. Varlık görüş alanına girince `EntitySpawn`, çıkınca `EntityDespawn` gider.
- Kaba tahmin: oyuncu başına birkaç KB/sn. 3000 oyuncu için sunucu çıkışı yaklaşık 100–150 Mbit/sn eder ve tek bir sunucu bunu karşılar. Bu sayıyı Faz 3'teki bot testiyle **ölçerek** doğrulayacağız.

### 2.4 Kalıcılık (veritabanına yazma) kuralları
- **Tek yazar ilkesi.** Oyuncu online iken verisinin tek sahibi bulunduğu Zone Server'dır. Hangar ve mağaza işlemleri de oyun içinden, Zone Server üzerinden yapılır. Böylece iki ayrı yerden aynı veriyi değiştirme ve eşya kopyalama hataları oluşmaz.
- **Kritik işlemler hemen yazılır:** satın alma, yükseltme, eşya takma ve harita değiştirme. Bunlar tek bir DB transaction'ı içinde yapılır.
- **Sık değişen veriler toplu yazılır:** XP, kredi ödülleri, cephane ve konum. Her 30–60 saniyede bir ve çıkışta yazılır (write-behind kuyruğu). Tick başına DB'ye **asla** yazılmaz.
- Para hareketlerinin tamamı bir `transactions` (denetim günlüğü) tablosuna kaydedilir. Hata ayıklarken ve hileci tespit ederken hayat kurtarır.

---

## 3. Klasör yapısı (monorepo)

```
Godot-AI-SpaceMMO/
├─ client/                    Godot 4.7 .NET projesi (project.godot, sahneler, 3D assetler)
├─ shared/
│  └─ SpaceMMO.Shared/        Protokol (paketler), veri tanımları (gemi/eşya/NPC), formüller
├─ server/
│  ├─ SpaceMMO.AccountApi/    ASP.NET Core: kayıt, giriş, bilet, sunucu listesi
│  ├─ SpaceMMO.ZoneServer/    Gerçek zamanlı harita sunucusu
│  ├─ SpaceMMO.Data/          EF Core DbContext, tablolar, migration'lar
│  └─ SpaceMMO.Tests/         xUnit testleri
├─ tools/
│  └─ SpaceMMO.Bots/          Yük testi: yüzlerce sahte oyuncu bağlayan konsol uygulaması
├─ docs/                      Bu plan ve tasarım notları
├─ docker-compose.yml         Yerel Postgres (Faz 8)
└─ SpaceMMO.slnx
```

`SpaceMMO.Shared`, Godot projesinin hedeflediği .NET sürümüyle uyumlu olmalı. Godot 4.8 ile bütün projeler .NET 10 (LTS, `net10.0`) kullanıyor.

---

## 4. İstemci (Godot) tasarımı

- **Koordinatlar:** Sunucudaki 2B `(x, y)` konumu, Godot'da 3B `(x, 0, y)` olur. Oyun düzlemi `y = 0`.
- **Kamera:** Hafif eğik (~55–65°) perspektif ya da ortografik kamera. Oyuncuyu takip eder, tekerlekle yakınlaşır.
- **Tıkla-hareket et:** Fare ışını `y=0` düzlemiyle kesiştirilir ve `MoveTo(x, y)` gönderilir. Tuş basılı tutulursa imleç takip edilir. İstemci gemiyi hemen hareket ettirmeye başlar (tahmin), sunucu cevabı geldiğinde gerekirse yumuşakça düzeltir.
- **Tıkla-hedefle:** Gemilerin seçim alanına (Area3D) ışın atılır. Tıklanan gemi seçilir ve `SelectTarget(id)` gider. Saldırı tuşuna veya kısayola basılınca `Attack(true)` gider.
- **Varlık yöneticisi:** `id → Node3D` eşlemesi tutar. Spawn ve despawn paketlerini işler, hareketi ara değerle (interpolasyonla) çizer.
- **HUD:** Can ve kalkan çubukları, hedef paneli, eylem çubuğu (cephane, roket, yetenek), mini harita, sohbet.
- **3D assetler:** Blender'dan `.glb` olarak alınır. Ekranda yüzlerce gemi olabileceği için düşük poligonlu modeller ve LOD kullanılır. Malzeme sayısı az tutulur. İsim etiketleri tek bir 2B katmanda çizilir.
- **Ağ istemcisi:** Autoload olarak çalışan bir `NetworkClient` (LiteNetLib). Ping ölçerek sunucu saatini tahmin eder.

---

## 5. Protokol (ilk taslak)

**İstemci → Sunucu:** `Hello(bilet)`, `MoveTo(x,y)`, `SelectTarget(id)`, `Attack(açık/kapalı)`, `UseItem(slot)`, `Jump(kapıId)`, `Chat(kanal, metin)`, `ShopBuy(...)`, `Equip(...)`, `Logout`

**Sunucu → İstemci:** `Welcome(benimId, haritaId, sunucuZamanı)`, `EntitySpawn(...)`, `EntityDespawn(id)`, `MoveUpdate(...)`, `Shot(...)`, `HealthUpdate(id, can, kalkan)`, `Death(id, öldüren)`, `Reward(xp, kredi)`, `InventoryUpdate(...)`, `MapChange(...)`, `ChatMessage(...)`, `Error(kod)`

- Serileştirme: LiteNetLib'in `NetDataWriter`/`NetDataReader` sınıflarıyla elle yazılmış küçük ikili paketler. Paket sınıfları `Shared`'da durur. Gerekirse ileride MemoryPack'e geçilir.
- Her komut sunucuda **doğrulanır** (menzil, bekleme süresi, para yeterliliği) ve **hız sınırına** (rate limit) tabi tutulur.

---

## 6. Veritabanı (ilk taslak)

| Tablo | Önemli alanlar |
|---|---|
| `accounts` | id, kullanıcı adı, e-posta, şifre hash'i, oluşturulma tarihi, son giriş, ban durumu |
| `pilots` | id, account_id, isim, fraksiyon, seviye, xp, kredi, premium para, harita, x, y, aktif gemi |
| `ships` | id, pilot_id, gemi tipi |
| `items` | id, pilot_id, eşya tipi, yükseltme seviyesi, takılı olduğu gemi ve slot (boşsa envanterde) |
| `ammo` | pilot_id, cephane tipi, adet |
| `transactions` | id, pilot_id, tür, kredi değişimi, premium değişimi, referans, zaman |

Gemi, eşya ve NPC **tanımları** (hasar, hız, fiyat) DB'de değil, `Shared` içindeki veri dosyalarında (JSON veya C#) tutulur. Böylece istemci de aynı tanımları okur; geçerli olan değerler her zaman sunucudakilerdir.

---

## 7. Yol haritası

Her faz, **çalışan ve test edilebilir** bir sonuçla biter.

### Faz 0: Kurulum
- git, solution ve klasör yapısı; Godot .NET istemci projesi; `Shared` kütüphanesinin hem istemciye hem sunucuya bağlanması.
- PostgreSQL kurulumu (Docker Desktop veya Windows kurulumu).
- AI destekli geliştirme için `CLAUDE.md`: kod kuralları ve mimari özeti.
- ✅ İstemci açılır ve Zone Server'a bağlanıp "merhaba" alır.

### Faz 1: Tek harita, ağ üzerinden hareket
- 20 Hz Zone Server döngüsü; geliştirici girişi (şimdilik sadece isim).
- Kamera, tıkla-hareket et, `MoveUpdate` ile senkronizasyon, interpolasyon.
- ✅ Aynı bilgisayarda açılan 2–3 istemci birbirini akıcı şekilde hareket ederken görür.

### Faz 2: Savaş ve NPC'ler
- Hedef seçimi, lazer saldırı döngüsü, can ve kalkan, isabet ve hasar formülü (`Shared`'da, testli).
- NPC spawner'ları ve basit yapay zekâ (dolaş → saldır → kaç), ölüm ve yeniden doğma, XP ve kredi ödülü.
- Lazer, patlama ve hasar sayısı efektleri.
- ✅ Oyuncular NPC'leri ve birbirlerini vurabilir, ödül alır.

### Faz 3: Erken ölçek doğrulaması *(riskin en büyük olduğu yer, o yüzden erken)*
- AOI ızgarası, spawn/despawn yönetimi.
- `SpaceMMO.Bots` ile 500 → 1000+ sahte oyuncu.
- Ölçümler: tick süresi, CPU, bellek, oyuncu başına bant genişliği.
- ✅ 1000 bot tek bir harita sunucusunda hedef tick süresinin altında kalır.

### Faz 4: Hesaplar ve kalıcılık
- Account API: kayıt, giriş, şifre hash'leme, JWT oyun bileti.
- EF Core ve migration'lar, pilot yükleme/kaydetme, write-behind kuyruğu.
- Giriş ekranı; ilk girişte pilot oluşturma ve fraksiyon seçimi.
- ✅ Oyundan çıkıp tekrar girince XP, kredi ve konum korunur.

### Faz 5: Gemi geliştirme ve ekonomi
- Gemi tipleri; slotlar (silah, jeneratör, ekstra); eşyalar ve yükseltme seviyeleri; cephane türleri.
- Üs istasyonu, hangar arayüzü, mağaza. Tüm işlemler sunucuda transaction içinde yapılır.
- ✅ Oyuncu kredi kazanır, eşya alır, takar, yükseltir ve farkı oyunda hisseder.

#### Faz 5 tasarımı
- **Kim yazar?** Çevrimiçi pilotun kredisini ve envanterini yalnızca oyun sunucusu değiştirir. Hesap API'si oyundayken bunlara dokunmaz. Alışveriş de oyun sunucusuna giden paketlerle yapılır. Böylece iki ayrı yazıcının birbirinin kaydını ezmesi mümkün olmaz.
- **Üs istasyonu:** Haritanın ortasında (doğma noktası). Yarıçapı içinde:
  - Hangar ve mağaza açılır.
  - Güvenli bölgedir: kimse ateş edemez, saldırgan NPC'ler saldırmaz.
  - Ölen oyuncu burada yeniden doğar.
- **Gemiler** (`ShipCatalog`): Gövde, hız, lazer slotu, jeneratör slotu ve fiyat.

  | Gemi | Gövde | Hız | Lazer slotu | Jeneratör slotu | Fiyat |
  |---|---|---|---|---|---|
  | Çaylak | 4000 | 30 | 2 | 2 | Bedava |
  | Mızrak | 8000 | 32 | 4 | 3 | 10.000 kredi |
  | Kale | 16000 | 28 | 6 | 5 | 50.000 kredi |

  Satın alınan gemi hangarda kalır; üste istenen gemiye geçilir.
- **Eşyalar** (`ItemCatalog`):
  - Lazerler (LZ-1…3) lazer slotuna, kalkan jeneratörleri (KJ-1…3) ve motorlar (MT-1…2) jeneratör slotuna takılır.
  - Gemi hasarı takılı lazerlerin toplamı, kalkanı jeneratörlerin toplamıdır.
  - Her eşya 5 seviyeye kadar yükseltilir; her seviye eşyanın değerine %6 ekler.
  - Yeni pilot Çaylak gemisi, 2 LZ-1 ve 1 KJ-1 ile başlar (Faz 4'teki güçle aynı).
- **Cephane:**
  - Standart (x1) bedava ve sınırsız. Yoğun (x2) ve Plazma (x3) kredi ile alınır.
  - Her atışta takılı lazer başına bir mermi harcanır. Mermi bitince standarda dönülür.
  - Cephane HUD'dan (1/2/3) her yerde seçilir.
- **Hesaplama:** Fiyatlar, kurallar (`HangarRules`) ve geminin son değerleri (`LoadoutMath`) `Shared`'dadır. İstemci düğmeleri bu kodla açıp kapatır; sunucu her işlemi aynı kodla yeniden doğrular.
- **Kayıt:**
  - Envanter (gemiler, eşyalar, cephane) pilot satırında tek bir `jsonb` sütununda durur. Kredi ayrı sütunda kalır.
  - Satın alma ve yükseltme hemen kaydedilir ve her biri `pilot_transactions`'a (kredi, Eter ve Enerji ayrı sütunlarda) bir satır yazar. Cephane harcaması 30 sn'lik düzenli kayıtla gider.
  - Ayrı tablolar ancak eşyalar oyuncular arasında el değiştirmeye başlayınca (ticaret) gerekir.
- **Test kolaylığı:** Debug istemcide mağazada "Test: +1.000.000 kredi" ve "Test: +1.000.000 Eter" düğmeleri var. Sunucu bunları yalnızca `--dev` ile başlatıldıysa kabul eder; panel sunucuyu böyle başlatır.
- **Kapsam dışı (sonraya):** Eşya satma, premium para, düşen ganimet, ölüm cezası, gemi görünüm farkları (yalnızca boyut ve renk).

### Faz 6: Çoklu harita
- Harita tanımları, atlama kapıları, haritalar arası geçiş, güvenli bölgeler, fraksiyon ana haritaları.
- Haritalar birden fazla Zone Server sürecine dağıtılabilir. "Hangi harita hangi sunucuda?" bilgisini bir dizin servisi tutar.
- ✅ Oyuncu kapıdan geçip başka bir haritaya (gerekirse başka bir sürece) sorunsuz aktarılır.

#### Faz 6 tasarımı
- **Haritalar** (`Shared/World/MapCatalog`): Dört harita. Tanımlar `Shared`'da durur, istemci de aynısını okur. Hepsi şimdilik 2000×1200 m; farklı boyut gerekirse tanıma eklenir.

  | No | Ad | Tür | İstasyon | Oyuncuya saldırı |
  |---|---|---|---|---|
  | 1 | Aurelia | Helion ana haritası | Var | Yok |
  | 2 | Noktis | Vanta ana haritası | Var | Yok |
  | 3 | Ferrum | Kestrel ana haritası | Var | Yok |
  | 4 | Kesişim Kuşağı | Ortak sınır bölgesi | Yok | Farklı fraksiyonlar arasında var |

  - Her ana haritanın doğu kenarında Kesişim'e giden bir kapı var. Kesişim'de her ana haritaya giden üç kapı var.
  - Herkes her haritaya girebilir. Ana haritalar savaşa kapalı olduğu için başka fraksiyonun ana haritası tehlikeli değildir, istasyonu da herkese hizmet verir.
  - NPC'ler: Ana haritalar bugünkü düzeni kullanır. Kesişim'de (4-1) Spartakus, Atalanta ve Attila var.
- **Kapılar** (2026-12-26'dan beri yerlerinde warp kuleleri ve sistem portalları var, `WARP-SISTEMI.md`):
  - Kapının 60 m yakınındaki oyuncu "Atla" düğmesine (J) basar ve `Jump(kapıNo)` gönderir.
  - Sunucu mesafeyi ve geminin sağlam olduğunu kontrol eder.
  - Oyuncu hedef haritada, karşı kapının 80 m kadar içeride doğar ki hemen geri dönmesin.
  - Hasarı ve kalkanı geçişte korunur.
- **Ölüm:**
  - İstasyonu olan haritada ölen oyuncu, bugünkü gibi o istasyonda doğar.
  - Kesişim'de ölen oyuncu kendi fraksiyonunun ana haritasının istasyonunda doğar. Bu da bir harita geçişidir.
- **Oyuncuya saldırı:**
  - Yalnızca savaşa açık haritada, farklı fraksiyondan oyuncuya ve iki taraf da güvenli bölge dışındayken mümkün.
  - Gemiler artık fraksiyonlarını da taşır. İstemci düşman oyuncuların adını kırmızı gösterir.
- **Süreçler:**
  - Bir oyun sunucusu süreci bir veya birkaç harita barındırır (`--maps 1,2,4`).
  - Haritaları tek iş parçacığında sırayla çalıştırır, oyun mantığı kilitsiz kalır. Daha fazla güç gerekince haritalar başka süreçlere, sonra başka makinelere dağıtılır.
  - Varlık (entity) numaraları süreç içinde tektir.
- **Dizin servisi:**
  - Veritabanında `map_servers` tablosu tutulur: harita, adres, port, sunucu kimliği, son sinyal zamanı.
  - Her süreç açılışta kendi haritalarını buraya yazar ve 5 sn'de bir sinyal verir. Düzgün kapanırken satırlarını siler.
  - Sinyali 15 sn'den eski satır ölü sayılır. Aynı harita canlı başka bir süreçteyse sunucu açılmaz.
  - Ayrı bir program gerekmez: PostgreSQL zaten var.
- **Giriş:**
  - Pilotun haritası artık kaydedilir (`pilots.map_id`).
  - API bilet verirken dizine bakar ve pilotu haritasının sunucusuna yollar. O harita kapalıysa "haritan şu an kapalı" der, istemci birkaç saniyede bir yeniden dener.
  - Sunucu, haritası kendisinde olmayan pilotu `WrongServer` ile geri çevirir. İstemci API'den yeni bilet alıp doğru sunucuya gider.
  - Yeni pilot fraksiyonunun ana haritasında başlar. Faz 4–5'te açılmış pilotlar da migration'la kendi ana haritalarına taşınır.
- **Geçiş akışı:**
  - *Aynı süreç:*
    - Sunucu gemiyi bir haritadan alıp diğerine koyar.
    - İstemciye yeni bir `Welcome` gider (yeni harita ve yeni varlık numarası).
    - İstemci sahneyi temizleyip yeni haritayı kurar. Bağlantı kopmaz.
  - *Başka süreç:*
    1. Sunucu gemiyi haritadan kaldırır ve pilotu yeni harita ve konumla hemen kaydeder.
    2. Kayıt bitince (tek yazar ilkesi: yeni sunucu pilotu ancak bundan sonra yükler) istemciye `Transfer(adres, port, bilet)` yollar. Bileti kendisi imzalar, çünkü anahtar sunucularda zaten var. Bilette taşınan geçici durum (`ShipCarry`) yazar.
    3. İstemci bağlantıyı kapatıp bu biletle yeni sunucuya bağlanır. Oyuncu için aynı süreçteki atlamadan farksızdır: bağlantı koptu sayılmaz, durum yazısı değişmez, hangar ve pencereler yerinde kalır.
    4. Bir şey ters giderse normal yeniden bağlanmaya düşer: API'den bilet alır, dizin onu doğru sunucuya yollar.
  - *Taşınan geçici durum (`Server/Session/ShipCarry`, 2026-12-18):* Kalıcı veriler (XP, kredi, Eter, hangar) yalnızca veritabanıyla gider. Yalnızca sürecin belleğinde duranlar (hasar, iki konfigürasyonun kalkanı, roketatar/salvo/mayın/ışınlayıcı beklemeleri, tek roketatarın dolu roketi, yoldaki ışınlanma, yavaşlama, son hasardan beri geçen süre, konfigürasyon beklemesi, güçlendirme sayacının sayılmamış kısmı, petin hasarı, satış kilidi) tek bir tipte toplanır; aynı süreçte oturumda, başka sürece bilette gider. Süreler kalan süre olarak ve gerçek saatle (`TakenUtcMs`) taşınır, yeni süreç yolda geçen süreyi düşer; iki sürecin saati farklı olduğu için mutlak zaman taşınmaz.
    - *Neden bilet, veritabanı değil:* Durum küçük (yüzlerce bayt), bilet zaten imzalı (istemci değiştiremez), tek kullanımlık ve 60 sn'de kendiliğinden geçersizleşir; veritabanında temizlenmesi gereken kısa ömürlü satır, ek sorgu ve yarış durumu yok. Kalıcı veri bilete hiç girmez, böylece tek doğru kaynak veritabanı kalır.
    - *Hata durumunda:* Hedef sunucu kayıttan sonra kapanır, bilet süresi dolar ya da istemci bağlanamazsa istemci API'den yeni bilet alır; kalıcı veriden hiçbir şey kaybolmaz (kayıt zaten yazıldı), ama geçici durum kaybolur ve pilot normal girişteki gibi onarılmış, beklemesiz girer: bilet olmadan geçici durumu taşıyacak güvenilir bir yer yok ve bu durum nadirdir.
- **Protokol v7:**
  - `Jump` (istemciden) ve `Transfer` (sunucudan) paketleri.
  - `Welcome` harita numarasını, `EntitySpawn` fraksiyonu taşır.
  - Yeni hata kodu `WrongServer`.
- **Panel:**
  - "Sunucu" ekranındaki "Başlat" iki oyun sunucusu süreci açar: A (UDP 7777) Aurelia, Noktis ve Kesişim'i; B (UDP 7778) Ferrum'u barındırır.
  - Helion ve Vanta pilotları Kesişim'e aynı süreç içinde geçer. Ferrum'a giden herkes süreç değiştirir. İki yol da panelden denenebilir.
  - Kayıtlar `.dev/zone.log` ve `.dev/zone-b.log`.
- **Kapsam dışı (sonraya):**
  - Harita başına farklı boyut ve görünüm, mini harita.
  - Kapı kullanımında bekleme süresi.
  - Aynı pilotun iki süreçte birden açılmasına karşı merkezi kilit (Faz 7).

### Faz 7: Sosyal
- Sohbet (genel, harita, klan, özel mesaj), gruplar, klanlar, arkadaş listesi.
- Sunucular arası iletişim burada devreye girer.
- ✅ Başarı ölçütü: Farklı süreçlerdeki oyuncular yazışır, aynı grupta ve klanda olur, arkadaşlarının nerede olduğunu görür. Aynı pilot iki süreçte birden açılamaz.

#### Faz 7 tasarımı
- **Karar: Redis yerine PostgreSQL LISTEN/NOTIFY.**
  - Redis'in Windows için resmi sürümü yok; WSL, Docker veya ücretli bir benzeri gerekirdi.
  - PostgreSQL zaten kurulu ve her sunucu ona bağlı. `NOTIFY` ile gönderilen bir mesaj, dinleyen bütün sunuculara anında ulaşır.
  - Sohbet ve davet trafiği için bu yeterli. Hız sınırıyla oyuncu başına birkaç mesaj/sn'yi geçmez.
  - Mesajlaşma tek bir sınıfın (`ClusterBus`) arkasında durur. Ölçüm yetmediğini gösterirse yalnızca o sınıf Redis'e çevrilir.
- **Kim online (`online_pilots` tablosu):**
  - Satırda pilot, sunucu kimliği, harita ve son sinyal zamanı durur.
  - Oyun sunucusu giriş ve harita değişiminde satırı yazar, 5 sn'de bir sinyal verir. Çıkış kaydıyla aynı transaction'da satırı siler.
  - Merkezi kilit buradan gelir. Pilot başka bir canlı sunucuda açıksa yeni sunucu o sunucuya "at" mesajı yollar. Eski sunucu pilotu kaydedip satırını silene kadar bekler (en çok 10 sn), sonra yükler. Böylece tek yazar ilkesi sunucular arasında da korunur.
- **Sohbet kanalları:**

  | Kanal | Kimler görür | Nasıl gider |
  |---|---|---|
  | Genel | Herkes | Mesajlaşma |
  | Harita | Aynı haritadakiler | Sunucu içinde |
  | Grup | Grup üyeleri | Mesajlaşma |
  | Klan | Klan üyeleri | Mesajlaşma |
  | Özel | Tek pilot (`/w Ad mesaj`, cevap için `/r mesaj`) | Mesajlaşma |

  - Mesaj en fazla 200 karakter olur.
  - Hız sınırı: 5 sn'de en fazla 5 mesaj. Genel kanalda 3 sn'de bir mesaj.
- **Grup:**
  - En fazla 6 kişi, aynı fraksiyondan.
  - Davet adla yapılır; davet edilen online olmalı. Davet 60 sn geçerlidir.
  - Grubu ilk davet kabul edilince davet eden kurar ve lideri olur. Liderlik çıkan liderden en eski üyeye geçer.
  - Lider grupta birini atabilir. Tek kişi kalan grup dağılır.
  - Gruplar kalıcı değildir: oyundan çıkan gruptan da çıkar. Harita veya sunucu değiştirmek gruptan çıkarmaz.
  - Grup üyeleri hem mini haritada hem gemilerinin üstünde kendi rengiyle görünür.
- **Klan:**
  - Adı 3–20 karakter, etiketi 2–4 büyük harf veya rakam. İkisi de tektir.
  - Klanı kuran lider olur. Üyeler aynı fraksiyondan olur, en fazla 50 kişi.
  - Lider davet eder ve üye atar. Lider dağıtabilir. Lider çıkarsa liderlik en eski üyeye geçer.
  - Klan etiketi gemi adının önünde görünür (`[ETKT] Ad`). Kalıcıdır, veritabanında durur.
- **Arkadaşlar:** Tek yönlü liste (en fazla 50). Ad ve online durumu, online ise bulunduğu harita gösterilir.
- **Akış:**
  - Bütün sosyal komutlar oyun sunucusuna paketle gider (`ChatSend`, `SocialAction`). Oyuncunun tek bir bağlantısı olur, mobilde de aynı kalır.
  - Veritabanı işleri ayrı bir iş parçacığında (`SocialStore`) transaction içinde yapılır.
  - Değişiklikten etkilenen pilotlar için mesajlaşmaya "sosyal durum değişti" yazılır. O pilotlar hangi sunucudaysa durumlarını yeniden yükleyip istemciye yollar.
  - Davetler bellekte, davet edilenin sunucusunda tutulur.
- **Protokol v8:**
  - İstemciden: `ChatSend`, `SocialAction`.
  - Sunucudan: `ChatMessage`, `SocialState` (grup, klan, arkadaşlar), `Invite`, `PilotTag`.
  - `EntitySpawn` klan etiketini de taşır.
- **İstemci:**
  - Sohbet paneli sol altta, can çubuklarının üstünde. Enter yazmaya başlatır, Esc bırakır, kanal seçicisi yanında. Yazarken oyun kısayolları çalışmaz.
  - "Sosyal (O)" penceresinde Grup, Klan ve Arkadaşlar sekmeleri var.
  - Gelen davetler için HUD'da Kabul ve Reddet düğmeli küçük bir kutu çıkar.
- **Kapsam dışı (sonraya):**
  - Küfür filtresi, susturma ve engelleme.
  - Klan bankası, klan savaşları, klan rütbeleri (yalnızca lider ve üye var).
  - Grup ganimet paylaşımı.
  - Çevrimdışı mesaj.

### Faz 8: Yayın ve operasyon
- Linux sunucu, Docker Compose, HTTPS, otomatik DB yedekleri.
- Loglama (Serilog) ve metrikler: online sayısı, tick süresi, hatalar.
- Güncelleme dağıtımı (Steam veya kendi başlatıcın), kapalı beta.

### Yetenek sistemi: kullandıkça gelişme (planlanıyor)
- Her şeyi almak ve kullanmak bir yetenek seviyesi ister; yetenekler kullanarak gelişir (5 seviye, pasif bonuslar, model ustalığı parayla yükseltmenin yerine). Roketatarlar silah yuvasında, çoklu roketatar ve mayın kalkıyor. Roketatar, dron, pet ve madencilik oyunda kalır ama ilk açılışları sonra belirlenecek. İlk işler: konfigürasyonların, jeneratörlerin ve ekstra yuvalarının kalkması, sonra yeni haritalar (bölüm 22). Plan, kararlar ve yol haritası: `docs/YETENEK-SISTEMI.md`. Sonraya bırakılan fikirler: `docs/FIKIRLER.md`.

### Güç ve CPU: EVE tarzı donanım (yapıldı, 2026-12-24)
- Her geminin gücü ve CPU'su, her silahın güç ve CPU ihtiyacı var. Silahlar takılma sırasıyla açılır, sığmayanlar takılı ama kapalı durur; açmak için başka bir silah çıkarılır. Dronlar ve pet geminin gücünü kullanmaz. Değerler `CLAUDE.md`'de (Ekonomi) ve kataloglarda.

---

## 8. Kararlar ve ertelenenler

### Platform: önce PC, ileride mobil (karar verildi)
- Şimdilik **PC (Windows)**. Oyun mobil düşünülerek tasarlanır, çoklu platform ileride gelir.
- Godot C# ile Android ve iOS'a aktarım destekleniyor (4.2'den beri "deneysel" etiketliydi; 4.7'deki durumu mobil aşamasından önce kontrol edilmeli). Web'e aktarım ise C# için sorunlu, hedef değil.
- Mobil uyumluluk için baştan uyulacak kurallar:
  - **Kontroller:** Tıkla-hareket et ve tıkla-hedefle zaten dokunmatiğe birebir uyuyor. Girdi, fare/dokunma farkını soyutlayan tek bir katmandan geçer. Klavye kısayolları ekrandaki butonların *ek* yolu olur, tek yolu olmaz.
  - **Arayüz:** Ekran boyutuna ve en-boy oranına göre ölçeklenir (anchor/container). Butonlar parmakla basılabilecek büyüklükte olur.
  - **Grafik:** Godot'nun **Mobile** renderer'ı ile test edilir. Düşük poligonlu modeller, az malzeme, LOD kullanılır. Ekranda aynı anda çizilen gemi sayısına bir sınır konur.
  - **Ağ:** Mobil bağlantı kopabilir ve IP değişebilir. Faz 4'te yapıldı: bağlantı koparsa istemci, 12 saatlik oturum jetonuyla yeni bir oyun bileti alıp kendiliğinden geri döner.

### Hesaplar ve kalıcılık (Faz 4'te karar verildi)
- **İki jeton:**
  - Oturum jetonu (JWT, 12 saat): istemci API'ye bununla konuşur.
  - Oyun bileti (JWT, 60 sn, tek kullanımlık): oyun sunucusuna girişte verilir.
  - İkisi de aynı gizli anahtarla imzalanır. Anahtar ortam değişkeninde (`SPACEMMO_TOKEN_KEY`) veya geliştirmede `.dev/token-key.txt` dosyasında durur.
- **Kayıt:** Oyun sunucusu veritabanını ayrı bir iş parçacığından kullanır. Değişen pilotlar 30 sn'de bir, çıkışta ve kapanışta toplu olarak yazılır. Bir çökmede en fazla son 30 sn kaybolur.
- **Kredi hareketleri:** Her kayıtta kazanılan kredi ve Eter `pilot_transactions`'a bir satır olarak eklenir, ekonomi sonradan denetlenebilsin diye.
- **Hesap başına bir pilot.** Kullanıcı adları büyük/küçük harf duyarsız benzersiz.

### Ertelenen kararlar
- **Premium para ve para kazanma modeli:** Şimdilik karar yok. Ekonomi kodunda para birimleri genel tutulur (`CurrencyType`), böylece premium para sonradan tek satırla eklenebilir.
- **Sunucu bütçesi:** Faz 0'dan Faz 7'ye kadar **maliyet sıfır**. Her şey kendi bilgisayarında çalışır. Kiralık sunucu ancak başkalarıyla test etmek istediğinde (Faz 8 veya bir arkadaş testi) gündeme gelir.

### Kapsam ilkesi
Proje bitip bitmeyeceği belirsiz olduğu için her faz kendi başına değerli olmalı:
- Her faz sonunda **oynanabilir** bir sürüm vardır. En kötü ihtimalle "çok oyunculu uzay savaşı prototipi" bile kendi başına anlamlı bir sonuçtur.
- Ölçek ve altyapı işleri (Redis, çoklu sunucu, yayın) gerçekten gerekene kadar ertelenir. Önce oyunun **eğlenceli** olduğu doğrulanır (Faz 1–2).
- Faz 2 sonunda bir değerlendirme yapılır: hissiyat iyi mi, devam etmeye değer mi?
