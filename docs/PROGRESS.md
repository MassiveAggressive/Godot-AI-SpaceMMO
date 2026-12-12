# İlerleme

## Faz 0: Kurulum ✅ (2026-12-12)
- Git deposu, `SpaceMMO.sln`, klasör yapısı (`client`, `shared`, `server`, `docs`).
- `SpaceMMO.Shared`: LiteNetLib 2.1.5; `NetConfig` (port 7777, protokol v1, 20 Hz); `Hello`/`Welcome`/`Error` paketleri; isim doğrulama.
- `SpaceMMO.ZoneServer`: 20 Hz tick döngüsü; bağlantı anahtarı ve oyuncu sınırı kontrolü; Hello doğrulama (protokol sürümü, isim); hatalı veya beklenmeyen pakette nedeniyle birlikte bağlantı kesme.
- `client`: Godot 4.7.2 .NET, Mobile renderer; `NetworkClient` autoload'u; bağlantı durumunu gösteren geçici ekran.
- Testler: 16 xUnit testi (paket gidiş-dönüşleri, bozuk paket, isim kuralları).
- Uçtan uca doğrulandı: ekransız istemci bağlanıp `Welcome` aldı; geçersiz isimle bağlanan istemci nedeniyle birlikte atıldı.
- Ertelendi: PostgreSQL kurulumu (Faz 4'te gerekecek), Account API ve Data projeleri (Faz 4), bot istemcisi (Faz 3).

## Sıradaki: Faz 1 (tek harita, ağ üzerinden hareket)
