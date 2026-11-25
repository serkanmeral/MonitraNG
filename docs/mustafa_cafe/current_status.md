# Mustafa Cafe — çalışma durumu

## Son Çalışılan Konu

`192.168.1.42` (Mustafa Cafe) üzerine MonitraNG kurulumu. Yığın ve domain `proline` ayakta.

## Nerede Kalmıştık

Kurulum ve veri aktarımı bitti (2026-10-01). Domain `proline` Active: Mongo `mng_proline`, Keycloak realm `proline`, MinIO `mng-proline`. Slim `mng_odak` dump `mng_proline` içine yazıldı (13603 belge). Tek kullanıcı `proline_admin`. İlave kullanıcılar sonra.

Başlangıç: bu dosya, sonra [DEPLOY_PLAN.md](./DEPLOY_PLAN.md).

## Tamamlanan İşler

- Erişim kaydı: `docs/mustafa_cafe/` (`README`, `access`, `CREDENTIALS`, `DEPLOY_PLAN`)
- Sunucu doğrulandı (2026-09-30): Debian 13, hostname `debian`, 14 CPU, 15 GiB RAM, diskte yaklaşık 424 GB boş
- SSH `proline@192.168.1.42` / `Toor123!` çalışıyor
- Root SSH parola ile kapalı; `proline` oturumunda `su -` + `Toor123!` çalışıyor
- Docker Engine 29.8.1 ve Compose v5.5.1 kurulu, servis `active`, konteyner yok
- Socket `root:docker` `660`; `docker` grubu boş; `proline` sudoers’ta değil
- Backend domain adı kilitlendi: **`proline`** → Mongo `mng_proline`, realm `proline`, bucket `mng-proline`

## Devam Eden İşler

Veri `mng_proline` içinde. İlave kullanıcı yok. MinIO dosyaları dump’ta yoktu.

## Sonraki Adımlar

1. `proline_admin` ile http://192.168.1.42:3000 login smoke.
2. İlave kullanıcılar ayrıca.
3. MinIO / doküman dosyaları gerekirse ayrı seed.

## Önemli Notlar

- Günlük SSH kullanıcısı `proline`. Root işi yerel `su` ile. Root SSH açma.
- Linux kullanıcısı `proline` ile Keeper domain `proline` aynı yazılır; biri OS hesabı, diğeri tenant.
- Bağlantı düşebilir. İlk denemede host yoktu; sonra ping 108–241 ms. Uzun build için `tmux`. Kopunca aynı fazın sağlık kontrolünden devam.
- Production Odak ve monitrang.com online sunucusuna yazılmaz.
- Parolalar `access.md` ve `CREDENTIALS.md` içinde düz metin.

## Son Güncelleme

2026-10-01 — Slim `mng_odak` dump, `mng_proline` içine restore edildi (13603 belge, 0 hata). `domainId` `proline`. Kullanıcı hâlâ yalnız `proline_admin`.
