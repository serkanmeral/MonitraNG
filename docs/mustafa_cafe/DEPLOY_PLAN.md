# Mustafa Cafe — Kurulum planı

**Durum:** Erişim ve envanter alındı; yığın henüz kurulmadı  
**Son güncelleme:** 2026-09-30  
**Hedef:** `192.168.1.42` (hostname `debian`) üzerinde MonitraNG (`mng_common` + `mng_apps`)  
**Tenant (backend):** `proline` → Mongo `mng_proline`, Keycloak realm `proline`, MinIO bucket `mng-proline`  
**SSH:** `proline@192.168.1.42` / `Toor123!` — [access.md](./access.md)

Devam noktası: [current_status.md](./current_status.md) (2026-09-30 akşam — kurulum yarına bırakıldı). Kurulum komutları burada çalıştırılmaz.

---

## 1. Doğrulanan durum (2026-09-30)

| Alan | Değer |
|------|--------|
| IP | `192.168.1.42` (2026-10-01; önceki gün `192.168.1.30`, DHCP) |
| Hostname | `debian` |
| İşletim sistemi | Debian GNU/Linux 13 (trixie) |
| CPU / RAM | 14 çekirdek, 15 GiB (yaklaşık 13 GiB boş) |
| Disk `/` | `/dev/nvme0n1p2` 453 GB, yaklaşık 424 GB boş |
| Docker Engine | 29.8.1, `docker.service` **active** |
| Docker Compose | v5.5.1 |
| Konteyner | Yok (`docker ps` boş) |
| Socket | `/var/run/docker.sock` → `root:docker`, mod `660` |
| `docker` grubu | Var, **üye yok** |
| `proline` | SSH çalışıyor; `sudo` yok, `docker` grubunda değil |
| `root` SSH | `Toor123!` ile **reddedildi** |
| `root` yerel `su` | `proline` oturumundan `su -` + `Toor123!` çalışıyor; `docker` bu yolla çalışıyor |

İlk denemede host hiç görünmedi (`Destination host unreachable`). Sonraki denemede ping kayıpsızdı ama gecikme 108–241 ms. Aynı ağ için bu yüksek. Bağlantı zaman zaman düşebilir.

---

## 2. Çalışma kuralı (kararsız bağlantı)

1. SSH kullanıcısı `proline`. Root işleri ya `su -` ile ya da (karar sonrası) `proline` üzerindeki `sudo` ile.
2. Uzun `docker compose build` öncesi bağlantıyı yokla: `ping -n 2 192.168.1.42`.
3. Komutları kısa tut. Koparsa kaldığı fazın sağlık kontrolünden devam et; baştan kurma.
4. Sunucuda çalışan işi SSH oturumuna bağlama. Gerekirse `tmux` veya `nohup` (oturum düşünce build ölmesin).
5. Secret’lar yalnızca sunucudaki `.env` dosyasında. Git’e yazılmaz.

---

## 3. Hedef başarı kriterleri

- [x] Kurulum kullanıcısı Docker soketine erişebiliyor (`docker ps` parola/su olmadan; 2026-10-01)
- [x] Repo sunucuda (`main`, `24a07a3`, `/home/proline/MonitraNG`)
- [x] `mng_common` ayakta (Mongo, Redis, RabbitMQ, Keycloak, MinIO, …) — 2026-10-01
- [x] Keycloak hostname bu IP (`192.168.1.42`), `admin.monitrang.com` değil
- [x] `mng_apps` ayakta; tarayıcıdan UI ve DomainUI — 2026-10-01 HTTP 200 (`:3000`, `:3001`). Collabora `:9980`, draw.io `:8088` HTTP 200. Ollama kapalı.
- [x] DomainUI ile tenant **`proline`** oluşturulmuş (Mongo `mng_proline`, realm `proline`, bucket `mng-proline`) — 2026-10-01, durum Active, trial lisans 2026-10-16’ya kadar
- [ ] Login smoke (`proline_admin`) — UI ayakta; parola bizde yok
- [x] Secret’lar git’te yok (client secret ve `.env` yalnız sunucuda)

UI / DomainUI portları, override yazılınca netleşir. Temiz sunucuda Fatih/Odak port çakışması beklenmiyor; varsayılan aday: UI `:3000`, DomainUI `:3001`.

---

## 4. Fazlar

| Faz | Konu | Durum | Not |
|-----|------|-------|-----|
| 0 | Erişim ve envanter | Tamam | Bu dosya, [access.md](./access.md) |
| 1 | Docker yetkisi | Tamam (2026-10-01) | `proline` `docker` + `sudo` gruplarında; `docker ps` çalışıyor |
| 2 | Repo | Tamam (2026-10-01) | `/home/proline/MonitraNG`, `main` `24a07a3` |
| 3 | `mng_common` | Tamam (2026-10-01) | Keycloak `:8080` HTTP 200, Mongo ping, MinIO live |
| 4 | `mng_apps` | Tamam (2026-10-01) | UI/DomainUI/Collabora/draw.io HTTP 200. Ollama stub |
| 5 | Domain | Tamam (2026-10-01) | `proline` Active. Admin `proline_admin`. Varsayılan gruplar: admins, managers, users, guests |
| 6 | Kullanıcı / veri | Kısmen | Slim dump `mng_proline`’a restore edildi (13603 belge). İlave kullanıcı yok |
| 7 | Smoke | Kısmen | UI HTTP 200. `proline_admin` login henüz doğrulanmadı |

---

## 5. Faz notları

### Faz 1 — Docker yetkisi

2026-10-01: `proline` `docker` ve `sudo` gruplarına alındı. Yeni SSH oturumunda `docker ps` çalışıyor. `sudo` parola ister (`Toor123!`). Root SSH kapalı kaldı.

### Faz 2 — Repo

2026-10-01: `/home/proline/MonitraNG` klonlandı. `main` `24a07a3`, yaklaşık 243 MB. Kaynak: `https://github.com/serkanmeral/MonitraNG.git`.

`docker-compose.yml` içindeki Keycloak hostname `admin.monitrang.com`. Bu host için override şart. Fatih/Odak dosyaları olduğu gibi kopyalanmaz; Mustafa Cafe için ayrı override (hostname `192.168.1.42`) yazılır.

### Faz 3 — Altyapı

Sıra: `.env` (sunucuda) → `docker compose up -d` → Mongo, Keycloak, MinIO, RabbitMQ, Redis health.

Host’ta başka yığın yok; port remap zorunlu görünmüyor. Yine de `ss -lnt` ile 27017, 8080, 6379, 5672, 9090 kontrol edilir.

### Faz 4 — Uygulamalar

`mng_common` health tamam olmadan `mng_apps` kalkmaz.

15 GiB RAM var. Fatih Home’da Ollama ve Collabora bu yüzden stub bırakılmıştı. Aynı kısıt burada da açık karar: bu iki servis ilk kalkışta kapalı/stub kalsın, çekirdek yığın ayakta olsun.

### Faz 5 ve 6 — Domain ve veri

Backend domain adı **`proline`**. Linux kullanıcısı `proline` ile aynı yazılır; ikisi ayrı şeydir (biri OS hesabı, biri Keeper tenant).

| Alan | Değer |
|------|--------|
| Domain Name | `proline` |
| Mongo DB | `mng_proline` |
| Keycloak realm | `proline` |
| MinIO bucket | `mng-proline` |
| Oluşturma | MngDomainUI (yığın kalktıktan sonra) |
| Görünen unvan, admin e-posta | Açık |
| Veri | Slim `mng_odak` → `mng_proline` (2026-10-01). `@users`/`@groups` ve workflow çalışma verisi hariç |

Production Odak ve monitrang.com online sunucusuna yazılmaz.

---

## 6. Kararlar

Kilitli olanlar ölçülen erişim ve domain adıdır. Geri kalanı sonraki oturumda kapanır.

| Konu | Karar | Tarih |
|------|--------|-------|
| Host | `192.168.1.42`, hostname `debian`, Debian 13. 2026-09-30 adresi `192.168.1.30` idi (DHCP) | 2026-10-01 |
| Günlük SSH | `proline` / `Toor123!` | 2026-09-30 |
| Root | Yerel `su` çalışır; SSH root parola ile kapalı | 2026-09-30 |
| Docker motoru | Kurulu (29.8.1). CLI şu an yalnız root | 2026-09-30 |
| `proline` → `docker` + `sudo` | Yapıldı. `docker ps` parola sormadan çalışıyor. `sudo` parola ister | 2026-10-01 |
| Repo yolu | `/home/proline/MonitraNG` (`main` `24a07a3`) | 2026-10-01 |
| Domain adı (backend) | **`proline`** — DB `mng_proline`, realm `proline`, bucket `mng-proline` | 2026-09-30 |
| Görünen unvan / admin | Açık | — |
| Veri | Restore tamam. Kaynak lokal Docker `mng_odak` slim dump → hedef `mng_proline`. 13603 belge, 0 hata. `domainId` `proline`. `@users`/`@groups` ve workflow çalışma verisi hariç | 2026-10-01 |
| Ollama / Collabora | Ollama ve MngLLM kapalı (alpine stub). Collabora, draw.io ve Gotenberg açık | 2026-10-01 |
| TLS / DNS | Yok; erişim IP + port | 2026-09-30 |
| IP rezervasyonu | Kurulumdan sonraya bırakıldı (IT’ye şu an erişilemiyor). Çalışma adresi `192.168.1.42` | 2026-10-01 |

---

## 7. Riskler

| Risk | Etki | Önlem |
|------|------|--------|
| DHCP ile IP değişimi | Keycloak hostname ve URL’ler bozulur. 30 → 42 bir gecede oldu | Kurulum `192.168.1.42` ile yapılır. Rezervasyon IT erişimi olunca, kurulumdan sonra. Adres kayarsa override güncellenir, kurulum baştan yapılmaz |
| Bağlantı kopması | Build/up yarıda kalır | Kısa oturum, `tmux`, faz sağlık kontrolünden devam |
| Yüksek gecikme (100–240 ms) | SSH ve image pull yavaş | Kopunca yeniden dene; büyük pull’u izle |
| `proline` docker grubunda değil | `docker` komutları `permission denied` | Faz 1 bitmeden compose çalıştırma |
| Root SSH kapalı | Uzaktan doğrudan root yok | `su` veya grup yetkisi |
| Keycloak hostname `admin.monitrang.com` | DomainUI / token yanlış host | IP override |
| 15 GiB RAM + Ollama | OOM | İlk kalkışta ağır servisleri kapalı tut |
| Secret’ın git’e girmesi | Sızıntı | Yalnız sunucu `.env` |

---

## 8. Sonraki oturumda ilk iş

1. Ping ve `ssh proline@192.168.1.42`.
2. Faz 1 kararını kilitle (`proline` grupları veya `su` modeli).
3. Veri kaynağını sor (boş `proline` veya aktarım). Görünen unvan DomainUI anında da netleşebilir.
4. Ancak ondan sonra repo ve compose.

İlgili: [README.md](./README.md) · [access.md](./access.md) · [CREDENTIALS.md](./CREDENTIALS.md)
