# Fatih Home — Deployment planı

**Durum:** Yeni host hazırlığı  
**Son güncelleme:** 2026-08-22  
**Hedef:** `10.0.10.52` (`debian-test`) üzerinde MonitraNG yığını; **temiz VM** (Prospera yok); tenant `odak`; user/group **online** modeli.  
**SSH:** `support@10.0.10.52` / `!sup1!*?` — [access.md](./access.md)

---

## 1. Bağlam

Fatih Home güncel host: VMware Debian 13 VM, `support@10.0.10.52` (`debian-test`). Temiz sunucu; Prospera yok. Önceki laptop ortamı `10.0.1.100` (Ubuntu + Prospera) ayrı. Eski `10.0.1.65` AVX olmadığı için bu plana dahil değil.

Önceki hedef `10.0.1.65` (QEMU VM) AVX / x86-64-v2 olmadığı için Mongo 7 / Keycloak / MinIO kalkmadı; **bu plana dahil değil**.

Production Odak’a dokunulmaz; dump yalnızca okuma / export amaçlı VPN üzerinden alınır.

**Erişim:** [access.md](./access.md) · **Docker:** [DOCKER.md](./DOCKER.md)

---

## 2. Hedef başarı kriterleri

- [x] `mng_common` ayakta (Mongo, Redis, RabbitMQ, Keycloak, MinIO, OpenSearch, …)
- [x] `mng_apps` core ayakta (Gateway, Keeper, DG, UI `:3000`, DomainUI `:3001`, …)
- [x] Tarayıcıdan http://10.0.10.52:3000 ve :3001 erişimi
- [ ] Keeper domain **`odak`** Active; görünen kimlik alanları Fatih’e göre
- [ ] User/group online modeli uygulanmış; login smoke OK
- [ ] (Faz 6+) Odak’tan dump restore + seed tamam
- [ ] Secret’lar git’e girmiyor

---

## 3. Fazlar

| Faz | Konu | Doküman | Not |
|-----|------|---------|-----|
| 0 | Envanter & kararlar | Bu dosya, [access.md](./access.md) | `10.0.10.52` tarandı; Docker 29.7.2 (2026-08-22) |
| 1 | Disk + repo sync | [DOCKER.md](./DOCKER.md) | LVM genişlet; `/home/support/MonitraNG` |
| 2 | Altyapı `mng_common` | [DOCKER.md](./DOCKER.md) | `docker-compose.fatih.yml` remap |
| 3 | Uygulamalar `mng_apps` | [DOCKER.md](./DOCKER.md) | `production.yml` + `fatih.apps.yml` |
| 4 | Domain oluşturma | [DOMAIN.md](./DOMAIN.md) | DomainUI; ad=`odak`, kimlik=Fatih |
| 5 | User / group | [USERS_AND_DATA.md](./USERS_AND_DATA.md) | **Online model** |
| 6 | Mongo dump (Odak VPN) | [DATABASE.md](./DATABASE.md) | `@users`/`@groups` hariç |
| 7 | Seed | [SEED.md](./SEED.md) | Dump sonrası |
| 8 | Smoke & checklist | [CHECKLIST.md](./CHECKLIST.md) | Login, API, UI; Prospera hâlâ ayakta |

---

## 4. Kararlar (kilitli)

| Konu | Karar | Tarih |
|------|--------|-------|
| Ortam | Fatih Home — `10.0.10.52` / hostname `debian-test` / user `support` | 2026-08-22 |
| Eski VM | `10.0.1.65` terk (CPU AVX yok) | 2026-08-18 |
| Önceki laptop | `10.0.1.100` Ubuntu + Prospera — ayrı ortam | 2026-08-18 |
| Prospera | Bu host’ta **yok** (temiz VM; remap zorunlu değil) | 2026-08-22 |
| Erişim URL | UI `http://10.0.10.52:3000` (plan) | 2026-08-22 |
| Stack | `mng_common` + `mng_apps` production; Ollama/Collabora **stub** (RAM) | 2026-08-18 |
| Domain oluşturma | **MngDomainUI** | 2026-08-06 |
| Domain adı (backend) | **`odak`** → DB `mng_odak`, realm `odak`, bucket `mng-odak` | 2026-08-06 |
| Display / admin kimlik | **Fatih’e göre** | 2026-08-06 |
| User / group modeli | **Online gibi** | 2026-08-06 |
| Veri dump kaynağı | Odak VPN → test `192.168.20.20` | 2026-08-06 |
| Dump’ta `@users` / `@groups` | **Hariç** | 2026-08-06 |
| LDAP / AD | **Kapalı** | 2026-08-06 |
| SSH | `support@10.0.10.52` (docker grubu, NOPASSWD sudo; parola `!sup1!*?`) | 2026-08-22 |

---

## 5. Prospera ile birlikte yaşam

| Kural | Uygulama |
|-------|----------|
| Ayrı Docker ağı | `mng_common_mng_network` vs `prospera_prospera-net` |
| Ayrı veri | Kendi Mongo / Redis / Postgres / MinIO; ortak volume yok |
| Host port remap | [DOCKER.md](./DOCKER.md) tablosu |
| Duplicate servis yok | MonitraNG Portainer/Nginx/GitLab kapalı; Ollama/Collabora stub |
| Entegrasyon (sonra) | HTTP API; ağları birleştirmeyin |

---

## 6. Açık / sonraya bırakılanlar

1. Fatih display name, admin email, domain admin username — DomainUI anında ([DOMAIN.md](./DOMAIN.md)).
2. Ortak reverse proxy (hostname ile 80/443 paylaşımı) — şimdilik UI `:3000`.
3. TLS / gerçek DNS.
4. Ollama + Collabora’yı bu host’ta açmak (RAM uygun olunca).
5. Seed paketi içeriği — Faz 7.
6. Prospera ↔ MonitraNG API entegrasyonu — bugünün işi değil.

---

## 7. Riskler

| Risk | Etki | Önlem |
|------|------|--------|
| Host port çakışması | Prospera veya MonitraNG kalkmaz | `docker-compose.fatih.yml` / `fatih.apps.yml` remap |
| 14 GiB RAM + Prospera | OOM / swap | Ollama/Collabora stub; OpenSearch 1g; izle |
| `/` 42 GB boş | Image build dolması | LVM’den genişlet (VG’de ~135 GB serbest) |
| Domain adı `odak` vs Fatih display | Operasyonel | Backend ad / görünen ad ayrımı |
| Dump’ta users/groups | Login bozulur | mongorestore `--nsExclude` |
| Secret’ların git’e yazılması | Güvenlik | Yalnız sunucu `.env` |

---

## 8. Bilinçli dışı bırakılanlar

- Odak production’a yazma
- monitrang.com online sunucusuna müdahale
- Prospera yığınını durdurma / portlarını alma
- GitLab Runner birincil deploy
- `10.0.1.65` üzerinde devam
