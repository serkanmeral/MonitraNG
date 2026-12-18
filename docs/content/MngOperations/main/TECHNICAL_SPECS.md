---
title: "MngOperations Technical Specs — Haftalık brifing"
category: "specs"
tags: ["operations", "api", "weekly-briefing"]
service: "MngOperations"
language: "tr"
---

# MngOperations Technical Specs

Bu dosya haftalık brifing uçlarını yazar. MngOperations üzerindeki proje, iş ve çalışma alanı uçları burada listelenmez.

Gateway öneki: `/operations`. Doğrudan servis kapısı `5086`.

Yetki: çağıran yönetici, admin, `Yonetim`, `admins` veya `managers` grubunda olmalıdır. Diğer çağrılar `403` döner.

## POST /api/v1/reports/weekly-briefing/dispatch

Teknoloji Ofisi sunumunu üretir, hafta klasörüne yazar. `sendMail=true` ise Teknoloji Ofisi grubunun aktif üyelerine postalar.

| Alan | Tip | Zorunlu | Açıklama | Varsayılan | Örnek |
|------|-----|---------|----------|------------|--------|
| `sendMail` | boolean (query) | Hayır | `true` ise posta gider. | `true` | `false` |

Gövde yoktur.

### Yanıt 200

| Alan | Tip | Açıklama | Örnek |
|------|-----|----------|--------|
| `resourceId` | string | Belge kimliği. | `379da33d-efc6-49d7-a3df-edf07ad3844a` |
| `weekLabel` | string | Pazartesi–cuma etiketi. | `14–18 Aralık 2026` |
| `link` | string | Arayüzdeki belge bağlantısı. | `https://app.ankarabt.com/apps/document-intelligence/r/{resourceId}` |
| `closedCount` | number | Kapanan iş sayısı. | `28` |
| `points` | number | Kapanan işlerin puanı. | `155` |
| `previousPoints` | number | Önceki haftanın puanı. | `149` |
| `carryingCount` | number | Üzerinde çalışılan iş sayısı. | `13` |
| `recipientCount` | number | Gruptaki e-posta sayısı. Posta gitmese de doludur. | `8` |
| `mailSent` | boolean | Posta kabul edildiyse `true`. | `false` |

## POST /api/v1/reports/weekly-briefing/management

Yönetim sunumunu üretir. Gövde, hazır ofis sunumlarının bölümleridir. Bugün tek bölüm Teknoloji Ofisi’dir.

| Alan | Tip | Zorunlu | Açıklama | Varsayılan | Örnek |
|------|-----|---------|----------|------------|--------|
| `sendMail` | boolean (query) | Hayır | `true` ise posta gider. | `false` | `true` |
| `onlyTo` | string (query) | Hayır | Tek e-posta. Doluysa Yönetim grubu yerine yalnız bu adres kullanılır. Boşluk ve virgül kabul edilmez. | boş | `kisi@ankarabt.com` |

Gövde yoktur. Yanıt alanları dispatch ile aynıdır.

## Hatalar

| Kod | Ne zaman |
|-----|----------|
| 401 | Oturum yok. |
| 403 | Çağıran brifing üretemez. |
| 404 | Teknoloji çalışma alanı bulunamadı. |
| 409 | Brifing kapalı veya grupta e-posta yok. |
| 500 | Yönetim klasörü ayarsız veya saat dilimi yok. |
| 502 | Belge servisi veya posta kabul etmedi. |
