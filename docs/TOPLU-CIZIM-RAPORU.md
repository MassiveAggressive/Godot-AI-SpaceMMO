# Toplu çizim (MultiMesh) raporu

Tarih: 2026-12-14. Dal: `faz-multimesh`.

## Özet

Uzaydaki benzer ve çok sayıda şeyler artık tek tek düğüm olarak değil, mesh ve malzeme başına tek bir MultiMesh ile çiziliyor. Bunlar gemiler, yaratıklar, dronlar, lazerler, roketler, patlamalar ve ganimet kutuları. Can çubukları, isimler ve hasar sayıları 3D'den çıkıp 2D bir katmana taşındı.

- **Çizim çağrısı:** 30 ile 200 kat azaldı. 150 gemi ve 1500 dronda 2416'dan 51'e indi.
- **Savaşta FPS:** 61'den 277'ye çıktı, yaklaşık 4,5 kat.
- **Oyunun gerçek üst sınırında FPS:** Görüşte 150 gemi ve her birinde 10 dron varken 324'ten 434'e çıktı. Optimize derlemede 327'den 516'ya çıktı.
- **Kaybolan bir şey yok.** Küçük sahnelerde (50 gemi, dronsuz) fark ölçüm gürültüsü kadar.

## Ne değişti

| Parça | Önce | Şimdi |
|---|---|---|
| Gemi ve yaratık modelleri | Her gemide `.glb` sahnesinin bir kopyası (gemi başına 1–2 çağrı) | Tür başına bir MultiMesh (`ModelParts` modeli parçalarına ayırır) |
| Yer tutucu gövdeler | Her gemiye yeni bir malzeme | Renk başına ortak malzeme, renk başına bir MultiMesh |
| Dronlar | Dron başına bir `MeshInstance3D` | Dron türü başına bir MultiMesh |
| Lazer, patlama | Her atışta yeni düğüm ve yeni malzeme | Tek MultiMesh, renk ve saydamlık örnek başına |
| Roket, ganimet kutusu | Roket ve kutu başına iki mesh | Gövde ve alev (kutu ve hale) için ikişer MultiMesh |
| Can ve kalkan çubukları | Gemi başına dört 3D dörtgen | 2D katmanda, bütün çubuklar tek üçgen dizisi |
| İsimler, hasar sayıları | Her biri bir `Label3D` (soldukça meshi yeniden kuruluyordu) | 2D katmanda, bir kez şekillendirilip saklanan metinler, boyut boyut çiziliyor |

Değişmeyenler: seçim halkası (tek tane), istasyon, kapılar, uzay tozu (zaten MultiMesh) ve HUD.

Yeni sınıflar:
- `Core/Space/SpaceRenderer`: sahnedeki toplu çizimleri tutar. Kare çizilmeden hemen önce (`FramePreDraw`, kamera yerine oturduktan sonra) hepsini gönderir.
- `SpaceRenderer/InstanceBatch`: tek MultiMesh. Kamera görüşü dışındakileri nesne nesne atar (CPU'da küre testi), kalanları GPU'ya tek tampon olarak yollar.
- `SpaceRenderer/ModelParts`: bir `.glb`'nin meshlerini ve yerlerini bir kez çıkarır.
- `Core/Space/SpaceOverlay`: çubukları, isimleri ve hasar sayılarını 2D'de çizer.

Oyun mantığı değişmedi. `ShipView`, `LaserBolt` ve `LootBox` gibi düğümler duruyor; konum, dönüş, yaylar ve tıklama aynı. Yalnızca kendilerini çizmiyorlar: her kare dönüşümlerini toplu çizime yazıyorlar.

## Ölçüm

Ortam: RTX 4080, 1280x720, V-Sync kapalı. Her aşama 2 sn ısınma ve 6 sn ölçüm. Bütün gemiler ekranda; bu en kötü durum, oyunda kamera daha yakın. Rastgele rotalar her çalıştırmada aynı. "Savaş" aşamalarında her gemi saniyede bir lazer atar ve atışların dörtte birinde üç roket gider. Ayrıca saniyede beş patlama olur ve 40 ganimet kutusu durur. Eski kod, aynı test sürümüyle ayrı bir git çalışma kopyasında ölçüldü (commit `b3d89ed`).

### Varsayılan derleme (editörden ve panelden çalıştırınca)

| Aşama | Eski FPS | Yeni FPS | Eski %1 en kötü | Yeni %1 en kötü | Eski çizim çağrısı | Yeni çizim çağrısı |
|---|---|---|---|---|---|---|
| 50 gemi, dronsuz | 1855 | 1795 | 1496 | 1368 | 302 | 19 |
| 50 gemi, 500 Nöbetçi | 1061 | 1086 | 801 | 945 | 802 | 27 |
| 100 gemi, dronsuz | 1082 | 1106 | 891 | 866 | 605 | 43 |
| 100 gemi, 1000 Nöbetçi | 502 | 621 | 385 | 550 | 1602 | 41 |
| 150 gemi, dronsuz | 717 | 816 | 505 | 595 | 910 | 53 |
| 150 gemi, 1500 Kıvılcım | 352 | 429 | 234 | 298 | 2408 | 37 |
| 150 gemi, 750 + 750 | 334 | 427 | 243 | 344 | 2414 | 48 |
| 150 gemi, 1500 Nöbetçi | 324 | 434 | 232 | 372 | 2416 | 51 |
| 250 gemi, 2500 Nöbetçi | 150 | 283 | 108 | 239 | 3980 | 58 |
| 400 gemi, 4000 Nöbetçi | 80 | 196 | 56 | 141 | 6388 | 28 |
| 150 gemi, savaş | 61 | 277 | 47 | 201 | 2918 | 79 |
| 250 gemi, savaş | 32 | 167 | 28 | 47* | 4893 | 76 |

\* Ölçümde bir kez 117 ms'lik bir kare vardı (aşağıda "Açık kalanlar"). Optimize ölçümde aynı aşamanın %1 en kötüsü 174 FPS.

### Optimize derleme (dışa aktarılan oyuna yakın)

| Aşama | Eski FPS | Yeni FPS |
|---|---|---|
| 50 gemi, dronsuz | 1920 | 1900 |
| 150 gemi, dronsuz | 757 | 881 |
| 150 gemi, 1500 Nöbetçi | 327 | 516 |
| 250 gemi, 2500 Nöbetçi | 152 | 343 |
| 400 gemi, 4000 Nöbetçi | 81 | 244 |
| 150 gemi, savaş | 63 | 316 |
| 250 gemi, savaş | 33 | 202 |

Eski kod optimize derlemeden neredeyse hiç kazanmıyor; işi zaten Godot'nun C++ tarafındaydı. Yeni kod bu işi C#'a taşıdığı için optimize derlemede %15–25 daha hızlı.

### Bir karenin süresi nereye gidiyor (150 gemi, savaş, varsayılan derleme)

| | Oyun kodu | Çizim (CPU) | GPU |
|---|---|---|---|
| Eski | 11,99 ms | 2,76 ms | 0,64 ms |
| Yeni | 3,18 ms | 0,26 ms | 0,60 ms |

Savaştaki asıl yük çizim çağrısı değil, işlemciydi. Her hasar sayısı (`Label3D`) her karede rengi solarken meshini yeniden kuruyordu; her lazer ve patlama da kendi malzemesini oluşturuyordu.

Not: Test kaydındaki "üçgen" sütunu karşılaştırılamaz. Godot, MultiMesh'teki üçgenleri örnek başına saymıyor. Ayrıntı seviyesini zorlayan bir denemeyle modellerin düşük ayrıntıya inmediği doğrulandı.

## Kazanç

- **Mobil için:** Telefonlarda çizim çağrısı sayısı belirleyicidir; 2400'den 50 civarına inmek oradaki en büyük kazanç. Gerçek cihazda henüz ölçülmedi.
- **Savaşta:** Kalabalık savaşta FPS yaklaşık 4,5 kat arttı. Kare sürelerinin dalgalanması da azaldı (%1 en kötü 47'den 201'e).
- **Kalabalıkta:** Çizim CPU süresi 5–15 kat azaldı.
- **GPU:** Biraz arttı (1500 dronda 0,32'den 0,38 ms'ye). Modeller artık her mesafede tam ayrıntıda ve bir toplu çizimin içindekiler önden arkaya sıralanmıyor. Mutlak değer küçük.
- **Küçük sahnelerde:** Kazanç yok. 50 dronsuz gemide fark %3, ölçüm gürültüsü kadar.

## Karmaşıklık

**Kod büyüklüğü:** Yaklaşık 480 satır yeni kod: çizim altyapısı 250, 2D katman 236 satır. Toplamda 24 dosyada +735/−244 satır (test genişletmesi dahil).

**Yeni çalışma kuralı:** Görünen her şey her karede kendini toplu çizime eklemeli (`InstanceBatch.Add`). Yeni bir görsel eklerken sahneye `MeshInstance3D` koymak yerine `SpaceRenderer.Current.Batch(mesh, malzeme)` kullanılır. Eklemeyi unutan nesne görünmez. Sahneye konan mesh düğümleri yine çalışır, ama her biri ayrı çizim çağrısıdır.

**Kısıtlar ve riskler:**
1. **Nesneye özel malzeme yok.** Bir toplu çizimdeki her şey aynı malzemeyi kullanır. Tek gemiye özel efektler (vurulunca parlama, gizlenme, hasar izi) örnek rengi ya da özel veriyle bir shader'da yapılmalı. Bu daha zahmetli. Şimdilik yalnızca lazer ve patlama örnek rengi kullanıyor.
2. **Yüzey malzemeleri.** Bir modelin yüzeylerine tek tek verilmiş "override" malzemeleri yok sayılır. Yalnızca mesh'in kendi malzemeleri ya da tek bir override kullanılır. Şu anki `.glb`'lerde malzemeler mesh'in içinde olduğundan sorun yok.
3. **Ayrıntı seviyesi (LOD) yok.** Modeller her uzaklıkta tam ayrıntıda çiziliyor. Oyun kamerası en fazla 65 m uzaklaştığı için önemli değil.
4. **Saydam nesneler sıralanmıyor.** Patlamalar ve ganimet haleleri kendi aralarında arkadan öne sıralanmıyor; üst üste binen patlamalarda küçük görüntü hataları olabilir.
5. **İskeletle animasyonlu modeller** MultiMesh ile çizilemez. Böyle bir gemi gelirse o tür, bugünkü gibi kendi düğümüyle çizilmeli.
6. **Görüş dışını atma işlemcide yapılıyor.** Godot bir MultiMesh'i yalnızca bütün olarak kırpabildiği için nesne başına küre testini kod yapıyor (1650 nesnede yaklaşık 0,2 ms).
7. **2D katman her zaman 3D'nin üstünde.** Eskiden de derinlik testi yoktu, davranış aynı. Glow artık çubuklara ve isimlere etki etmiyor. Tonemap'in Linear tutulmasının bir gerekçesi (çubuklar ve isimler) böylece kalktı; seçim halkası için gerekçe sürüyor.

**Bakım:** Yeni bir görsel türü 5–10 satırlık bir değişiklik. Mevcut efektler örnek olarak kullanılabilir (`LaserBolt`, `Explosion`, `GuidedRocket`, `LootBox`).

## Ölçüm sırasında bulunup düzeltilenler

1. **Metin şekillendirme.** İsimleri `DrawString` ile çizmek her karede metni yeniden şekillendiriyordu (150 gemide yaklaşık 1 ms). Artık her metin bir kez şekillendirilip saklanıyor (`TextLine`).
2. **Yazı boyutları.** Farklı boyutlar karışık sırayla çizilince toplu çizim bölünüyordu (150 gemide 232 çağrı). Metinler boyuta göre sıralanınca 37 çağrıya indi. Oyunda kamera yakın olduğundan bütün isimler zaten aynı boyutta.
3. **Ara kopya.** Dronlar önce bir listeye, sonra GPU tamponuna kopyalanıyordu. Artık doğrudan tampona yazılıyor ve tek parçalı modellerde fazladan matris çarpımı yapılmıyor (1500 dron: 1,16'dan 0,8 ms'ye).
4. **Ekran izdüşümü.** İzdüşüm C#'ta hesaplanıyor ve bütün çubuklar tek çağrıyla çiziliyor; gemi başına Godot'ya yapılan yaklaşık 12 çağrı kalktı.

## Açık kalanlar

- **Tek kare sıçraması:** 250 gemilik savaşta varsayılan derlemede bir kez 117 ms süren bir kare görüldü; optimize ölçümde görülmedi. Muhtemelen çöp toplayıcı ya da ilk kullanımda shader derlemesi. Lazer, hasar sayısı, roket ve patlama düğümlerini havuzdan almak denendi (2026-12-14): savaş aşamalarında iki çalışmanın ortalaması havuzsuz 295 ve 185 FPS, havuzla 298 ve 182 FPS çıktı. Fark ölçüm gürültüsü içinde, sıçrama ikisinde de tekrar etmedi. Bu yüzden havuz eklenmedi.
- **Mobil:** Gerçek bir telefonda ölçüm yapılmadı.
- **Ölçeklenme:** İşlemci tarafındaki yük artık büyük ölçüde gemi mantığında (dönüş, yaylar, dron dizilimi). Çok daha kalabalık sahneler gerekirse sıradaki adım bu.

## Testi tekrarlamak

Editördeki "Sunucu" panelinde "FPS Testi (Dronlar)". Komut satırında `--stages=8,11` yalnızca o aşamaları, `--stage=11` 11'inci aşamadan sonrasını çalıştırır.
