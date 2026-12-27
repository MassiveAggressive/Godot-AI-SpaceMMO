# Saatlik gelir raporu: savaş ve madencilik

Tarih: 2026-12-24. Araç: `tools/SpaceMMO.EconomySim`. Ödüllere ve fiyatlara dokunulmadı. Sayılar, güçsüz gemilerin (Çaylak, Mızrak, Köstebek) dron taşımadığı ve yaratıkların hedefini gördüğü sürece kovaladığı son hâlle yeniden ölçüldü.

## Envanter sisteminden sonra (2026-12-27)

Eşyaların istasyona bağlanması, yalnızca gemiyi ödeyen sigorta ve enkazla aynı simülasyon yeniden çalıştırıldı. "Önce", aşağıdaki "Warp'tan sonra" ölçümüdür.

| Seviye | Savaşçı | Harita | Önce → şimdi | Madenci | Harita | Önce → şimdi |
|---|---|---|---|---|---|---|
| 0 | Çaylak | 1-2 | 0,70 → 0,71 M | Çaylak | 1-1 | 0,10 → 0,10 M |
| 1 | Mızrak | 1-3 | 2,1 → 2,1 M | Köstebek | 4-1 | 3,7 → 3,7 M |
| 2 | Kale | 1-4 | 12,9 → 12,9 M | Katır | 4-2 | 6,5 → 6,7 M |
| 3 | Şahin | 1-5 | 24,5 → 24,5 M | Katır | 4-2 | 9,1 → 9,0 M |
| 4 | Titan | 1-7 (önce 4-2) | 73,5 → 74,4 M | Mamut | 4-3 | 23,6 → 24,9 M |
| 5 | Amiral | 5-1 | 144,1 → 145,4 M | Mamut | 4-6-1 | 51,4 → 50,7 M |

- **Gelir değişmedi:** farkların hepsi denemeler arasındaki oynaklığın içinde. Ödüllere dokunulmadı.
- Kayıp pahalandı, ama en iyi haritalarda az ölünüyor. En çok ödeyen Mamut (4-3): saatte 0,6 ölümle 1,4 M, gelirinin yaklaşık %6'sı.
- **Kapsamadığı:** pilotun enkazını hep geri aldığı sayıldı (eşyaların yarısı); enkazı başkası alırsa kayıp büyür. Eşyayı üsler arasında taşımak ve cephane için dönmek ölçülmedi, simülasyonda cephane kendiliğinden dolar.

## Warp'tan sonra (2026-12-26)

Sistem içi warp gelince (yolculuk süresi olmadan, portalda 3 sn hazırlıkla) aynı simülasyon yeniden çalıştırıldı. Aşağıdaki bölümler warp'tan önceki ölçümdür.

| Seviye | Savaşçı | Harita | Önce → şimdi | Madenci | Harita | Önce → şimdi |
|---|---|---|---|---|---|---|
| 0 | Çaylak | 1-2 | 0,74 → 0,70 M | Çaylak | 1-1 | 0,10 → 0,10 M |
| 1 | Mızrak | 1-3 | 2,1 → 2,1 M | Köstebek | 4-1 | 2,3 → 3,7 M |
| 2 | Kale | 1-4 | 12,9 → 12,9 M | Katır | 4-2 | 5,3 → 6,5 M |
| 3 | Şahin | 1-5 | 24,8 → 24,5 M | Katır | 4-2 | 7,4 → 9,1 M |
| 4 | Titan | 4-2 | 73,8 → 73,5 M | Mamut | 4-3 | 19,2 → 23,6 M |
| 5 | Amiral | 5-1 (önce 5-2-2) | 149,6 → 144,1 M | Mamut | 4-6-1 (önce 4-4) | 32,7 → 51,4 M |

- **Savaşçının geliri değişmedi:** zaten yola az zaman harcıyordu.
- **Madenci 1. seviyeden sonra %20–60 fazla kazanıyor:** satmaya gidip gelmek kısaldı. Savaşla arasındaki fark azaldığı için ödüllere dokunulmadı.
- 5. seviyedeki artışın çoğu 4-6-1'in artık yakın olmasından; aynı gemi 4-4'te 36 M kazanıyor.

## Özet

- **Savaş neredeyse her aşamada daha çok kazandırıyor:** en başta 7 kat, ortada 2,5–4 kat, en sonda 4,5 kat.
- **Tek istisna Köstebek:** ortak harita 4-1'de Mızrak'tan %10 çok kazanıyor, ama dronu olmadığı için saatte yaklaşık iki gemi kaybederek.
- **Madencinin geliri yalnızca madenden gelmiyor.** Mamut'un en iyi iki sonucunda paranın yarısı ya da daha fazlası, dronlarının yok ettiği yaratıklardan. Yalnızca madene bakınca fark en sonda 10 kata çıkıyor.
- **Asıl sorun paranın genel olarak bol olması:** bir sonraki aşamanın bütün donanımı çoğu zaman 5–15 dakikada kazanılıyor. İlerlemeyi para değil, yetenek seviyeleri tutuyor.

## Sonuçlar

Aynı yetenek seviyesindeki iki pilot; her biri kendine en çok kazandıran haritada. Net kredi: cephane ve gemi kayıpları düşülmüş.

| Seviye | Savaşçı | Harita | Net / saat | Madenci | Harita | Net / saat | Bunun madeni | Savaş / madencilik |
|---|---|---|---|---|---|---|---|---|
| 0 | Çaylak, LZ-1 | 1-2 | 0,74 M | Çaylak, ML-1 | 1-1 | 0,10 M | 0,10 M | 7,2 kat |
| 1 | Mızrak, LZ-2 | 1-3 | 2,1 M | Köstebek, ML-2 | 4-1 | 2,3 M | 2,3 M | 0,9 kat |
| 2 | Kale, LZ-3 | 1-4 | 12,9 M | Katır, ML-2 | 4-2 | 5,3 M | 5,0 M | 2,4 kat |
| 3 | Şahin, LZ-4 | 1-5 | 24,8 M | Katır, ML-3 | 4-2 | 7,4 M | 5,2 M | 3,3 kat |
| 4 | Titan, LZ-5 | 4-2 | 73,8 M | Mamut, ML-3 | 4-3 | 19,2 M | 10,3 M | 3,8 kat |
| 5 | Amiral, EL-1 | 5-2-2 | 149,6 M | Mamut, ML-4 | 4-4 | 32,7 M | 4,2 M | 4,6 kat |
| 5 | | | | aynı gemi, asıl maden haritasında | 4-3 | 25,7 M | 14,4 M | 5,8 kat |

Çaylak, Mızrak ve Köstebek dron taşımaz; 2. seviyeden sonra iki tarafın da aynı dronları var (4 Kıvılcım'dan 10 Muhafız'a kadar).

**Eter:** 3. seviyeden sonra savaşçı saatte 52 bin – 244 bin, madenci (yok ettiği yaratıklardan) 7 bin – 41 bin Eter kazanıyor. Tabloya katılmadı; savaşın üstünlüğünü daha da artırıyor.

**Güvenli madencilik** (kendi üs haritalarında kalmak): Köstebek 1-1'de 0,66 M, Katır 1-10'da 2,1–2,4 M, Mamut 1-10'da 2,4 M. Hiç gemi kaybetmiyorlar, ama Mamut'un aracını iyileştirmek kazancı artırmıyor: haritadaki madenin hepsini zaten kazıyorlar.

## Neden böyle

- **Yaratık ödülleri çok hızlı büyüyor.** 0. seviyeden 5. seviyeye savaş geliri yaklaşık 200 kat, en iyi maden geliri 140 kat artıyor.
- **Büyük yaratıklar çok ödüyor.** Titan'ın 1-7'deki bir öldürmesi ortalama 400 bin kredi. Atlas (275 bin) yüzünden Kale'nin geliri de Mızrak'ınkinin altı katı.
- **Başlangıç madenleri çok ucuz** (Demir 4, Bakır 7 kredi) ve Çaylak'ın deposu 500 birim: saatte 43 kez istasyona dönüyor.
- **Gemi kaybı ve cephane önemsiz.** Savaşçılar en iyi haritalarında neredeyse hiç gemi kaybetmedi; cephane, en başta %1, sonra %0,5 ve altı.

## Uydular (2026-12-24)

Yalnızca Amiral'in en iyi haritası bir uydu (5-2-2); öbür aşamalarda gezegenler önde.

- **Av uyduları** çoğunlukla gezegenlerine yakın kazandırıyor: 1-4-1 12,1 M (1-4: 12,9 M). Daha iyileri: Amiral'le 5-2-2 150 M (5-2: 135 M) ve 1-9-1 130 M (1-9: 90 M), Titan'la 4-3-1 65 M (4-3: 52 M). 4-6-2 Amiral'le 40 M ve saatte 2 ölüm: tek başına uçana göre değil.
- **Maden uyduları** iki kat maden yetiştiriyor, ama satmaya gitmek uzadığı için tek madenciye başlangıçta daha az kazandırıyor: Çaylak 1-1-1'de 0,06 M, 1-1'de 0,10 M. Yararı, birkaç madenci aynı yerde kazarken ve büyük depolu gemilerde: Mamut, ML-4 1-8-1'de 8,6 M, 1-10'da 2,5 M.
- 1-4 artık iki kat maden taşımıyor: haritada saatte 3,7 M yerine 1,9 M yetişiyor.

## Donanım kaç dakikada kazanılıyor

Bir aşamanın geliriyle bir sonraki aşamanın gemisini, silahlarını ve dronlarını baştan almak:

| Geçiş | Savaşçı | Madenci |
|---|---|---|
| 0 → 1 | 55 bin kredi, 4 dk | 63 bin, 37 dk |
| 1 → 2 | 460 bin, 13 dk | 372 bin, 10 dk |
| 2 → 3 | 1,8 M, 8 dk | 1,4 M, 16 dk |
| 3 → 4 | 6,4 M, 16 dk | 4,8 M, 39 dk |
| 4 → 5 | 3,5 M + 25.800 Eter, 14 dk | 4,8 M + 18.000 Eter, 41 dk |

## Haritadaki maden paylaşılıyor

Madenler oyuncular arasında ortak. Bir haritada saatte yetişen madenin toplam değeri: 1-1'de 1,4 M, 1-4'te 1,9 M, 4-1'de 10 M, 4-2'de 45 M, 4-3'te 65 M kredi (rastgele beliren değerli alanlar hariç). En iyi donanımlı 4 madenci 4-3'ü tüketir; ondan sonra herkesin geliri düşer.

Aynı şey yaratıklar için de geçerli, ama ne kadar düşeceği ölçülmedi.

## Öneri

Hedef olarak madencilik savaşın %60–80'i kadar kazandırabilir: daha sakin ve daha az Eter veriyor, ama tercih edilebilir olur.

1. **Önce yüksek yaratıkların ödülünü düşürmek** (Attila'dan itibaren üçte birine). Para bolluğunu azaltan tek adım bu; maden fiyatını yükseltmek tek başına bolluğu artırır.
2. **Altın ve Platin'i iki katına çıkarmak.** Birinciyle birlikte 5. seviyede madencilik savaşın yaklaşık %65'ine gelir (tablodan hesap, denenmedi).
3. **Demir ve Bakır'ı 3–4 katına çıkarmak.** Çaylak'la madencilik böylece savaşın yarısına yaklaşır.

Köstebek 4-1'de zaten önde olduğu için ikinci adım onu Mızrak'ın iki katından fazlasına taşır; o aşamaya ayrıca bakmak gerekir. Ödüller düşünce ölünce kaybedilen geminin geri kazanılma süresi de uzar (`ShipLossTests`). Değerler değişince simülasyon yeniden çalıştırılmalı.

## Nasıl ölçüldü, neleri kapsamıyor

Yapay pilotlar ağ olmadan sunucunun kendi haritalarında oynadı: gerçek yaratıklar, madenler, hasar, sigorta ve fiyatlar. Her aşama 3–7 haritada, harita başına 6 kez 2 saat denendi.

- Savaşçı süresine göre en çok ödeyen, dayanabileceği yaratığı seçer, menzilin dışında durmaya çalışır, canı azalınca kapıdan kaçıp onarılır. Madenci en değerli madeni kazar, saldırana (varsa) dronlarıyla karşılık verir, deposu dolunca satmaya gider (yol süreye dahil).
- **Gerçek oyuncu daha az kazanır:** pilotlar hiç ara vermez ve hiç yanılmaz. Oranlar, sayıların kendisinden daha güvenilir.
- **Yok sayılanlar:** başka oyuncular (rekabet ve saldırı), roketler, pet, güçlendirmeler, eşya ustalığı, yolda saldırıya uğramak, 5-5'teki kristaller (Enerji verir, kredi değil), 4-5 ve 5-3 ile sonrası.
- **Oynaklık:** çoğu sonuç denemeler arasında %10 oynar; tehlikeli haritalarda daha çok (Köstebek 4-1: 1,7–3,0 M; Mamut 4-4: 25–39 M).
- Savaşçı deposu dolunca kutu toplamayı bırakır; hammaddenin değeri ödüllerin yanında çok küçük.

Yeniden çalıştırmak (yaklaşık 30 sn, bulutta 2 dk): `dotnet run -c Release --project tools/SpaceMMO.EconomySim -- --hours 2 --runs 6 --out gelir.csv`. Aşamalar `Stages/Stages.cs`'te.
