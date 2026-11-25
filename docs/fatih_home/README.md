# Fatih Home — Deployment

**Ortam (güncel):** `10.0.10.52` · hostname `debian-test` · kullanıcı `support` / `!sup1!*?`  
**Paylaşım:** Temiz VMware VM — Prospera yok  
**Model:** monitrang.com **online** deploy akışına benzer (DomainUI → user/group → dump hariç kimlik → seed)  
**Tenant domain adı (backend):** `odak`  
**Erişim:** http://10.0.10.52:3000 (UI) · http://10.0.10.52:3001 (DomainUI)

Önceki host: `10.0.1.100` (Ubuntu + Prospera). Terk: `10.0.1.65` (Debian QEMU, AVX yok).

| Doküman | İçerik |
|---------|--------|
| [access.md](./access.md) | SSH, sunucu envanteri, Docker hazırlık |
| [CREDENTIALS.md](./CREDENTIALS.md) | Altyapı URL / kullanıcı / şifre |
| [DEPLOY_PLAN.md](./DEPLOY_PLAN.md) | Fazlar, karar tablosu, riskler |
| [CHECKLIST.md](./CHECKLIST.md) | Adım adım doğrulama listesi |
| [DOCKER.md](./DOCKER.md) | `mng_common` + `mng_apps`, env, ağ, sıra, Prospera port haritası |
| [DOMAIN.md](./DOMAIN.md) | DomainUI ile `odak` (Fatih kimlik alanları) |
| [USERS_AND_DATA.md](./USERS_AND_DATA.md) | Online benzeri user/group politikası |
| [DATABASE.md](./DATABASE.md) | Odak VPN → slim mongodump / restore (online exclude) |
| [SEED.md](./SEED.md) | Dump sonrası seed işlemleri |
| [remote_prompts/](./remote_prompts/) | Odak dump Cursor prompt’ları |

## Hızlı akış

```text
1. SSH + Docker hazır          → access.md
2. Repo sync + mng_common up   → DOCKER.md
3. mng_apps (production + fatih.apps) → DOCKER.md
4. DomainUI → odak (Fatih)     → DOMAIN.md
5. User / group (online model) → USERS_AND_DATA.md
6. Odak slim dump              → DATABASE.md / scripts/fatih_home/dump-mng-odak-slim.ps1
7. Seed + smoke                → SEED.md + CHECKLIST.md
```

## İlişkili referanslar

- Online örnek: `docs/monitrang/deploy/mngonline/`
- Lokal (farklı user yolu): `docs/monitrang/deploy/local/`
- DomainUI form: `docs/odak/domain/DOMAIN_OLUSTURMA.md`
