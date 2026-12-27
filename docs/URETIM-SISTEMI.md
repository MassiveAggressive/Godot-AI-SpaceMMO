# Üretim sistemi planı

Pilotlar kazdıkları cevheri ve yaratıklardan düşen hammaddeyi parçaya, parçaları da silah, gemi, dron, pet ve cephaneye çevirir. Her ürün bir plan (EVE'deki blueprint) ister, üretim gerçek saatle sürer ve oyundan çıkınca da devam eder.

Durum (2026-12-24): 1. adım (temel üretim) ve 2. adım (plan geliştirme) yapıldı; gerisi taslak. Çizimli hâli: [Claude Doc](https://claude.ai/artifact/9Md3qYgNBSKyobaVqtBkHZ). Güç ve CPU sistemi (eski `eve-fitting`) 24 Aralık 2026'da güncel temele uyarlandı; eşya, gemi ve fiyatlar değişmediği için aşağıdaki tarifler geçerli. Bütün ürünlerin tarifleri, süreleri ve kademeleri `Shared/Industry/BlueprintCatalog`'da; aşağıdaki tablo ondan örneklerdir. Bütün sayılar ilk denemelerden sonra ayarlanır.

## Nasıl işler

```
                                       Araştırma ──► Plan (mağaza ya da ganimet)
                                                      │
                                                      ▼
Topla ──► İstasyon deposu ──► Rafineri ─────────► Üretim
  ▲                                                   │
  │                                                   ▼
  └────── Gemi kaybı ◄────── Uç ve savaş ◄──────── Hangar
```

1. **Topla.** Cevher kazılır, yaratıklardan hammadde düşer. İkisi de geminin deposuna girer.
2. **Depola.** Üste (x-1 ya da x-10) gelince hammadde o istasyonun envanterine aktarılır. Her üssün envanteri ayrıdır (`ENVANTER-SISTEMI.md`).
3. **Rafine et.** Rafineri cevheri anında parçaya çevirir. Başta malzemenin %30'u boşa gider, yetenek geliştikçe bu %10'a iner.
4. **Üret.** Plan, adet ve malzeme seçilip iş başlatılır. Malzeme ve iş ücreti o anda alınır.
5. **Teslim al.** Süre dolunca ürün, işin başladığı üste alınır ve o istasyonun envanterine girer.

## EVE'den alınanlar

| EVE Online'da | Bizde |
| --- | --- |
| Cevher rafine edilip minerale dönüşür | Cevher rafine edilip 6 tür parçaya dönüşür |
| [Özgün plan sınırsız, kopya plan sınırlı üretim yapar](https://wiki.eveuniversity.org/Manufacturing) | Aynısı |
| [Malzeme verimi 10 seviye, seviye başına %1; süre verimi 10 seviye, seviye başına %2](http://wiki.eveuniversity.org/Research) | Aynısı |
| [Bir pilot başta 1 iş yürütür, yetenekle artar](https://wiki.eveuniversity.org/Manufacturing) | 1 işle başlar, 6'ya çıkar |
| [İcat: kopya plandan şansa bağlı olarak üst sınıf plan çıkar](https://wiki.eveuniversity.org/Invention) | Eter modelleri (EL-1, ER-1) böyle üretilir |
| [Hemen her şeyi oyuncular üretir ve pazarda satar](https://wiki.eveuniversity.org/Industry) | Mağaza adım adım daralır, sonra oyuncu pazarı gelir |
| Yetenekler zamanla öğrenilir | Kullandıkça gelişir, oyunun kendi kuralı |

Gezegen üretimi, ay madenciliği, reaksiyonlar ve oyuncu istasyonları alınmıyor. Üretim oturduktan sonra ayrıca düşünülebilir.

## Hammaddeler ve parçalar

Bugün cevher yalnızca satılıyor. Üretimle her cevherin bir işi olur. Rafineri şu altı parçayı yapar (%100 verimde bir parça için gereken):

| Parça | Hammadde | Değeri (kredi) | Nereden |
| --- | --- | --- | --- |
| Gövde Plakası | 20 Demir, 5 Nikel | 140 | Fraksiyon haritaları |
| Kablo Demeti | 15 Bakır, 5 Demir | 125 | Fraksiyon haritaları |
| Güç Hücresi | 10 Nikel, 5 Titanyum | 270 | Fraksiyon haritaları ve yaratıklar |
| Odak Merceği | 5 Altın, 10 Neon | 430 | Tarafsız haritalar ve yaratıklar |
| Kontrol Devresi | 5 Altın, 1 Platin | 470 | Tarafsız haritalar |
| Reaktör Çekirdeği | 5 Platin, 1 Rodyum, 5 Ksenon | 1.150 | Rastgele çıkan zengin alanlar |

Başlangıç ürünleri yalnızca ilk üç parçayı ister, yani tehlikeli haritaya çıkmadan üretilebilir. Nikel x-4'ten itibaren çıktığı için ilk üretim oraya ulaşınca başlar. En üst modeller Rodyum ister, bu da oyuncuları aynı zengin alanlarda karşılaştırır.

Eski eşyalar da sökülür ve tarifindeki parçaların yarısını geri verir.

## Planlar

- **Yeri.** Plan, parça ve iş bulundukları üssündür; başka üste kullanmak için plan ve parça gemiyle taşınır (1'er birim) ve gemi kaybedilirse deposundakiler de gider.
- **Özgün plan** üste alınır, oraya gelir ve sınırsız kullanılır. Fiyatı silah ve dronda ürünün 10 katı, gemide 5 katıdır.
- **Kopya plan** 1–10 kez kullanılır ve biter. Boss, uber ve korsanlardan düşer, geminin deposuna girer. Pilot kendi özgün planından da kopya çıkarabilir.
- **Araştırma** özgün planı geliştirir: malzeme verimi en çok %10, süre verimi en çok %20 kazandırır. LZ-5 planını sonuna kadar araştırmak yaklaşık 3 gün, Amiral planını yaklaşık 3 hafta sürer.
- Aynı anda tek araştırma ya da kopyalama yapılır; üretim yerlerinden yemez (EVE'deki gibi ayrıdır), yoksa haftalar süren araştırma üretimi durdururdu.
- Araştırma ücreti, aynı süre boyunca üretim yapmanın ücreti kadardır. Kopyalamak, kopyanın üretim süresinin yarısı kadar sürer.
- Düşme şansı: boss %15, uber %50, korsan %4. Ürünün kademesi haritanınkine göre seçilir; cephane ve pet planı düşmez. En çok 100 kopya tutulur.
- Bir plan aynı anda tek işte kullanılır. İki iş birden yürütmek için ikinci bir plan ya da kopya gerekir.

Bütün silah, gemi, dron ve pet planları birlikte yaklaşık 28 milyon kredi tutar. [Gelir raporunun](https://github.com/MassiveAggressive/Godot-AI-SpaceMMO/blob/yetenek-sistemi/docs/GELIR-RAPORU.md) gösterdiği para bolluğuna bir harcama yeri açar.

## Örnek tarifler ve süreler

Malzeme değeri her üründe mağaza fiyatının yaklaşık %60'ıdır. Acemi pilot rafineri kaybı yüzünden yaklaşık %86'ya üretir, her şeyi geliştirmiş pilot yaklaşık %60'a. İş ücreti (malzeme değerinin %5'i) buna eklenir.

| Ürün | Mağaza fiyatı | Plaka | Kablo | Hücre | Mercek | Devre | Çekirdek | Süre |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| LZ-1 | 2.000 |  | 5 | 2 |  |  |  | 2 dk |
| LZ-3 | 30.000 |  | 40 | 20 | 18 |  |  | 15 dk |
| LZ-5 | 200.000 |  | 100 | 80 | 90 | 60 | 18 | 1 sa |
| RA-2 | 20.000 | 45 |  | 21 |  |  |  | 10 dk |
| ML-3 | 60.000 |  | 80 | 40 | 35 |  |  | 30 dk |
| 1.000 Plazma | 5.000 |  | 7 |  | 5 |  |  | 2 dk |
| Nöbetçi | 75.000 | 80 | 70 | 40 |  | 30 |  | 30 dk |
| Mızrak | 10.000 | 24 | 10 | 5 |  |  |  | 10 dk |
| Kale | 50.000 | 110 | 50 | 32 |  |  |  | 30 dk |
| Titan | 400.000 | 650 | 300 | 200 |  | 120 |  | 3 sa |
| Amiral | 1.000.000 | 1.300 | 600 | 450 |  | 250 | 85 | 8 sa |

Örnek: Amiral'in 13 yuvasına 13 LZ-5 tek planla 13 saat, araştırılmış plan ve en üst yetenekle yaklaşık 8 saat sürer. Akşam başlatılan iş sabaha hazır olur.

## Yetenekler

Yeni bir **Üretim** grubu gelir. Öbür yetenekler gibi 5 seviyelidir ve kullandıkça gelişir; deneyim teslim alınan işin malzeme değerinden gelir.

| Yetenek | Tür | Açılma | Ne verir |
| --- | --- | --- | --- |
| Üretim | ana | hat açılınca | Üretilebilen modeller; seviye başına %4 kısa süre |
| Rafine | destek | Üretim 1 | Rafineri verimi %70'ten %90'a çıkar |
| Seri Üretim | destek | Üretim 1 | Seviye başına 1 iş daha (1'den 6'ya) |
| Araştırma | destek | Üretim 2 | Araştırma ve kopyalama seviye başına %5 kısa |

Bir modeli üretmek için onun kademesinde Üretim yeteneği yeter. LZ-4 üreten pilotun Lazer 3 olması gerekmez, takmak için gerekir. Böylece savaşmayan bir üretici de mümkün olur.

## Ekonomiye etkisi

**Mağaza.** Üretim ancak mağazada olmayan bir şey verirse değerli olur. Bugünkü gelirle LZ-5 ya da Titan almak dakikalar sürüyor, kimse %40 indirim için saatlerce beklemez. Bu yüzden son hâlde mağaza yalnızca başlangıç modellerini satar: LZ-1, LZ-2, RA-1, RA-2, ML-1, ML-2, Çaylak, Mızrak, Köstebek, Kıvılcım, pet ve cephane. Gerisi üretilir.

**Madencilik yapmayan pilot.** İstasyon cevheri satış fiyatının 1,5 katına satar. Savaşçı da üretebilir, ama kendisi kazan daha ucuza üretir.

**Yeniden Al.** Ölen pilotun gemisini tek düğmeyle geri alması mağaza fiyatına dayanıyor. Mağazada olmayan modeller için düğme önce hangardaki yedekleri takar, eksikleri tek basışla üretim listesine yazar.

**Sigorta.** Sigorta bugün yalnızca geminin fiyatını, ilk 100.000 kredisinin %80'ini ödüyor. Usta pilot %60 civarına ürettiği için ucuz gemisini bilerek patlatıp az da olsa kâr edebilir. Oranın %55'e inmesi bunu kapatır (3. adımda; 2. adımdan beri bu küçük açık var: her şeyi araştırmış usta pilotta kayıp başına en çok ~18.000 kredi, 10.000 kredilik Mızrak'ta ~1.800). Satışta açık yok: satış fiyatı %50, en ucuz üretim yaklaşık %58.

**Gelir dengesi.** Tarifler mağaza fiyatına bağlı olduğu için, gelir raporundaki ödül ve cevher fiyatı önerileri uygulanırsa tarifler de yeniden hesaplanır. Bu yüzden gelir ayarı mağaza daralmadan önce yapılmalı.

## Oyunda görünüşü

Yeni **Üretim penceresi**, U tuşu ve sol üstte bir düğme (Yükseltme penceresi kalkınca U boşaldı). Her yerde açılır, işler yalnızca üste başlatılır ve teslim alınır.

- **Üret:** solda planlar, sağda seçilen ürünün malzemeleri (eldeki / gereken), adet, süre ve ücret.
- **İşler:** çalışan işler, kalan süre, bitenler için tek düğmeyle “Hepsini Teslim Al”.
- **Planlar:** özgün ve kopya planlar, araştırma ve kopyalama. Özgün plan Üret sekmesinden satın alınır; kullanılacak plan da orada seçilir.
- **Rafineri:** cevheri parçaya çevirme; sonuç basmadan önce görünür.
- **Sökme:** hiçbir yere takılı olmayan eşyaları parçalarına ayırma.

Sekmeler bulunulan üssü gösterir; işlerin ve başka yerdeki planların yanında üsleri yazar. Hammadde, parça ve planlar Envanter penceresinden taşınır (ayrı Depo sekmesi yok).

Biten iş ekranda ve Seyir Defteri'nde yazar.

## Teknik tasarım

- **Sunucuda sayaç gerekmez.** İş, bitiş zamanını gerçek saatle tutar (bugünkü kalkan ve hız güçlendirmeleri gibi). Oyuncu çevrimdışıyken hiçbir süreç çalışmaz, teslim alırken saate bakılır.
- **Ortak kod** `Shared/Industry` altında: `BlueprintCatalog` (tarif, süre, kademe), `RefineCatalog`, `IndustryRules` (başlat, teslim al, iptal, araştır, kopyala, rafine et). İstemci aynı kuralla düğmeleri açar, sunucu yeniden doğrular.
- **Kayıt** pilotun hangarında (`jsonb`): istasyon deposu, planlar, işler. `CurrentSchemaVersion` artar. Planlar ve işler sahip olunan sayılır ve kayıt geçmişine girer, depo hammaddeler gibi girmez.
- **Güvenlik:** malzeme iş başlarken düşülür, ürün teslimde tek kez verilir. İkisi de hemen kaydedilir ve `pilot_transactions`'a yazılır.
- **İptal:** malzeme geri gelir, ücret gelmez.
- **Ölüm** istasyondakilere ve işlere dokunmaz; geminin deposundaki parça ve planlar kaybolur ya da enkaza düşer. Harita değişince `ShipCarry`'ye bir şey eklenmez, çünkü her şey veritabanındadır.
- **Pazar** bütün envanteri tablolara taşımayı gerektirmez: aynı modelin kopyaları birbirinin aynısı (ustalık pilota ait), bu yüzden ilan “tür ve adet” olarak tutulur. Satılan mal ilan açılırken satıcıdan düşülür, para satıcının kendi sunucusunda teslim alınır. Böylece bir pilotun verisini yine tek sunucu yazar.
- **Testler:** her tarifin en ucuz maliyetinin satış ve sigorta bedelinden yüksek kaldığını denetleyen bir test, iş sürelerini hızlandıran bir `--dev` ayarı (`TEST-NOTLARI.md`).

## Yol haritası

Her adımın sonunda oyun oynanabilir ve panelden denenebilir.

1. **Temel üretim.** (Yapıldı, 24 Aralık 2026.) İstasyon deposu ve rafineri, özgün planlar, işler, Üretim yeteneği ve penceresi. Silah, maden aracı, gemi, dron, pet ve cephane üretilir. Mağaza aynen kalır.
2. **Plan geliştirme.** (Yapıldı, 24 Aralık 2026.) Araştırma, kopyalama, yaratıklardan düşen kopya planlar, üç destek yeteneği, eşya sökme.
3. **Mağazanın daralması.** Üst modeller mağazadan kalkar, istasyon cevher satar, Yeniden Al ve sigorta uyarlanır. Gelir simülasyonuna üretici pilot eklenir ve sayılar onunla ayarlanır.
4. **Oyuncu pazarı.** Eşya, parça, cevher ve kopya plan alım satımı; vergi para bolluğunu azaltır.
5. **İcat.** LZ-5 ve RA-4 kopyaları Eter ve Enerjiyle EL-1 ve ER-1 planına çevrilir (şans %30, yetenekle %50). Enerji böylece ilk kez bir işe yarar.

## Kararlar

**Yönü değiştirenler:**

1. Mağaza (karar verildi, 24 Aralık 2026): ilk iki adımda aynen kalır, 3. adımda yalnızca başlangıç modellerini satar.
2. Oyuncu pazarı (karar verildi, 24 Aralık 2026): üretimden sonra, 4. adımda gelir.

**Başka bir şey denmezse böyle yapılacaklar:**

3. Üretim gerçek saatle sürer, oyundan çıkınca devam eder.
4. İstasyon deposu sınırsızdır. (Önce iki üste ortaktı; envanter sistemiyle her istasyonunki ayrıldı: `ENVANTER-SISTEMI.md`.)
5. Üretim hattı baştan açıktır. Madencilik hattı bugün gerçek oyunda kapalı ve açılış kuralı yok; öneri: Çaylak 1 olunca açılması. Açılmazsa üretim cevhersiz kalır.
6. Sigortanın %80'lik payı 3. adımda %55'e iner.
7. Formasyonlar yalnızca görünüş olduğu için, pet modülleri ise bir pette her türden bir tane kullanıldığı için üretilmez, mağazada kalır. Çaylak zaten bedava verilir.

## Kaynaklar

EVE University Wiki: [Manufacturing](https://wiki.eveuniversity.org/Manufacturing), [Research](http://wiki.eveuniversity.org/Research), [Invention](https://wiki.eveuniversity.org/Invention), [Industry](https://wiki.eveuniversity.org/Industry). Oyunun değerleri `yetenek-sistemi` dalındaki kataloglardan ve gelir raporundan alındı.
