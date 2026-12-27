# Oynanış raporu: kaç saatte ne kazanılır, ne açılır

Tarih: 2026-12-27. Araç: `tools/SpaceMMO.EconomySim -- --careers`. Oyundaki hiçbir değer değiştirilmedi. Grafikli hâli: https://claude.ai/artifact/4XVtb14oWWndEXzmhoEjTg

**Sonuç:** Savaşçı gemileri yetenek planındaki hedeflerden 2–4 kat hızlı açılıyor, para harcayacak yer bulamıyor (30 saatte 774 milyon kredi, bütün harcaması 3,1 milyon). Madencilik hedeflenen hızda ama savaşın çok gerisinde.

## Yöntem ve sınırları

- Yapay pilot sıfırdan başlar, gerçek `Map` üzerinde oynar, gerçek kurallarla yetenek kazanır, görevleri yapar, donanımını kazandığı parayla alır, haritasını deneyerek seçer. Her yol 3 kez çalıştırıldı.
- Yapay pilot ara vermez, hata yapmaz. Gerçek oyuncunun 1,5–2 kat yavaş olacağı bir tahmindir, ölçülmedi.
- Ölçülmeyenler: roket, pet, güçlendirmeler, oyuncular arası savaş, 5-5 kristalleri, haritadaki öbür oyuncular.
- Bugün gerçek oyunda yalnızca "dronsuz savaşçı" yolu var: roketatar, dron, pet ve madencilik hatları kapalı.

## Açılma saatleri

| Ne | Hedef | Dronsuz savaşçı | Dronlu savaşçı | Karma (1 saat / 1 saat) |
|---|---|---|---|---|
| Mızrak | 1 | 0,5 | 0,5 | 0,5 |
| Kale | 4 | 2,3 | 2,3 | 4,3 |
| Şahin | 12 | 4,1 | 3,8 | 6,7 |
| Titan | 30 | 10,6 | 6,8 | 12,7 |
| Amiral | 60 | 15,4 | 8,9 | 16,7 |
| Lazer 5 | 30 | 10,7 | 6,3 | 10,9 |

Madenci: Madencilik 1 0,3; Köstebek 0,75; Madencilik 3 2,1; Katır 3,0; Madencilik 4 10,3; Mamut 19,5; Madencilik 5 30,7. Mamut'u Katır 4 bekletir. Karma pilot Mamut'u 26. saatte alır.

## Kazanç

| Saat | Dronsuz: kredi / pilot deneyimi (seviye) / Eter | Dronlu: kredi | Karma: kredi | Madenci: kredi (seviye) |
|---|---|---|---|---|
| 1 | 2,4 M / 0,57 M (13) / 0 | 2,4 M | 2,4 M | 1,4 M (6) |
| 3 | 15 M / 3,5 M (16) / 6 bin | 19 M | 12 M | 13 M (6) |
| 5 | 39 M / 8,6 M (17) / 50 bin | 103 M | 29 M | 18 M (6) |
| 10 | 155 M / 34 M (19) / 337 bin | 713 M | 175 M | 30 M (9) |
| 20 | 427 M / 96 M (20) / 915 bin | 2.552 M | 1.028 M | 68 M (13) |
| 30 | 774 M / 164 M (21) / 1,57 M | – | 2.131 M | 247 M (15) |

Saatlik net (milyon kredi): dronsuz Mızrak 4,0, Kale 10,3, Şahin 23,1, Titan 23,9, Amiral 33,5; dronlu Şahin 74,7, Titan 104,3, Amiral 183,4; Köstebek 3,5, Katır 2,7, Mamut 23,2.

- **Görevler:** beşi de ilk yarım saatte biter; toplam 17.500 kredi, 3.500 XP, 50 Eter, 700 serbest deneyim.
- **Üretim:** yeni üretici mağazanın yaklaşık %88–90'ına, usta %62–70'ine mal eder; satış %50 olduğu için pazar olmadan kâr yok. Bir LZ-5 572 Titanyum ve 1.286 Neon ister; savaşçı saatte yaklaşık 500 ve 870 düşürür, madenciye neredeyse hiç gelmez.
- **Sigorta açığı sürüyor:** usta üretici gemiyi patlatarak kâr eder: Mızrak 1.500, Kale 8.200, Şahin 9.600, Köstebek 2.200, Katır 17.000 kredi. Titan, Amiral ve Mamut'ta yok.

## Öneriler

1. Yaratık ödülleri ve maden fiyatları (aşağıda denenen paket).
2. Sigortanın ilk 100.000 kredilik payı %80 → yaklaşık %55 (`URETIM-SISTEMI.md`, 3. adım).
3. Dron hattı Kale'den sonra açılsın, dron lazerlerinin hasarı azaltılsın (dronlar geliri 3–5,5 katına çıkarıyor).
4. Madencilik biraz pilot deneyimi versin.
5. Tekrarlanan görevler.
6. Madenciye Titanyum ve Neon kaynağı ya da oyuncular arası pazar.
7. Enerjiye bir kullanım, bol paraya yeni harcama yerleri.

### Denenen paket (yalnızca geçici bir kopyada)

- **Kredi:** Ikarus 600, Hermes 1.300, Spartakus 3.000, Atalanta 6.000, Maya 6.500, Atlas 25.000, Attila 10.000, Athena 50.000, Leonidas 85.000, Fenrir ve Kybele 15.000, Ymir 150.000, Korybant 300.000, Korsar 25.000, Turgut 60.000, Barbaros 220.000.
- **XP ödülü:** Atlas, Attila ve sonrası (korsanlar dahil) × 0,5, Korybant × 0,4.
- **Eter:** Spartakus 2, Atalanta 4, Maya 6, Attila 8, Fenrir ve Kybele 12, Atlas 16, Athena 30, Leonidas 50, Ymir 90, Korybant 300, Korsar 18, Turgut 36, Barbaros 120; boss'un en azı 50 → 2.
- **Maden:** Altın 70 → 14, Platin 120 → 24, Rodyum 400 → 80; rafineri tariflerinde bunların miktarı × 5.
- **Katır yeteneğinin zorluğu:** 3 → 1,5.

| Ölçü | Bugün | Paketle |
|---|---|---|
| Dronsuz Titan / Amiral (saat) | 10,6 / 15,4 | 15,7 / 24,7 |
| Dronlu Titan / Amiral (saat) | 6,8 / 8,9 | 9,9 / 14,6 |
| Mamut (saat) | 19,5 | 15,9 |
| Dronsuz 30 saat / dronlu 20 saat (kredi) | 774 M / 2.552 M | 87 M / 187 M |
| Madenci 30 saat (kredi) | 247 M | 85 M |
| Amiral / Mamut saatlik net (kredi) | 33,5 M / 23,2 M | 3,3 M / 3,9 M |

Karma oynayış paketle denenmedi. Paket iki kuralı bozar, uygulanırsa testleri de güncellenir: ortak haritaların madeni en az 5 kat değerli olmalı (`MapContentsTests`) ve gemi kaybı 1–15 / 1–30 dakikada toplanmalı (`ShipLossTests`):

| Gemi | Bugün: enkazlı / enkazsız (dk) | Paketle |
|---|---|---|
| Mızrak | 4 / 7 | 14 / 28 |
| Kale | 3 / 6 | 15 / 30 |
| Şahin | 5 / 11 | 41 / 80 |
| Titan | 8 / 16 | 65 / 127 |
| Amiral | 4 / 7 | 86 / 173 |

Kayıp kuralı aynı kalırsa kredi en fazla yaklaşık yarıya inebilir.

## Yeniden çalıştırmak

`dotnet run -c Release --project tools/SpaceMMO.EconomySim -- --careers <klasör> --plan fight --hours 30 --runs 3` (planlar: `fight`, `fight-drones`, `mine`, `mixed`; verilmezse hepsi). Klasöre `events.csv` (açılmalar), `hours.csv` (saat saat kazanç) ve `industry.csv` (üretim maliyetleri) yazılır. Bulutta dördü birlikte birkaç dakika sürer.
