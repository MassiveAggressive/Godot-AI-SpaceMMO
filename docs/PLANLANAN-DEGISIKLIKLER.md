# Planlanan Değişiklikler

Kararı verilmiş ama henüz yapılmamış işler. Bir iş yapılınca buradan silinir ve `PROGRESS.md`'ye yazılır.

## Envanter koruması

**Neden:** Pilotun envanteri (`pilots.hangar`, JSON) her kayıtta baştan yazılıyor, önceki hâli saklanmıyor. 21 Aralık 2026'da `eve-fitting` dalının sunucusu pilotları yüklerken tanımadığı her şeyi attı (Şahin, Titan, Amiral, dronlar, pet, formasyonlar, jeneratörler, ekstralar, mayınlar) ve kaydı öyle yazdı. Tek kopya bozuldu. Yalnızca işlem kaydında (`pilot_transactions`) iz bırakanlar elle geri kurulabildi. Eter ile alınanlar o zaman kayda yazılmadığı için kayboldu (bu artık düzeldi).

**Yapılacaklar:**

1. **Kayıt geçmişi.** Envanter yazılırken önceki hâli ayrı bir tabloya (`hangar_history`: pilot, zaman, sunucu sürümü, JSON) kopyalanır.
   - Saklanacak kopyalar: son 20 kayıt ve her günün son kaydından 30 gün. Eskileri silinir.
   - Her 30 sn'lik kayıtta kopya almak gereksiz. Kopya yalnızca envanter gerçekten değişince alınır (gemi, eşya, dron, pet, formasyon gibi kalıcı şeyler), konum ya da cephane değişince alınmaz.
   - Geri yükleme bir geliştirme komutu ya da Sunucu panelinden yapılır. Pilot oyundayken yapılmaz.
2. **Sürüm koruması.** Kaydı yazan sunucu envantere kendi sürümünü yazar (`HangarState.SchemaVersion`). Kendinden yeni bir sürümün yazdığı kaydı açan sunucu, pilotu oyuna almaz ve kaydın üstüne yazmaz. Böylece eski ya da başka bir dalın sunucusu kaydı bozamaz.
3. **Bilinmeyen veriyi atmama.** Yükleme sırasında tanınmayan şeyler (artık olmayan gemi, eşya ve enum adları; şimdi `HangarState.Normalize` ve `HangarJson` bunları siliyor) sessizce atılmaz. Ya kayıtta olduğu gibi korunur ya da atılmadan önce kayıt geçmişine bir kopya alınır ve sunucu kaydına yazılır.

**Dikkat:** Kayıt geçmişi veritabanını büyütür. Kopyanın boyutu ve tutma süresi ölçülerek ayarlanır.
