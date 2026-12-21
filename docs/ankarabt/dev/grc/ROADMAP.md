# GRC — yol haritası

**Tarih:** 21 Aralık 2026  
**Durum:** Kapsam konuşuldu. Kilitler yazıldı. Harita değerlendirildi. Kod yok. Kurulum yok.  
**Hedef:** MonitraNG üzerinde kurulabilen genel bir GRC ürünü. İç kontrol, iç denetim, risk, KVKK envanteri ve süreç kaydı aynı çekirdekte durur. Sözlükler konfigüre edilir. İlk kurulum `abt` alanındadır.

Bu belge ürün sınırıdır. Dataset alan listesi ve ekran yerleşimi dilim açılırken yazılır. Uygulama kodu bu belgeyle yazılmaz. Bir dilim ancak siz “kodla” dedikten sonra yazılır.

Kaynak şartname: [Teknik_Şartname.pdf](./Teknik_Şartname.pdf). Şartname BKM ihale dilindedir. Bu yol haritası genel üründür. BKM SQL göçü, BKM skor formülü ve ihale ticari maddeleri ayrı iştir.

Yeni motor yazılmaz. Dataset, ilişki, kişi, doğrulama, liste, aggregate, grafik, grup yetkisi, zamanlayıcı, bildirim, DI ve MngLLM yerinde kullanılır.

Bir dilim bitmeden sonrakine geçilmez. Kurulum betiği ancak o dilimin şeması yazıldıktan ve kullanıcı çalıştırmayı istedikten sonra AbtAppServer’a gider.

---

## 1. Kilitli kararlar

1. Ekranda “benim kayıtlarım” filtre, ön tanımlı sorgu veya aggregate ile gelir. Bu görünürlüktür. DataGateway satır ve sütun yetkisi ayrı konuşmadır. İlk dilimler görünürlük kademesiyle yürür.
2. Bulgu dataset’te yaşar. Operasyon Çekirdeği iş kaydı değildir. Kalıp Masraf’tır.
3. Aksiyon ayrı kayıttır. İç kontrolde de iç denetimde de böyledir. Bulgu durumu aksiyonlardan türer.
4. Süreç ilk sürümde kayıttır. DI dokümanı ve risk/kontrol bağı vardır. Çizim tuvali sonraki fazdadır.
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

Kapanış: sorumlu talep eder, kanıt yükler, yönetici onaylar, sonra durum değişir. Ham durum yazılmaz.

---

## 4. Sayfa ölçüsü

Otomatik form sözlük ve ayar için durabilir. Bulgu kartı, onay kutusu, risk değerlendirmesi, KVKK envanteri ve dashboard düşünülmüş sayfadır.

Her sayfa açılmadan önce kim kullandığı, hangi iş için geldiği, ilk bakışta ne gördüğü, boş / hata / yetkisiz durumda ne yazdığı ve alan açıklamaları konuşulur.

| Bileşen | Yeri |
|---|---|
| Takvim | Aksiyon hedef tarihleri, yaklaşan ve geciken işler |
| Akış | Bulgu–aksiyon–onay zinciri; risk kabul adımları. Süreç çizimi değildir |
| Organizasyon tuvali | Sorumlu ve birim |
| Dashboard | Risk seviyesi, gecikenler, skor |
| DI | Kanıt, süreç dokümanı |
| Onay kutusu | Kapanış, risk kabulü |

Eksik dilim menüde durmaz. Pilot yarım sayfa taşımaz.

---

## 5. Dilimler

### GRC-0 — Çekirdek

AnkaraBT altında GRC menü başlığı. Gruplar: `GRC İç Kontrol`, `GRC İç Denetim`, `GRC Risk`, `GRC KVKK`, `GRC Uyum`. Ortak sözlük iskeleti. Süreç ve kontrol dataset’leri. DI klasörü. Tarihçe açık. Kanıt bağlama kuralı. Demo sözlük tohumu.

Çıktı: yürüyen GRC kabuğu. Menüde durmaz. İlk görünür pilot GRC-1’dir. Sayfalar karar 16 ölçüsündedir.

### GRC-1 — İç kontrol

Bulgu ve aksiyon. Sözlük: risk seviyesi, konu, durum. Form, arama, CSV. Kapanış talebi, kanıt, onay kutusu. Durum türetme. Gecikme bayrağı. Sorumlu filtresi. Dashboard. Bildirim. Skor. Süreç ve kontrol bağı. Takvim: hedef tarihler. Akış: bulgu yaşamı.

Çıktı: iç kontrol bulgusu uçtan uca izlenir.

### GRC-2 — İç denetim

Ayrı bulgu, aksiyon ve sözlük. Denetim, bulgu grubu, öneri sözlüklerini İç Denetim yönetir. Birden fazla aksiyon, farklı birim, BT Uyum, denetçi açıklaması. Aynı onay, gecikme, filtre, dashboard. Konfigüre skor ağırlıkları. Aylık GMY ve sahip raporu. GMY org’dan çözülür.

Çıktı: iç denetim kendi yetkisiyle ayrı yürür.

### GRC-3 — Risk

Risk, risk puanı, kontrol ilişkisi. Tip, faaliyet, cevap, kabul seviyesi, matris sözlükleri. Max etki × sıklık. Kontroller sonrası puan tavanı. Faaliyete göre ek değerlendirme. Risk kabul onay kutusu. Risk aksiyonu. CSV. Yönetim dashboard’u.

Çıktı: risk kütüğü hesaplanır, kabul edilir, aksiyonu izlenir.

### GRC-4 — KVKK envanteri

Faaliyet, envanter, veri işleyen, aktarım. Sözlükler: kişi grubu, veri kategorisi, amaç, hukuki sebep, tedbir. Süreç, birim, sistem, tedarikçi bağları. Saklama süresi tanım olarak durur. Kayıt durumu: Taslak / Yayında. Envanter raporları.

Çıktı: kişisel veri işleme envanteri tutulur. İlgili kişi başvurusu bu dilimde yoktur.

### GRC-5 — İç kontrol yapay zekâsı

MngLLM öneri uçları. Girdi: süreç, kontrol, risk, bulgu. Çıktı: kontrol noktası, değerlendirme, aksiyon, rapor önerisi. Kabul paneli. En fazla 20 kişilik grup. GRC-1 bittikten sonra yazılır.

Çıktı: şartnamedeki altı iç kontrol işi öneri ile desteklenir.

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

---

## 7. Bu yol haritasında olmayanlar

| İş | Ne zaman |
|---|---|
| Süreç çizimi ve dışarıdan aktarma | Sonraki faz |
| KVKK başvuru, ihlal, imha, aydınlatma süreci, Hukuk incelemesi | Sonraki faz |
| DataGateway satır ve sütun yetkisi, maskeleme | Ayrı DG konuşması |
| BKM SQL ve kanıt göçü, BKM skor formülü | Ayrı proje |
| İhale SLA, ceza, kiralama maddeleri | Ticari iş |
| Konfigüre edilebilir dashboard | Şartname “mümkünse” der; mevcut tasarımcı yeter |
| Operasyon Çekirdeği iş kaydı olarak bulgu | Yok |
| Yapay zekânın kaydı kendisinin açması | Yok |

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

Dilim açılınca konuşulacaklar ürün sınırını değiştirmez: alan listesi, onaycı, bildirim günleri, GMY çözümü, matris tohumu, yapay zekâ grubu, tarihçe kartında eski değer, aggregate `read` kontrolü.

Sıradaki iş GRC-0 şemasıdır. Kod ancak “kodla” denince yazılır.
