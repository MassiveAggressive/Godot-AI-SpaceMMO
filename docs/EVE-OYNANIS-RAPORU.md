# EVE Online oynanış raporu: eğlenceli yapan ne?

Tarih: 2026-12-27. Araç: `tools/EveSim/eve_sim.py`. Kaynak bağlantılı ve grafikli hâli: https://claude.ai/artifact/4drGhcR3RZBhHwk4KXgcCa

**Sonuç:** EVE'i eğlenceli yapan, anlatmaya değer olaylar üretmesidir: kayıp gerçek, karşıdaki gerçek bir insan ve riski oyuncu seçiyor. Yalnız görev ve maden para getiriyor, hikâye getirmiyor.

## Yöntem ve sınırları

EVE'in kendisi değil, kaba bir Monte Carlo modeli: tür başına 400 pilot, 180 saat (günde 2 saat, 90 gün). Betikte her girdi `[S]` (kaynaklı) ya da `[A]` (tahmin) işaretlidir. Fiyatlar, gemi açma süreleri ve gelir aralıkları kaynaklı; ölme, kaçma, kazanma olasılıkları, sürenin nasıl geçtiği, donanım fiyatları, tüccarın bütün eğrisi ve avcının geliri tahmindir. "Hikâye": gemi kaybı, öldürme, kıl payı kaçış, büyük vurgun, filo savaşı. Sıraya güvenilir, ondalığa güvenilmez.

## Sonuçlar

| Oyuncu | Kazanç 30 / 60 / 180 saat (milyon ISK, gemi masrafı düşülmeden) | 10 saatte hikâye | Tehlikede geçen süre | Tipik kaybın bedeli |
|---|---|---|---|---|
| Avcı | 634 / 1.491 / 9.516 | 13,1 | %47 | 6 dk |
| Kâşif | 654 / 1.559 / 5.094 | 3,7 | %57 | 4,7 saat |
| Klan üyesi | 404 / 1.010 / 4.898 | 1,4 | %12 | 0,9 saat |
| Tüccar | 51 / 144 / 1.412 | 0,8 | %0 | – |
| Görevci | 46 / 158 / 5.959 | 0,3 | %5 | 7 saat |
| Madenci | 138 / 393 / 2.192 | 0,1 | %2 | 9,2 saat |

Kâşifle deney (10 saatte hikâye / son 60 saatte saatlik kazanç): EVE'deki gibi 3,7 / 29; hep aynı hazine 2,6 / 28; tehlike yok 1,2 / 36; ikisi de yok 0 / 36.

## Bize düşen (öneri, karar verilmedi)

1. **Riske atılan yük:** değerli şey ancak üsse varınca oyuncunun olsun; dolu depoyla warp hazırlığı uzasın (ör. 6 yerine 15 sn).
2. **Peşine düşen biri:** sunucuda az kişi varken yüklü gemileri korsan avcılar kovalasın.
3. **Kaybın bedeli seçilsin:** ucuz gemi 5 dakikada, ağır gemi 1–2 saatte toplansın; ucuz gemi sonuna kadar işe yarasın.
4. **Dalgalanan ganimet.**
5. **Birbirine muhtaç oyuncular:** pazar, klanın kayıp gemiyi karşılaması, yeni oyuncuyu arayan klan ilanları.

Alınmaması gerekenler: gerçek zamanlı yetenek beklemesi, boş uçuş, uzun görev kapıları (2019'da yeni oyuncuların yaklaşık %90'ı ilk haftada bırakıyordu).

Baştan tasarım önerisine etkisi: ilk deneme yalnızca dövüş olmasın, riske atılan yük ve bir korsan avcı da içersin; sözleşmelerde av görevleri azınlıkta kalsın.

## Yeniden çalıştırmak

`python3 tools/EveSim/eve_sim.py` (birkaç saniye; `--json` aynı sayıları JSON yazar).
