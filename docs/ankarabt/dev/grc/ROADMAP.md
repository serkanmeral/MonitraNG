# GRC — yol haritası

**Tarih:** 21 Aralık 2026  
**Güncelleme:** 25 Aralık 2026  
**Durum:** GRC-0 … GRC-5 yerel Docker Desktop üzerinde kuruldu. Süreç kartında akış çizimi, süreç kütüphanesi ve süreç öneri paneli yerelde duruyor. Öneri kabulü aynı adlı kontrolü ikinci kez açmaz. Kullanıcı incelemesi sürüyor. Ofis taşıması bu commit sonrası kod yenilemesiyle bakılır. Oturum durumu [current_status.md](./current_status.md) içindedir. Kalan şartname işleri [GAP_ROADMAP.md](./GAP_ROADMAP.md) içindedir.  
**Hedef:** MonitraNG üzerinde kurulabilen genel bir GRC ürünü. İç kontrol, iç denetim, risk, KVKK envanteri ve süreç kaydı aynı çekirdekte durur. Sözlükler konfigüre edilir. İlk kurulum yerel Docker Desktop üzerindeki `abt` alanındadır. Ofis taşıması dilim kabulünden sonra yapılır.

Bu belge ürün sınırı, kilitli şema ve taşıma haritasıdır. Uygulama kodu bu belgeyle yazılmaz. Bir dilim ancak siz “kodla” dedikten sonra yazılır.

Kaynak şartname: [Teknik_Şartname.pdf](./Teknik_Şartname.pdf). Şartname BKM ihale dilindedir. Bu yol haritası genel üründür. BKM SQL göçü, BKM skor formülü ve ihale ticari maddeleri ayrı iştir.

Yeni motor yazılmaz. Dataset, ilişki, kişi, doğrulama, liste, aggregate, grafik, grup yetkisi, zamanlayıcı, bildirim, DI ve MngLLM yerinde kullanılır.

Bir dilim bitmeden sonrakine geçilmez. Kurulum betiği ancak o dilimin şeması yazıldıktan ve kullanıcı çalıştırmayı istedikten sonra hedef ortama gider. İlk hedef yerel Docker Desktop’tır. AbtAppServer, yerel kabulden sonra gelir.

Kategori adı: `GRC`. Dataset öneki: `grc_`. GRC dataset’lerinde `logging: self` açıktır. `permissions` boş bırakılmaz; boş yetki DataGateway’de herkese açılır.

---

## 1. Kilitli kararlar

1. Ekranda “benim kayıtlarım” filtre, ön tanımlı sorgu veya aggregate ile gelir. Bu görünürlüktür. DataGateway satır ve sütun yetkisi ayrı konuşmadır. İlk dilimler görünürlük kademesiyle yürür.
2. Bulgu dataset’te yaşar. Operasyon Çekirdeği iş kaydı değildir. Kalıp Masraf’tır.
3. Aksiyon ayrı kayıttır. İç kontrolde de iç denetimde de böyledir. Bulgu durumu aksiyonlardan türer.
4. Süreç kayıttır. DI dokümanı ve risk/kontrol bağı vardır. Çizim tuvali süreç kartındadır. Ayrı iş akışı motoru yoktur.
5. KVKK ilk sürümü envanter, veri işleme faaliyeti, aktarım ve veri işleyendir. Başvuru, ihlal ve imha sonraki dilimdedir.
6. Ürün genel GRC’dir. Sözlükler konfigüre edilir. BKM kırılımı sonra yüklenir.
7. İç kontrol yapay zekâsı ilk teslimdedir. Yalnız iç kontrol içindir. En fazla 20 kişi kullanır. Omurga Ollama + Qwen’dir. Kalite bandı `qwen2.5:7b`. Çağrı MngLLM üzerinden gider.
8. Yapay zekâ öneri üretir. Bulgu, kontrol veya aksiyonu kendisi açmaz. Kaydı kişi kabul eder.
9. İç kontrol ve iç denetim ayrı dataset kullanır. İki ekip grup yetkisiyle ayrılır.
10. Yaşam durumu **Açık / Kısmen Kapalı / Kapalı** kalır. Gecikme ayrı bayraktır.
11. Risk etki puanı ayrı dataset’tedir. Etki sınıfı sözlükten gelir. Doğal risk = maksimum etki × sıklık. Kalan risk = maksimum kalan etki × kalan sıklık.
12. Risk aksiyonu ayrı dataset’tedir. Alanlar ve gecikme kuralı bulgu aksiyonu ile aynıdır.
13. GRC dataset’lerinde `logging: self` açıktır. Son 50 hareket yetmezse ortak log veya hareket dataset’i eklenir.
14. İşten ayrılan veya mevkii değişen kişinin açık aksiyonunda sorumluluk boşalır. İş yöneticiye düşer. Bildirim gider.
15. İlk performans skoru: zamanında / gecikmeli / açık kayıtlar risk ağırlığı ile çarpılır. Ağırlıklar sözlüktedir.
16. Sayfalar profesyonel, şık, işlevsel ve kullanıcı dostudur. Yeterli açıklama taşır. Takvim, akış ve benzeri mevcut bileşenler uygun yerlere konur. Pilot dahil, düşünülmeden bırakılmış sayfa olmaz.
17. Dilim sırası: çekirdek → iç kontrol → iç denetim → risk → KVKK → yapay zekâ.
18. GRC-0 kurulur; menüde durmaz. İlk görünür pilot GRC-1 iç kontroldür.
19. Sözlük ve ayar otomatik formdur. Bulgu kartı, onay kutusu, dashboard, takvim, risk değerlendirme ve KVKK envanter kartı özel sayfadır.
20. Menü AnkaraBT altında GRC başlığıdır. Gruplar: `GRC İç Kontrol`, `GRC İç Denetim`, `GRC Risk`, `GRC KVKK`, `GRC Uyum`. `Yonetim` hepsini görür.
21. İlk kurulum demo sözlük ve birkaç örnek süreç, kontrol, bulgu, aksiyon ile açılır. BKM verisi yüklenmez.

Dilim şemasında ayrıca kilitlenenler bölüm 9’dadır.

---

## 2. Bugün platformda olan

| Parça | GRC’de karşılığı |
|---|---|
| Dataset, ilişki, kişi, artan numara, doğrulama | Bulgu, aksiyon, risk, puan, süreç, kontrol, KVKK kayıtları |
| `logging: self` | Kullanıcı bazlı tarihçe |
| Automated Forms, liste, arama, CSV | Sözlük ve ayar ekranları |
| Dashboard, widget, rapor | Özet, skor, dönem çıktısı |
| Side menü ve grup yetkisi | İç kontrol, iç denetim, risk, KVKK ayrımı |
| Keeper, LDAP, `org_mevkiler` | Sorumlu, yönetici, birim |
| DI klasör, sürüm, `kind=evidence` | Kanıt ve süreç dokümanı |
| Masraf onay gelen kutusu | Kapanış ve risk kabulü için örnek |
| Notifier + Scheduler | Atama, yaklaşan tarih, gecikme, dönem raporu |
| MngLLM + Ollama | İç kontrol önerisi |
| Takvim, akış, org tuvali | K11 sayfalarında uygun yer |

Satır yetkisi motoru yoktur. Aggregate ve ön tanımlı sorgu uçlarında dataset `read` kontrolü ayrıca doğrulanır. Bu, GRC kaydından ayrı bir DG işidir.

Dataset `permissions` yoksa okuma, yazma ve silme herkese açıktır. GRC kaydı bu yüzden grup listesi taşır.

Yerel Docker Desktop yığını 21 Aralık 2026’da ayaktadır. Alan `abt`. Gateway `http://localhost:5040`. Keeper, DataGateway, Mongo, MinIO, DI, Scheduler, Notifier ve MngLLM çalışır. `qwen2.5:7b` yüklüdür. GRC-0 … GRC-5 dataset, grup ve menü yerelde kuruludur. AnkaraBT menü başlığı `ankarabt` durur. DI kökü `Dökümanlar` durur. Ayrıntı [current_status.md](./current_status.md) içindedir.

Yerel arayüz `.env` dosyası 21 Aralık 2026 akşamı `http://localhost:5040` gateway’ine bakar. Bu satırı kullanıcı yönetir.

---

## 3. Ortak çekirdek

```text
Keeper grupları + org_mevkiler
        │
Sözlükler · Süreç kaydı · Kontrol · DI klasörü
        │
Bulgu / Risk / KVKK kayıtları
        │
Aksiyon · Kanıt · Onay kutusu
        │
Filtre · Dashboard · Rapor · Bildirim
```

| Kayıt | Rol |
|---|---|
| Sözlük | Risk seviyesi, durum, konu, denetim, etki sınıfı, matris, KVKK listeleri |
| Süreç | Kayıt + DI dokümanı; süreç–süreç ilişkisi |
| Kontrol | Süreç ve riske bağlanır |
| Bulgu | Üst kayıt; durum aksiyonlardan türer |
| Aksiyon | Sorumlu, hedef tarih, kanıt, kapanış talebi, gecikme bayrağı |
| Risk | Kütük kaydı |
| Risk puanı | Etki sınıfı bazında doğal ve kalan puan |
| KVKK faaliyet / envanter / işleyen / aktarım | İlk sürüm envanteri |

Bulgu durumu: bütün aksiyonlar kapalıysa **Kapalı**, bir kısmı kapalıysa **Kısmen Kapalı**, aksi halde **Açık**. Hedef tarihi geçen açık aksiyon gecikmeli sayılır. Gecikme günü sorgudan gelir. Yönetici bu sayıyı ilk sürümde ezmez.

Kapanış: sorumlu talep eder, kanıt yükler, onaycı onaylar, sonra durum değişir. Ham durum yazılmaz.

Sözlük iskeleti, aksi yazılmadıkça aynıdır: `kod`, `ad`, `sira`, `durum` (`acik` / `kapali`). Otomatik form.

---

## 4. Sayfa ölçüsü

Otomatik form sözlük ve ayar için durabilir. Bulgu kartı, onay kutusu, risk değerlendirmesi, KVKK envanteri ve dashboard düşünülmüş sayfadır.

Her sayfa açılmadan önce kim kullandığı, hangi iş için geldiği, ilk bakışta ne gördüğü, boş / hata / yetkisiz durumda ne yazdığı ve alan açıklamaları konuşulur.

| Bileşen | Yeri |
|---|---|
| Takvim | Aksiyon hedef tarihleri, yaklaşan ve geciken işler |
| Akış | Bulgu–aksiyon–onay zinciri; risk kabul adımları. Süreç çizimi süreç kartındadır |
| Organizasyon tuvali | Sorumlu ve birim |
| Dashboard | Risk seviyesi, gecikenler, skor |
| DI | Kanıt, süreç dokümanı |
| Onay kutusu | Kapanış, risk kabulü |

Eksik dilim menüde durmaz. Pilot yarım sayfa taşımaz.

---

## 5. Dilimler

### GRC-0 — Çekirdek

AnkaraBT altında GRC menü başlığı GRC-1’de açılır. GRC-0 grupları, sözlükleri, süreç ve kontrol dataset’lerini, DI klasörünü ve demo tohumu kurar. Tarihçe açık. Kanıt klasörü yer tutar.

Çıktı: yürüyen GRC kabuğu. Menüde durmaz. İlk görünür pilot GRC-1’dir.

Şema: bölüm 9.1.

### GRC-1 — İç kontrol

Bulgu ve aksiyon. Sözlük: risk seviyesi, konu, durum. Form, arama, CSV. Kapanış talebi, kanıt, onay kutusu. Durum türetme. Gecikme bayrağı. Sorumlu filtresi. Dashboard. Bildirim. Skor. Süreç ve kontrol bağı. Takvim: hedef tarihler. Akış: bulgu yaşamı.

Çıktı: iç kontrol bulgusu uçtan uca izlenir.

Şema: bölüm 9.2.

### GRC-2 — İç denetim

Ayrı bulgu, aksiyon ve sözlük. Denetim, bulgu grubu, öneri sözlüklerini İç Denetim yönetir. Birden fazla aksiyon, farklı birim, BT Uyum, denetçi açıklaması. Aynı onay, gecikme, filtre, dashboard. Konfigüre skor ağırlıkları. Aylık GMY ve sahip raporu. GMY org’dan çözülür.

Çıktı: iç denetim kendi yetkisiyle ayrı yürür.

Şema: bölüm 9.3.

### GRC-3 — Risk

Risk, risk puanı, kontrol ilişkisi. Tip, faaliyet, cevap, kabul seviyesi, matris sözlükleri. Max etki × sıklık. Kontroller sonrası puan tavanı. Faaliyete göre ek değerlendirme. Risk kabul onay kutusu. Risk aksiyonu. CSV. Yönetim dashboard’u.

Çıktı: risk kütüğü hesaplanır, kabul edilir, aksiyonu izlenir.

Şema: bölüm 9.4.

### GRC-4 — KVKK envanteri

Faaliyet, envanter, veri işleyen, aktarım. Sözlükler: kişi grubu, veri kategorisi, amaç, hukuki sebep, tedbir. Süreç, birim, sistem, tedarikçi bağları. Saklama süresi tanım olarak durur. Kayıt durumu: Taslak / Yayında. Envanter raporları.

Çıktı: kişisel veri işleme envanteri tutulur. İlgili kişi başvurusu bu dilimde yoktur.

Şema: bölüm 9.5.

### GRC-5 — İç kontrol yapay zekâsı

MngLLM öneri uçları. Girdi: süreç, kontrol, risk, bulgu. Çıktı: kontrol noktası, değerlendirme, aksiyon, rapor önerisi. Kabul paneli. En fazla 20 kişilik grup. GRC-1 bittikten sonra yazılır.

Süreç kartındaki öneri paneli süreç ve kontrol önerisini birlikte gösterir. Kabul edilen kontrol adı aynı süreçte zaten varsa yeni taslak açılmaz; mevcut kayıt işaretlenir.

Çıktı: şartnamedeki altı iç kontrol işi öneri ile desteklenir.

Şema: bölüm 9.6.

---

## 6. Dilim bağı

```text
GRC-0 çekirdek
   ├─ GRC-1 iç kontrol
   │     └─ GRC-5 yapay zekâ
   ├─ GRC-2 iç denetim
   ├─ GRC-3 risk
   └─ GRC-4 KVKK
```

GRC-2, GRC-3 ve GRC-4, GRC-1 bittikten sonra sırayla yürür. Yapay zekâ GRC-1’i bekler.

Kod sırası da budur. Bir dilim yerelde kabul edilmeden sonraki dilimin kodu yazılmaz.

---

## 7. Bu yol haritasında olmayanlar

| İş | Ne zaman |
|---|---|
| Süreç çizimi | Yerelde GRC-10 ile kuruldu. BPMN ve Visio sonra |
| KVKK başvuru, ihlal, imha, aydınlatma süreci, Hukuk incelemesi | Sonraki faz |
| DataGateway satır ve sütun yetkisi, maskeleme | Ayrı DG konuşması |
| BKM SQL ve kanıt göçü, BKM skor formülü | Ayrı proje |
| İhale SLA, ceza, kiralama maddeleri | Ticari iş |
| Konfigüre edilebilir dashboard | Şartname “mümkünse” der; mevcut tasarımcı yeter |
| Operasyon Çekirdeği iş kaydı olarak bulgu | Yok |
| Yapay zekânın kaydı kendisinin açması | Yok |
| Yerel demo kaydın ofise kopyalanması | Yok; ofiste aynı tohum yeniden yüklenir |
| Evden ofise Mongo / MinIO geri yazma | Yok |

---

## 8. Harita değerlendirmesi

21 Aralık 2026’da kilitlendi.

| Konu | Karar |
|---|---|
| Dilim sırası | Çekirdek → iç kontrol → iç denetim → risk → KVKK → yapay zekâ |
| İlk görünür pilot | GRC-1 iç kontrol. GRC-0 menüde durmaz |
| Sayfalar | Sözlük ve ayar otomatik form. Kart, onay, dashboard, takvim, risk değerlendirme, KVKK envanter kartı özel sayfa |
| Menü ve grup | AnkaraBT altında GRC. Beş GRC grubu. `Yonetim` hepsini görür |
| Tohum | Demo sözlük + örnek süreç, kontrol, bulgu, aksiyon |
| İlk ortam | Yerel Docker Desktop. Ofis, dilim kabulünden sonra |

---

## 9. Dilim şemaları

Ortak kurallar:

- Artan numara `incrementalOptions.format` ile yazılır. Başlangıç 1, adım 1.
- Çoklu ilişki `isArray: true` taşır.
- DI kimlikleri metin dizisidir; dosya alanı değildir.
- Birim ilk sürümde metindir. Org bağı sonraki iştir.
- Demo tohum BKM verisi taşımaz.

### 9.1 GRC-0 — çekirdek şema

Kilit: sözlük yalnız kontrol türü ve sıklığıdır. Süreç birimi metindir. Tohum sözlük, süreç ve kontroldür. Örnek bulgu GRC-1’dedir. Deneme için menüsüz otomatik form kurulur. Demo sahip `abt_admin` kişisidir.

#### Sözlükler

| Dataset | Demo tohum |
|---|---|
| `grc_kontrol_turleri` | Önleyici, Tespit edici, Düzeltici |
| `grc_kontrol_sikliklari` | İşlem anında, Günlük, Haftalık, Aylık, Çeyreklik, Yıllık |

| Alan | Tip | Not |
|---|---|---|
| `kod` | text | Zorunlu, tekil |
| `ad` | text | Zorunlu |
| `sira` | number | Liste sırası |
| `durum` | select | `acik` / `kapali` |

#### `grc_surecler`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `SRC-{0:D4}` |
| `ad` | text | Zorunlu |
| `ozet` | text | |
| `sahipId` | persons | Süreç sahibi |
| `birim` | text | Org bağı sonra |
| `ustSurecId` | relation → `grc_surecler` | Üst süreç |
| `etkilenenSurecIds` | relation, çoklu → `grc_surecler` | Birbirini etkileyen süreçler |
| `dokumanIds` | text, çoklu | DI kaynak kimlikleri |
| `durum` | select | `taslak` / `yayinda` / `arsiv` |

Tek kök zorunlu değildir. İndeks: `kod` tekil.

#### `grc_kontroller`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `KNT-{0:D4}` |
| `ad` | text | Zorunlu |
| `aciklama` | text | |
| `surecId` | relation → `grc_surecler` | Zorunlu |
| `turId` | relation → `grc_kontrol_turleri` | |
| `siklikId` | relation → `grc_kontrol_sikliklari` | |
| `sahipId` | persons | Kontrol sahibi |
| `seviye` | select | `birinci` / `ikinci` |
| `durum` | select | `taslak` / `yayinda` / `arsiv` |

Risk bağı GRC-3’te eklenir. İndeks: `kod` tekil, `surecId`.

#### DI

```text
Dökümanlar / GRC
 ├── Süreçler / {süreç kodu}
 └── Kanıtlar          ← GRC-1’de kullanılır
```

Süreç kaydı açılınca kendi klasörü oluşur.

#### Grup ve yetki

| Grup | GRC-0 |
|---|---|
| `Yonetim` | Tam yetki |
| `GRC Uyum` | Süreç ve kontrolü görür, düzenler |
| `GRC İç Kontrol`, `GRC İç Denetim`, `GRC Risk`, `GRC KVKK` | Kurulur; kendi dilimlerinde açılır |
| `admins` | Kurulum ve yönetim |

Menü satırı GRC-0’da yazılmaz. `disabled` satırı gizlemez; yönetici bütün menüyü görür.

Süreç, kontrol ve iki sözlük için otomatik form kurulur. Formun kendi menü anahtarı kapalıdır. Adres bilen `Yonetim` veya `GRC Uyum` formu açar. GRC-1 menüyü açınca sözlük formları menüye bağlanır.

#### Demo tohum

- Süreç: Satın alma, Erişim yönetimi, Yedekleme
- Her sürece 1–2 kontrol
- Satın alma ile Erişim yönetimi örnek ilişki
- Süreç ve kontrol sahibi: `abt_admin`
- BKM verisi yok

#### Bu dilimde olmayanlar

Bulgu, aksiyon, risk, KVKK, dashboard, onay kutusu, yapay zekâ, görünür menü.

### 9.2 GRC-1 — iç kontrol şema

Kilit: kapanış onaycısı bulgu sahibinin yöneticisidir; boşsa `GRC İç Kontrol`. Hatırlatma 7 gün ve 1 gün önce, hedef günü, gecikmede ertesi gün, sonra haftalıktır. Sorumlu **Bulgularım** sayfasını kullanır. Sayfalar: sözlük formu; liste, kart, onay, takvim, dashboard, Bulgularım.

Önek: `grc_ic_`. Grup: `GRC İç Kontrol`. Menü bu dilimde açılır.

#### Sözlükler

| Dataset | Demo tohum |
|---|---|
| `grc_ic_risk_seviyeleri` | Düşük, Orta, Yüksek, Kritik — skor ağırlığı burada durur |
| `grc_ic_konular` | Erişim, Süreç, Uyum, Operasyon |
| `grc_ic_bulgu_durumlari` | Açık, Kısmen Kapalı, Kapalı |
| `grc_ic_aksiyon_durumlari` | Açık, Kapanış talebi, Kapalı |
| `grc_ic_bildirim_ayarlari` | Hatırlatma günleri |

Risk seviyesi sözlüğüne `agirlik` sayısı eklenir.

#### `grc_ic_bulgular`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `ICK-{0:D4}` |
| `ozet` | text | Zorunlu |
| `aciklama` | text | |
| `sahipId` | persons | Bulgu sahibi |
| `birim` | text | |
| `konuId` | relation → `grc_ic_konular` | |
| `riskSeviyeId` | relation → `grc_ic_risk_seviyeleri` | |
| `surecId` | relation → `grc_surecler` | |
| `kontrolId` | relation → `grc_kontroller` | |
| `durumId` | relation → `grc_ic_bulgu_durumlari` | Türetilir; elle yazılmaz |
| `gecikmeli` | bool | Türetilir |
| `bildirimKisiIds` | persons, çoklu | |
| `bildirimGruplari` | personGroups, çoklu | |

Aksiyon sahibi bulguda durmaz.

#### `grc_ic_aksiyonlar`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `ICKA-{0:D4}` |
| `bulguId` | relation → `grc_ic_bulgular` | Zorunlu |
| `aciklama` | text | |
| `sorumluId` | persons | |
| `birim` | text | |
| `hedefTarih` | datetime | Yönetici günceller |
| `durumId` | relation → `grc_ic_aksiyon_durumlari` | |
| `gecikmeli` | bool | Hedef tarih geçtiyse |
| `gecikmeGerekce` | text | |
| `kapanisNotu` | text | Sorumlu yazar |
| `kanitIds` | text, çoklu | DI kimlikleri |
| `kapanisTarihi` | datetime | Onay anı |

Gecikme günü kayıtta tutulmaz; listede hesaplanır.

#### Durum ve onay

```text
Aksiyon Açık
   → sorumlu kapanış talebi + kanıt
   → durum: Kapanış talebi
   → yönetici onaylar → Kapalı
   → yönetici reddeder → Açık, gerekçe yazılır
```

#### Sayfalar

| Sayfa | Tür | Kim |
|---|---|---|
| Sözlükler | Otomatik form | `GRC İç Kontrol`, `Yonetim` |
| Bulgu listesi | Özel sayfa | İç kontrol ekibi |
| Bulgu kartı | Özel sayfa | Özet, aksiyonlar, akış, tarihçe, kanıt |
| Onay kutusu | Özel sayfa | Yönetici |
| Takvim | Özel sayfa | Hedef tarihler |
| Dashboard | Özel sayfa | Risk, konu, yıl, yaklaşan, geciken, skor |
| Bulgularım | Özel sayfa | Aksiyon sorumlusu; yalnız kendi kayıtları |

Kartta kısa açıklama durur: durum aksiyonlardan gelir, gecikme ayrı bayraktır.

#### Bildirim

| Olay | Ne zaman |
|---|---|
| Atama | Hemen |
| Yaklaşan hedef | 7 gün ve 1 gün önce |
| Hedef günü | O gün |
| Gecikme | Ertesi gün, sonra haftada bir |
| Sorumlu değişimi | Hemen |

#### Yetki

| Grup | GRC-1 |
|---|---|
| `GRC İç Kontrol` | Bulgu ve aksiyonu yönetir |
| `Yonetim` | Tam yetki |
| Diğer GRC grupları | Görmez |

Karar 21’deki örnek bulgu ve aksiyon bu dilimde, GRC-0 süreç ve kontrollerine bağlanarak yüklenir.

### 9.3 GRC-2 — iç denetim şema

Kilit: kapanış onayını `GRC İç Denetim` verir; `Yonetim` de onaylayabilir. GMY raporu org’daki GMY mevkii oturanına gider; mevki yoksa `Yonetim`. Gecikme bayrağı aksiyon kapanınca kalkar; İç Denetim gerekçe yazarak da indirebilir.

Önek: `grc_id_`. Grup: `GRC İç Denetim`. İç kontrol kayıtlarını görmez. Onay, gecikme, Bulgularım, hatırlatma günleri ve sayfa kalıbı GRC-1 ile aynıdır. Sayfa adları iç denetim içindir: Bulgularım iç denetim aksiyon sorumlusuna aittir.

#### Sözlükler — İç Denetim yönetir

| Dataset | Demo tohum |
|---|---|
| `grc_id_denetimler` | 2026 İç Denetim Planı |
| `grc_id_risk_seviyeleri` | Düşük, Orta, Yüksek, Kritik + skor ağırlığı |
| `grc_id_risk_aciklamalari` | Kısa hazır metinler |
| `grc_id_oneriler` | Kısa hazır öneriler |
| `grc_id_bulgu_gruplari` | Operasyon, BT, Uyum, Finans |
| `grc_id_bulgu_durumlari` | Açık, Kısmen Kapalı, Kapalı |
| `grc_id_aksiyon_durumlari` | Açık, Kapanış talebi, Kapalı |

#### `grc_id_bulgular`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `ICD-{0:D4}` |
| `ozet` | text | |
| `kriter` | text | |
| `aciklama` | text | |
| `sahipId` | persons | |
| `denetimId` | relation → `grc_id_denetimler` | |
| `riskSeviyeId` | relation → `grc_id_risk_seviyeleri` | |
| `riskAciklamaId` | relation → `grc_id_risk_aciklamalari` | |
| `oneriId` | relation → `grc_id_oneriler` | |
| `grupId` | relation → `grc_id_bulgu_gruplari` | |
| `surecId` | relation → `grc_surecler` | |
| `kontrolId` | relation → `grc_kontroller` | |
| `durumId` | relation | Türetilir |
| `gecikmeli` | bool | Türetilir |
| `bildirimKisiIds` | persons, çoklu | |
| `bildirimGruplari` | personGroups, çoklu | |

#### `grc_id_aksiyonlar`

GRC-1 aksiyonuna ekler:

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `ICDA-{0:D4}` |
| `bulguId` | relation → `grc_id_bulgular` | Zorunlu |
| `aciklama` | text | |
| `sorumluId` | persons | |
| `yoneticiId` | persons | Aksiyon yöneticisi |
| `grupYoneticiId` | persons | |
| `birim` | text | Farklı birimler olabilir |
| `aksiyonTarihi` | datetime | Hedef tarih |
| `atanmaTarihi` | datetime | |
| `gerceklesmeTarihi` | datetime | Onayda yazılır |
| `btUyum` | bool | |
| `denetciAciklama` | text | |
| `durumId` | relation | |
| `gecikmeli` | bool | |
| `gecikmeGerekce` | text | |
| `kapanisNotu` | text | |
| `kanitIds` | text, çoklu | |
| `kapanisTarihi` | datetime | |

#### GMY raporu

Aylık iki rapor: GMY’lere sahibi oldukları açık veya o ay kapanan bulgular; bulgu sahiplerine açık veya o ay kapanan bulgular. Gönderim Scheduler + Notifier. İlk sürüm tablo + basit grafik.

#### Yetki

| Grup | GRC-2 |
|---|---|
| `GRC İç Denetim` | Tam yönetim, sözlük, onay |
| `Yonetim` | Görür; kapanışı da onaylayabilir |
| `GRC İç Kontrol` | Görmez |

### 9.4 GRC-3 — risk şema

Kilit: demo matris 5×5’tir. Kabul onayı sorumlunun yöneticisidir; boşsa `GRC Risk`; `Yonetim` de onaylar. İlk sürümde yalnız risk kabulü ve aksiyon kapanışı onaylanır.

Önek: `grc_risk_`. Grup: `GRC Risk`.

#### Sözlükler

| Dataset | Demo tohum |
|---|---|
| `grc_risk_tipleri` | Operasyonel, Uyum, Finansal, BT, İtibar |
| `grc_risk_faaliyetleri` | Ana faaliyet listesi; `ekDegerlendirme` bayrağı |
| `grc_risk_etki_siniflari` | Finansal, Operasyonel, İtibar, Uyum |
| `grc_risk_olasiliklar` | 1 Nadir … 5 Çok sık |
| `grc_risk_cevaplar` | Kabul, Azalt, Devret, Kaçın |
| `grc_risk_kabul_seviyeleri` | Kabul edilebilir, İzlenmeli, Kabul edilemez |
| `grc_risk_matris` | Puan aralığı → seviye adı ve renk |

Demo matris: çarpım 1–4 Düşük, 5–9 Orta, 10–16 Yüksek, 17–25 Kritik. Faaliyette `ekDegerlendirme` açıksa risk kartında ek puan satırı açılır.

`grc_kontroller` kaydına bu dilimde `riskIds` çoklu ilişkisi eklenir.

#### `grc_riskler`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `RSK-{0:D4}` |
| `tanim` | text | |
| `kokNeden` | text | |
| `sorumluId` | persons | |
| `birim` | text | |
| `surecId` | relation → `grc_surecler` | |
| `tipId` | relation → `grc_risk_tipleri` | |
| `faaliyetId` | relation → `grc_risk_faaliyetleri` | |
| `kontrolIds` | relation, çoklu → `grc_kontroller` | |
| `olasilikId` | relation → `grc_risk_olasiliklar` | Doğal sıklık |
| `kalanOlasilikId` | relation → `grc_risk_olasiliklar` | Kontroller sonrası |
| `dogalSkor` | number | Türetilir |
| `dogalSeviye` | text | Matristen |
| `kalanSkor` | number | Türetilir |
| `kalanSeviye` | text | Matristen |
| `cevapId` | relation → `grc_risk_cevaplar` | |
| `kabulSeviyeId` | relation → `grc_risk_kabul_seviyeleri` | |
| `kabulDurum` | select | `yok` / `talep` / `kabul` / `red` |
| `durum` | select | `taslak` / `yayinda` / `arsiv` |

Unvan Keeper kartından okunur. Güncelleme tarihi `__lastUpdateInfo`’dur.

#### `grc_risk_puanlar`

| Alan | Tip | Not |
|---|---|---|
| `riskId` | relation → `grc_riskler` | |
| `sinifId` | relation → `grc_risk_etki_siniflari` | |
| `asama` | select | `dogal` / `kalan` |
| `puan` | number | 1–5 |
| `ekDegerlendirme` | bool | Faaliyet bayrağı açıksa |

Kalan puan, aynı sınıfın doğal puanından büyük olamaz.

#### `grc_risk_aksiyonlar`

GRC-1 aksiyon kalıbı. Kod `RSKA-{0:D4}`. `riskId` ile bağlanır. Kapanış onayı: risk sorumlusunun yöneticisi; boşsa `GRC Risk`.

#### Kabul, sayfa, yetki

Kalan seviye kabul eşiğinin üstündeyse ve cevap **Kabul** ise kabul talebi açılır. E-posta gider.

Sayfalar: sözlük ve matris otomatik form; risk listesi, risk kartı, kabul onay kutusu, dashboard, Risklerim özel sayfa. CSV liste üzerindedir.

`GRC Risk` yönetir. `Yonetim` görür. Diğer GRC grupları görmez. Sorumlu **Risklerim** kullanır.

### 9.5 GRC-4 — KVKK envanter şema

Kilit: süreç sahibi taslak girer; yayını `GRC KVKK` yapar. Aydınlatma metni faaliyet kartına DI belgesi olarak yüklenebilir; süreç yoktur. Süreç sahibi **Envanterim** sayfasını kullanır.

Önek: `grc_kvkk_`. `GRC KVKK` yönetir. `GRC Uyum` görür ve koordine eder.

#### Sözlükler

| Dataset | Demo tohum |
|---|---|
| `grc_kvkk_kisi_gruplari` | Çalışan, Müşteri, Tedarikçi, Ziyaretçi |
| `grc_kvkk_veri_kategorileri` | Kimlik, İletişim, Finans, Özlük, Lokasyon |
| `grc_kvkk_isleme_amaclari` | Sözleşme, Hukuki yükümlülük, Meşru menfaat |
| `grc_kvkk_hukuki_sebepler` | Açık rıza, Sözleşme, Kanun, Meşru menfaat |
| `grc_kvkk_alici_gruplari` | İş birimi, İştirak, Tedarikçi, Kamu |
| `grc_kvkk_tedbirler` | Erişim kontrolü, Şifreleme, Log, Eğitim |
| `grc_kvkk_aktarim_dayanaklari` | Açık rıza, Yeterlilik, Taahhütname |

#### `grc_kvkk_taraflar`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `KVKT-{0:D4}` |
| `ad` | text | |
| `tur` | select | `sorumlu` / `isleyen` |
| `ulke` | text | |
| `iletisim` | text | |
| `durum` | select | `aktif` / `pasif` |

#### `grc_kvkk_faaliyetler`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `KVF-{0:D4}` |
| `ad` | text | |
| `birim` | text | |
| `surecId` | relation → `grc_surecler` | |
| `sahipId` | persons | |
| `urunHizmet` | text | |
| `sistemOrtam` | text | |
| `tarafIds` | relation, çoklu → `grc_kvkk_taraflar` | |
| `dokumanIds` | text, çoklu | Aydınlatma DI kimlikleri |
| `durum` | select | `taslak` / `yayinda` |

#### `grc_kvkk_envanter`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `KVE-{0:D4}` |
| `faaliyetId` | relation → `grc_kvkk_faaliyetler` | |
| `kisiGrubuIds` | relation, çoklu | |
| `veriKategoriIds` | relation, çoklu | |
| `amacIds` | relation, çoklu | |
| `hukukiSebepIds` | relation, çoklu | |
| `aliciGrubuIds` | relation, çoklu | |
| `tedbirIds` | relation, çoklu | |
| `saklamaSuresi` | text | Tanım; imha görevi yok |
| `yurtDisiAktarim` | bool | |
| `durum` | select | `taslak` / `yayinda` |

#### `grc_kvkk_aktarimlar`

| Alan | Tip | Not |
|---|---|---|
| `kod` | incremental | `KVA-{0:D4}` |
| `envanterId` | relation → `grc_kvkk_envanter` | |
| `yon` | select | `yurtIci` / `yurtDisi` |
| `tarafId` | relation → `grc_kvkk_taraflar` | |
| `dayanakId` | relation → `grc_kvkk_aktarim_dayanaklari` | |
| `aciklama` | text | |
| `durum` | select | `taslak` / `yayinda` |

Sayfalar: sözlük ve taraf otomatik form; faaliyet listesi ve envanter kartı özel sayfa; aktarım listesi otomatik form; envanter raporu dashboard / CSV; Envanterim özel sayfa.

Bu dilimde olmayanlar: imha görevi, başvuru, ihlal, KVKK aksiyonu, Hukuk akışı, yasal süre hatırlatması.

### 9.6 GRC-5 — iç kontrol yapay zekâ şema

Kilit: ayrı grup `GRC İç Kontrol AI`, en fazla 20 kişi. Öneri süreç, kontrol ve iç kontrol dashboard panelinde durur. Ayrı sohbet sayfası yoktur. Öneri `grc_ic_ai_oneriler` kaydında durur.

Model kayıt açmaz. Çağrı MngLLM → Ollama `qwen2.5:7b`. Girdi yalnız kullanıcının görebildiği kayıttır. Risk dilimi bitmişse risk kaydı da bağlama girer.

| İş | Öneri |
|---|---|
| Kontrol noktası | Seçili süreç için kontrol önerisi |
| Kontrol uygulaması | Kontrol listesi ve soru taslağı |
| Sonuç değerlendirme | Kontrol sonucu yorumu |
| Risk / kontrol analizi | Bağlı risk varsa ilişki yorumu |
| Düzeltici aksiyon | Aksiyon taslağı |
| Eksiklik raporu | Açık bulgulardan özet |

#### `grc_ic_ai_oneriler`

| Alan | Tip | Not |
|---|---|---|
| `kaynakTuru` | select | `surec` / `kontrol` / `risk` / `bulgu` |
| `kaynakId` | text | Kaynak kayıt kimliği |
| `isTuru` | select | Yukarıdaki altı iş |
| `oneriJson` | text | Model çıktısı |
| `durum` | select | `bekliyor` / `kabul` / `red` |
| `kabulEdenId` | persons | |
| `kabulZamani` | datetime | |

Kabul edilince kontrol önerisi `grc_kontroller` taslağı, aksiyon önerisi `grc_ic_aksiyonlar` taslağı olur. Rapor önerisi DI sayfası veya indirmedir; kayıt zorunlu değildir.

Panelde kısa açıklama durur: öneri denetim kanıtı değildir. `Yonetim` grubu yönetir. Grupta olmayan iç kontrol kullanıcısı paneli görmez.

Bu dilimde olmayanlar: iç denetim, risk ve KVKK yapay zekâsı; görüntü modeli; kaydın kendiliğinden açılması.

---

## 10. Ortam ve ofis taşıma haritası

### 10.1 Şimdiki çalışma

| Parça | Yer |
|---|---|
| Backend | Bu bilgisayardaki Docker Desktop |
| Alan | `abt` |
| Gateway | `http://localhost:5040` |
| Arayüz | Kullanıcı `npm run dev` ile açar. UI ofise dağıtılmaz |
| Veri | Yerel Mongo `mng_abt`, MinIO `mng-abt` |
| Giriş | Yerel Keycloak. Evde AD şifresi çalışmaz |

Kurulum betiği ilk hedef olarak `http://localhost:5040` kullanır. Mevcut AnkaraBT betiklerindeki `192.168.1.249` adresi GRC’nin ilk kurulumuna kopyalanmaz.

Yerel arayüz denemesi için `Mng.Ui/.env` şu satırlara çekilir; dosyayı kullanıcı değiştirir ve `npm run dev` yeniden başlatılır:

```text
ODAK_HOST=localhost
GATEWAY_URL=http://localhost:5040
```

Ofisten eve veri alma betiği `scripts/ankarabt/sync-office-to-local.ps1` durur. GRC kurulumu bu betiğe bağlı değildir. Evden ofise geri yazma yoktur.

### 10.2 Taşıma sırası

Taşıma dilim dilimdir. Yerelde kabul edilmeyen dilim ofise gitmez.

```text
Yerel Docker Desktop
   GRC-0 kur → dene → ofise GRC-0 (menü yok)
   GRC-1 kur → dene → ofise GRC-1 (menü açılır)
   GRC-2 … GRC-5 aynı sıra
```

| Adım | Yerel | Ofis |
|---|---|---|
| 1 | Docker Desktop yığını ayakta | Dokunulmaz |
| 2 | GRC-0 dataset, grup, DI, tohum | Aynı kurulum betiği; menü yok |
| 3 | GRC-1 sayfa ve veri; kullanıcı arayüzden bakar | GRC-1 görünür pilot |
| 4 | Sonraki dilimler yerelde | Her dilim ayrı ofis kurulumu |
| 5 | GRC-5 için yerel Ollama / MngLLM | Ofiste Ollama kapasitesi ayrıca bakılır |

Ofise giden şey kod ve kurulum betiğidir. Yerel demo kayıt ofise kopyalanmaz; ofiste aynı tohum yeniden yüklenir. Ofisteki kişi, izin, belge ve diğer AnkaraBT kayıtlarına GRC kurulumu dokunmaz.

Ofis komutu değişmez:

```text
docker compose -f docker-compose.production.yml -f docker-compose.ankarabt.local.apps.yml --env-file .env
```

Yalnız değişen backend servisi `--no-deps --build` ile yenilenir. İmaj silinmez. UI ofise alınmaz. Portal dosyası `docker-compose.ankarabt.apps.yml` kullanılmaz.

Ofis kurulumu kullanıcı o dilimi ofise almayı istedikten sonra yapılır.

### 10.3 Kod öncesi kilitler

21 Aralık 2026’da kilitlendi.

| Konu | Karar |
|---|---|
| GRC-0 deneme | Tohum yazılır. Süreç, kontrol ve sözlük için menüsüz otomatik form kurulur |
| Demo sahip | `abt_admin` |
| Arayüz | `.env` localhost gateway’e bakar. Dosyayı kullanıcı yönetir |

Kod ancak “kodla” denince yazılır. GRC-0 … GRC-5 kodu yazıldı ve yerel Docker Desktop’a kuruldu. Ofis kurulumu kullanıcı o dilimi ofise almayı istedikten sonra yapılır.
