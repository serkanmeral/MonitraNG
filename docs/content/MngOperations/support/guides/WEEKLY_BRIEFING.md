---
title: "Haftalık brifing"
category: "guides"
tags: ["operations", "briefing", "ankarabt", "pptx"]
service: "MngOperations"
language: "tr"
---

# Haftalık brifing

AnkaraBT yönetim brifingi, ofis sunumlarının birleşimidir. Her ofis kendi dosyasını üretir. Yönetim dosyası bu dosyaların bölümlerini taşır. Bugün hazır olan tek ofis Teknoloji Ofisi’dir.

Üretim MngOperations içindedir. Belge, Belge Zekâsına yazılır. Posta MngNotifier üzerinden gider. Zamanlayıcı yalnız Teknoloji gönderimini çağırır.

## Teknoloji sunumu

Dosya adı `Haftalık üretim {hafta}`. Belge numarası `HBR-URETIM-{yyyyMMdd}`.

Sayfalar: kapak, giriş, sayılar, kişiler, çalışma alanları, kapanan işler, üzerinde çalışılanlar, gelecek hafta.

Sayı, işi kapatan kişiye yazılır. Reddedilen iş toplam puana ve kapanan sayıya girmez; satırda durur. Açık stok bugünkü stoktur, geçen haftayla kıyaslanmaz. Önceki hafta, bir önceki pazartesi 00:00 ile o cuma 17:30 İstanbul arasındadır. Rapor haftanın ortasında üretilse de önceki taraf tam haftadır.

Teknoloji ön ekleri: HEY, CIT, TDH, TTE, CAY, PWP, PTTERP, TAKP, TYEM, TTRN, SUAS, TEDAS. TAS bu sunuma girmez.

Üzerinde çalışılanlar `in_progress` durumundadır. Bu satırların puanı hafta toplamına eklenmez.

Gelecek hafta sayfası her sunumdadır. Pencere bir sonraki pazartesiden pazara kadardır. Doğum gününde yaş yazılmaz. İş yıl dönümünde `N. yıl` yazılır. Kayıt `izin_personel` kartındadır. Kart, `keeperKisiId` ile Teknoloji Ofisi üyesinin `userId` veya `keycloakUserId` değerine bağlanır. Ayrılmış kart ve çıkış tarihi dolu kart atlanır. Eşleşme yoksa sütun `Gelecek hafta yok.` der.

## Yönetim sunumu

Dosya adı `Yönetim brifingi {hafta}`. Belge numarası `HBR-YONETIM-{yyyyMMdd}`.

Sayfalar: yönetim kapağı, ofis özeti, sonra her hazır ofisin gövdesi. Ofis kapağı tekrarlanmaz. Özet satırında kapanan iş, puan, önceki haftanın puanı ve süren iş vardır. Sunumu olmayan ofis için boş sayfa açılmaz.

İzin, zimmet ve CRM bu dosyada yoktur.

## Klasör

Kök `Haftalık Brifing` (`ec79702c-591e-4b5f-aaa3-03855906cf5e`).

| Klasör | Kimlik | Kim görür |
|--------|--------|-----------|
| Teknoloji Ofisi | `6cb4c14b-a5b4-4f93-bb62-7d8d8d97345b` | Teknoloji Ofisi |
| Haftalık üretim | `9780988f-848b-4654-bfbf-9024819290b5` | Üst klasörden |
| Yönetim | `037594ce-2177-4b2c-82d6-b513dca95dac` | Yonetim |
| Şablonlar | `2ce4b1c0-ccac-46c3-bfa4-6f14fec29094` | Yonetim |

Hafta klasörü üretim sırasında yoksa açılır. Aynı addaki dosya silinip yeniden yazılır. Yeni yazım belge kimliğini değiştirir. Eski bağlantı açılmaz.

Açmak için görüntüleme ve indirme birlikte gerekir.

## Posta

Konu, ofis sunumunda `Teknoloji Ofisi · {hafta}`, yönetim sunumunda `Yönetim · {hafta}` olur. Gövde kapanan işi, puanı ve geçen haftayı söyler. Bağlantı `https://app.ankarabt.com/apps/document-intelligence/r/{kimlik}` adresidir. PPTX ek olarak gider.

Teknoloji alıcıları, Keeper grubu `Teknoloji Ofisi` içindeki aktif üyelerin e-postalarıdır. Yönetim alıcıları `Yonetim` grubudur. `onlyTo` doluysa posta yalnız o adrese gider.

## Zaman

Teknoloji işi `weekly-briefing-teknoloji`. Çağrı `POST http://mngoperations:5086/api/v1/reports/weekly-briefing/dispatch`. Cron `0 30 14 ? * FRI`. Zamanlayıcı saati UTC’dir. Bu ifade İstanbul’da cuma 17:30’dur. İş çalışınca sunum o ana kadar yeniden hesaplanır.

Yönetim gönderiminin zamanlanmış işi yoktur.

## Ayar

`MngOperationsSettings:WeeklyBriefing`

| Alan | AnkaraBT değeri |
|------|-----------------|
| `Enabled` | `true` |
| `UiBaseUrl` | `https://app.ankarabt.com` |
| `DocumentBaseUrl` | `http://mngdocument:5095` |
| `GroupName` | `Teknoloji Ofisi` |
| `ProductionFolderId` | `9780988f-848b-4654-bfbf-9024819290b5` |
| `ManagementGroupName` | `Yonetim` |
| `ManagementFolderId` | `037594ce-2177-4b2c-82d6-b513dca95dac` |

## Uçlar

Ayrıntılı alanlar [teknik belirtim](../../main/TECHNICAL_SPECS.md) içindedir.

- `POST /operations/api/v1/reports/weekly-briefing/dispatch?sendMail=true`
- `POST /operations/api/v1/reports/weekly-briefing/management?sendMail=false`
