# Personel izin — bağlam ve erişim

Son güncelleme: 4 Kasım 2026.

Bu dosya, personel izin yönetimi planına başlamadan önce okunan platform yapılarını ve üzerinde çalışılacak sunucuyu hatırlamak içindir. Kilitlenen ilk değerler [personel_izin_plani.md](./personel_izin_plani.md) dosyasındadır.

Üzerinde çalışılacak sunucu **AbtAppServer** (`192.168.1.249`). `docs/ankarabt/dev/` altındaki app01 notları başka makinedir (`192.168.1.252`).

## Sunucu erişimi

Tam liste: [../../server/access.md](../../server/access.md). Bu dosya çalışan sistemin parolalarını içerir.

AbtAppServer yerel ağdadır. Dışarıdan önce uzak sunucuya, oradan bu IP’ye geçilir.

| | |
|---|---|
| Uzak sunucu | `portal.ankarabt.com` |
| SSH portu | `7522` |
| Uzak kullanıcı | `abtapps` |
| Uzak parola | `AbtApps2016!?` |
| Uzak komut | `ssh -p 7522 abtapps@portal.ankarabt.com` |
| AbtAppServer IP | `192.168.1.249` |
| Kullanıcı | `abt` |
| Parola | `Abt123` |
| Komut | `ssh abt@192.168.1.249` |
| Uygulama adresi | `https://app.ankarabt.com` (`docs/ankarabt/development_roadmap.md`) |

Aynı ağdaki diğer makineler: Hyper-V `192.168.1.250`, DC01 `192.168.1.254`, mail `192.168.1.253`, app01 `192.168.1.252`. Ayrıntı ve parolalar `access.md` içindedir.

## DataGateway dataset

Tenant verisi `mng_{domain}` Mongo veritabanındadır. Şema ve satır ayrıdır.

| İş | Yol |
|---|---|
| Şema | `/api/v1/datasets` |
| Satır | `/api/v1/data/{datasetName}` |
| Ön tanımlı sorgu | `POST /api/v1/data/{dataset}/queries/{queryName}` |

Dataset tanımı ad, kategori, `forceSchema`, `logging`, `publishMode`, alanlar, validasyonlar, sorgular, indeksler ve izinlerden oluşur. `forceSchema: true` iken şemada olmayan alan yazılamaz. İzin boşsa herkes erişir; doluysa JWT gruplarıyla kesişir. Şema silinince koleksiyon ve veri durur.

Alan tipleri: `text`, `number`, `bool`, `datetime`, `object`, `relation`, `persons`, `personGroups`, `incremental`, `file`, `select`, `computed`.

- `relation` başka dataset’in `__dataId` değerini tutar; okumada lookup ile açılır.
- `persons` ve `personGroups` kimlik saklar, MngKeeper’dan zenginleşir.
- `incremental` sayacı `@__counters` koleksiyonundadır.
- `file` içeriği MinIO’dadır; kayıttaki değer yol ve dosya bilgisidir.

Kaynak: `docs/content/MngDataGateway/main/TECHNICAL_SPECS.md`, `docs/content/MngDataGateway/support/guides/ROADMAP_MngDataGateway.md`.

## OC çalışma alanı

MngOperations kendi veritabanını açmaz. `op_*` kayıtları DataGateway’dedir. Tanım ekranları şemayı doğrudan DG’ye yazar. İş kaydı, yorum, aktivite ve zaman çizelgesi MngOperations üzerinden gider. `op_*` izinleri boştur; kim ne görür MngOperations’ta çözülür. Olaylar `oc.events` üzerinden yayınlanır.

Çalışma alanı `op_workspaces` kaydıdır. Kodu `WS-0004` biçimindedir. Tip ekip, servis masası, operasyon veya proje olabilir. İş kodu önek ve biçim alandadır; sırayı MngOperations üretir. Görme ve düzenleme grupları boşsa domaindeki herkes görür ve iş açar.

Gövde: iş tipleri, durumlar, durum akışı, alanlar, formlar, profiller, panolar, etiketler, kurallar, SLA, bildirim, otomasyon, zamanlanmış iş. Paket bu gövdeyi kurar. Katalogdaki ilk paket `software` `1.0.0`dır. Stok-depo ile demirbaş-zimmet ayrı paket olarak planlanmıştır. İzin paketi de plandadır; gövdesi henüz yazılmamıştır (`docs/odak/operationcore/OC_WORKSPACE_CREATION_PLAN.md`).

Kütüphane Belge Zekâsında bir klasördür. Projeye bağlıysa proje klasörü, değilse `Dökümanlar / Operasyon / {ad}` kullanılır. Kimlik `diFolderId` alanındadır. İş kaydı dosya taşımaz; belge kimliğini tutar.

Çalışma alanı dataset’leri: `op_workspaces`, `op_states`, `op_state_flows`, `op_rules`, `op_priorities`, `op_work_item_types`, `op_fields`, `op_forms`, `op_profiles`, `op_boards`, `op_labels`, `op_work_items`, `op_comments`, `op_activities`, `op_links`, `op_work_item_timelines`, `op_notifications`, `op_notification_policies`, `op_sla_policies`, `op_dashboards`, `op_saved_filters`, `op_reports`, `op_work_item_schedules`, `op_workspace_automations`, `op_tags`, `op_workspace_folders`.

Kaynak: `docs/odak/operationcore/mngoperations/ARCHITECTURE.md`, `DG_INTEGRATION.md`, `datasets/README.md`.

## Belge Zekâsı (DI)

MngDocument tek kaynak ağacı kullanır. Kök kayıt `dm_resources` üzerindedir. Tip `folder`, `markdown` veya `file` olur. Üst klasör `parentId`, ata zinciri `ancestorIds` ile tutulur. Markdown içeriği Mongo’da, yüklenen dosya DataGateway `file` alanı üzerinden MinIO’dadır.

Yetki klasör ve grup bazlıdır; alt kayıtlar miras alır. Sürüm `dm_resource_versions`, iş kaydı bağı `dm_resource_links` üzerindedir. Şablon, antet, üretim sayacı ve parametre stüdyosu `dm_document_templates`, `dm_letterheads`, `dm_generation_counters` ve `dm_data_sources` ile yürür. Rapor çalıştırmasından belge üretmek bu hatta bağlanır.

Kaynak: `docs/odak/document_intelligence/MonitraNG_Document_Intelligence_Planning.md`, `datasets/documentintelligence_datasets_phase1.json`, `DEVAM.md`.

## Dinamik form

İki ayrı motor vardır. Ortak form motoru yoktur.

| | Automated Forms | OC form |
|---|---|---|
| Tanım | `@automated_forms` | `op_forms` + `op_fields` |
| Hedef | Seçilen dataset | `op_work_items` |
| Çalışma | UI doğrudan DG CRUD | MngOperations form bağlamı |
| Yerleşim | `formConfig.fieldOrder`, `fieldLayout`, gruplar | `layout.sections`, alan davranışı, geçişte zorunlu alan |
| Ekran | `/apps/automated-forms/view/{formCode}` | Pano, yeni iş, profil |

Automated Forms liste, oluşturma, düzenleme ve silme verir. OC formu durum geçişine, alan politikasına ve çalışma alanı yetkisine bağlıdır.

Kaynak: `docs/odak/dynamicforms/MEVCUT_DURUM.md`, `README.md`.

## Dinamik raporlama

Rapor tanımı `@reporting_reports` ve `@reporting_categories` dataset’lerindedir. Tasarımcı tanımı yazar, çalıştırıcı aynı tanımı işletir.

Akış: parametreler filtreye dönüşür, satırlar dataset sorgusundan gelir, satır açılınca bağlı dataset sekmeleri dolar, özet `POST /aggregate` ile hesaplanır. Sütundan başka rapora link, CSV ve Excel çıktısı vardır. İstenirse aynı çalıştırma Belge Zekâsı şablonuna gider. Rapor parametrelerinin Automated Forms ile çizilmesi ve çoklu rapor panosu henüz yapılmamıştır.

Kaynak: `docs/odak/reporting_services/README.md`, `PLAN.md`.
