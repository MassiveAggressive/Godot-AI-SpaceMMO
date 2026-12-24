# Saatlik gelir raporu: savaş ve madencilik

Tarih: 2026-12-24. Araç: `tools/SpaceMMO.EconomySim`. Oyunda hiçbir değer değiştirilmedi.

## Özet

- **Savaş neredeyse her aşamada daha çok kazandırıyor:** en başta 5,5 kat, ortada 2–3 kat, en sonda 4,5 kat.
- **Tek istisna Köstebek:** ortak harita 4-1'de Mızrak'tan %25 çok kazanıyor, ama saatte yaklaşık yarım gemi kaybederek.
- **Madencinin geliri yalnızca madenden gelmiyor.** Mamut'un en iyi iki sonucunda paranın yarısı ya da daha fazlası, dronlarının yok ettiği yaratıklardan. Yalnızca madene bakınca fark en sonda 9 kata çıkıyor.
- **Asıl sorun paranın genel olarak bol olması:** bir sonraki aşamanın bütün donanımı çoğu zaman 10–15 dakikada kazanılıyor. İlerlemeyi para değil, yetenek seviyeleri tutuyor.

## Sonuçlar

Aynı yetenek seviyesindeki iki pilot; her biri kendine en çok kazandıran haritada. Net kredi: cephane ve gemi kayıpları düşülmüş.

| Seviye | Savaşçı | Harita | Net / saat | Madenci | Harita | Net / saat | Bunun madeni | Savaş / madencilik |
|---|---|---|---|---|---|---|---|---|
| 0 | Çaylak, LZ-1 | 1-1 | 0,56 M | Çaylak, ML-1 | 1-1 | 0,10 M | 0,10 M | 5,5 kat |
| 1 | Mızrak, LZ-2 | 1-3 | 1,9 M | Köstebek, ML-2 | 4-1 | 2,4 M | 2,4 M | 0,8 kat |
| 2 | Kale, LZ-3 | 1-4 | 12,9 M | Katır, ML-2 | 4-2 | 6,8 M | 6,4 M | 1,9 kat |
| 3 | Şahin, LZ-4 | 1-5 | 24,4 M | Katır, ML-3 | 4-2 | 8,6 M | 6,0 M | 2,8 kat |
| 4 | Titan, LZ-5 | 1-7 | 77,7 M | Mamut, ML-3 | 4-3 | 24,5 M | 12,3 M | 3,2 kat |
| 5 | Amiral, EL-1 | 5-2 | 161,4 M | Mamut, ML-4 | 4-4 | 35,8 M | 5,8 M | 4,5 kat |
| 5 | | | | aynı gemi, asıl maden haritasında | 4-3 | 29,8 M | 17,3 M | 5,4 kat |

1. seviyeden sonra iki tarafın da aynı dronları var (2 Kıvılcım'dan 10 Muhafız'a kadar).

**Eter:** 3. seviyeden sonra savaşçı saatte 50 bin – 242 bin, madenci (yok ettiği yaratıklardan) 7 bin – 47 bin Eter kazanıyor. Tabloya katılmadı; savaşın üstünlüğünü daha da artırıyor.

**Güvenli madencilik** (kendi üs haritalarında kalmak): Köstebek 1-1'de 0,66 M, Katır 1-10'da 2,0–2,3 M, Mamut 1-10'da 2,4 M. Hiç gemi kaybetmiyorlar, ama Mamut'un aracını iyileştirmek kazancı artırmıyor: haritadaki madenin hepsini zaten kazıyorlar.

## Neden böyle

- **Yaratık ödülleri çok hızlı büyüyor.** 0. seviyeden 5. seviyeye savaş geliri yaklaşık 290 kat, en iyi maden geliri 170 kat artıyor.
- **Büyük yaratıklar çok ödüyor.** Titan'ın 1-7'deki bir öldürmesi ortalama 460 bin kredi. Atlas (275 bin) yüzünden Kale'nin geliri de Mızrak'ınkinin altı katı.
- **Başlangıç madenleri çok ucuz** (Demir 4, Bakır 7 kredi) ve Çaylak'ın deposu 500 birim: saatte 43 kez istasyona dönüyor.
- **Gemi kaybı ve cephane önemsiz.** Savaşçılar en iyi haritalarında hiç gemi kaybetmedi; cephane, en başta %1, sonra %0,5 ve altı.

## Uydular (2026-12-24)

Uydular eklendikten ve kapılar değiştikten sonra yeniden ölçüldü. Yukarıdaki sonuçlar aynı kaldı (fark denemeler arası oynama kadar); hiçbir aşamanın en iyi haritası uydu değil.

- **Av uyduları** çoğunlukla gezegenlerine yakın kazandırıyor: 1-4-1 12,8 M (1-4: 12,9 M), 5-2-2 157 M (5-2: 162 M). Daha iyileri: Amiral'le 1-9-1 136 M (1-9: 89 M), Titan'la 4-3-1 62 M (4-3: 48 M). 4-6-2 Amiral'le 49 M ve saatte 0,9 ölüm: tek başına uçana göre değil.
- **Maden uyduları** iki kat maden yetiştiriyor, ama satmaya gitmek uzadığı için tek madenciye başlangıçta daha az kazandırıyor: Çaylak 1-1-1'de 0,06 M, 1-1'de 0,10 M. Yararı, birkaç madenci aynı yerde kazarken ve büyük depolu gemilerde: Mamut, ML-4 1-8-1'de 8,0 M, 1-10'da 2,5 M.
- 1-4 artık iki kat maden taşımıyor: haritada saatte 3,7 M yerine 1,9 M yetişiyor.

## Donanım kaç dakikada kazanılıyor

Bir aşamanın geliriyle bir sonraki aşamanın gemisini, silahlarını ve dronlarını baştan almak:

| Geçiş | Savaşçı | Madenci |
|---|---|---|
| 0 → 1 | 113 bin kredi, 12 dk | 121 bin, 72 dk |
| 1 → 2 | 460 bin, 14 dk | 372 bin, 9 dk |
| 2 → 3 | 1,8 M, 8 dk | 1,4 M, 12 dk |
| 3 → 4 | 6,4 M, 16 dk | 4,8 M, 34 dk |
| 4 → 5 | 3,5 M + 25.800 Eter, 13 dk | 4,8 M + 18.000 Eter, 34 dk |

## Haritadaki maden paylaşılıyor

Madenler oyuncular arasında ortak. Bir haritada saatte yetişen madenin toplam değeri: 1-1'de 1,4 M, 1-4'te 3,7 M, 4-1'de 10 M, 4-2'de 45 M, 4-3'te 65 M kredi (rastgele beliren değerli alanlar hariç). En iyi donanımlı 4 madenci 4-3'ü tüketir; ondan sonra herkesin geliri düşer.

Aynı şey yaratıklar için de geçerli, ama ne kadar düşeceği ölçülmedi.

## Öneri

Hedef olarak madencilik savaşın %60–80'i kadar kazandırabilir: daha sakin ve daha az Eter veriyor, ama tercih edilebilir olur.

1. **Önce yüksek yaratıkların ödülünü düşürmek** (Attila'dan itibaren üçte birine). Para bolluğunu azaltan tek adım bu; maden fiyatını yükseltmek tek başına bolluğu artırır.
2. **Altın ve Platin'i iki katına çıkarmak.** Birinciyle birlikte 5. seviyede madencilik savaşın yaklaşık %70'ine gelir (tablodan hesap, denenmedi).
3. **Demir ve Bakır'ı 3–4 katına çıkarmak.** Çaylak'la madencilik böylece savaşın yarısını geçer.

Köstebek 4-1'de zaten önde olduğu için ikinci adım onu Mızrak'ın iki katından fazlasına taşır; o aşamaya ayrıca bakmak gerekir. Ödüller düşünce ölünce kaybedilen geminin geri kazanılma süresi de uzar (`ShipLossTests`). Değerler değişince simülasyon yeniden çalıştırılmalı.

## Nasıl ölçüldü, neleri kapsamıyor

Yapay pilotlar ağ olmadan sunucunun kendi haritalarında oynadı: gerçek yaratıklar, madenler, hasar, sigorta ve fiyatlar. Her aşama 3–7 haritada, harita başına 6 kez 2 saat denendi.

- Savaşçı süresine göre en çok ödeyen, dayanabileceği yaratığı seçer, menzilin dışında durmaya çalışır, canı azalınca kapıdan kaçıp onarılır. Madenci en değerli madeni kazar, saldırana dronlarıyla karşılık verir, deposu dolunca satmaya gider (yol süreye dahil).
- **Gerçek oyuncu daha az kazanır:** pilotlar hiç ara vermez ve hiç yanılmaz. Oranlar, sayıların kendisinden daha güvenilir.
- **Yok sayılanlar:** başka oyuncular (rekabet ve saldırı), roketler, pet, güçlendirmeler, eşya ustalığı, yolda saldırıya uğramak, 5-5'teki kristaller (Enerji verir, kredi değil), 4-5 ve 5-3 ile sonrası.
- **Oynaklık:** çoğu sonuç denemeler arasında %10 oynar; tehlikeli haritalarda daha çok (Köstebek 4-1: 2,0–2,7 M; Mamut 4-4: 28–41 M).
- Savaşçı deposu dolunca kutu toplamayı bırakır; hammaddenin değeri ödüllerin yanında çok küçük.

Yeniden çalıştırmak (yaklaşık 30 sn): `dotnet run -c Release --project tools/SpaceMMO.EconomySim -- --hours 2 --runs 6 --out gelir.csv`. Aşamalar `Stages/Stages.cs`'te.
