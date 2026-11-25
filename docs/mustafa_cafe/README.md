# Mustafa Cafe — Kurulum ortamı

**Ortam:** `192.168.1.42`  
**Kullanıcılar:** `root`, `proline`  
**Şifre:** `Toor123!` (her iki hesap)  
**Durum:** Envanter alındı (2026-09-30). Debian 13, Docker 29.8.1 kurulu; yığın henüz yok. Günlük SSH `proline`. Tenant backend adı **`proline`**. Plan: [DEPLOY_PLAN.md](./DEPLOY_PLAN.md)

| Doküman | İçerik |
|---------|--------|
| [current_status.md](./current_status.md) | Nerede kalındı (2026-09-30 akşam) |
| [DEPLOY_PLAN.md](./DEPLOY_PLAN.md) | Fazlar, doğrulanan durum, açık kararlar |
| [access.md](./access.md) | SSH, kullanıcılar, şifre |
| [CREDENTIALS.md](./CREDENTIALS.md) | Adres, kullanıcı, şifre özeti |

## Hızlı erişim

```bash
ssh proline@192.168.1.42
```

Parola: `Toor123!`  
`root` ile SSH parola girişi kapalı. Root için `proline` oturumunda `su -`.
