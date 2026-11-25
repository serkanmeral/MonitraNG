# Fatih Home — Kurulum checklist

Uygulama sırasında işaretlenir. Ayrıntılar ilgili dokümanlarda.

**Hedef:** `support@10.0.10.52` (temiz Debian 13 VM). Önceki `10.0.1.100` ayrı ortam; `10.0.1.65` geçersiz.

## Ön koşullar

- [x] Sunucu erişimi (`support@10.0.10.52`, parola `!sup1!*?`) — [access.md](./access.md)
- [x] Docker + Compose kurulu; `support` docker grubunda + NOPASSWD sudo (29.7.2 / v5.5.0, 2026-08-22)
- [x] CPU AVX / x86-64-v2 — Xeon E5-1620 v4 (2026-08-22)
- [x] Karar tablosu — temiz VM (Prospera yok) — [DEPLOY_PLAN.md](./DEPLOY_PLAN.md)
- [x] Repo `/home/support/MonitraNG` (GitHub `main` shallow clone, 2026-08-22)
- [x] Disk `/` yeterli (~218 GB boş; LVM genişletme gerekmedi)

## Altyapı (`mng_common`)

- [x] `.env` + `FATIH_KEYCLOAK_HOSTNAME=10.0.10.52`
- [x] `docker-compose.fatih.yml` (GitLab/Nginx/Portainer kapalı; Redis host `16379`)
- [x] `docker compose up -d` sağlıklı (2026-08-22)
- [x] `mng_common_mng_network` mevcut
- [x] Mongo / Redis / RabbitMQ / Keycloak / MinIO / OpenSearch / Seq HTTP OK
- [ ] Mosquitto / Node-RED healthcheck — bilinen fail (bloke değil)
- [x] Prospera yok (temiz VM; birlikte yaşam N/A)

## Uygulamalar (`mng_apps`)

- [x] `.env` (`.env.fatih.example` + Odak LICENSE master key, 32 karakter)
- [x] `production.yml` + `fatih.apps.yml` build + up (2026-08-22)
- [x] Gateway / Keeper health (`:5040` / `:5001` HTTP 200)
- [x] UI: http://10.0.10.52:3000
- [x] DomainUI: http://10.0.10.52:3001
- [x] `KEYCLOAK_CLIENT_SECRET` — master realm `mng-keeper-admin` (2026-08-22; compose recreate)
- [x] `mngworkflow-worker` — `workflow.resume` kuyruğu declare + restart OK

## Domain & kimlik

- [ ] DomainUI ile **`odak`** oluşturuldu — [DOMAIN.md](./DOMAIN.md)
- [ ] Keycloak realm `odak` Active
- [ ] Mongo `mng_odak` mevcut
- [ ] User/group online modeli — [USERS_AND_DATA.md](./USERS_AND_DATA.md)
- [ ] Login smoke OK

## Veri (Odak slim dump)

- [ ] VPN + Odak test erişimi
- [ ] Slim dump — [DATABASE.md](./DATABASE.md)
- [ ] Restore (`@users`/`@groups` hariç)
- [ ] Seed — [SEED.md](./SEED.md)

## Kapanış

- [ ] Checklist güncel
- [ ] Smoke: login + UI
