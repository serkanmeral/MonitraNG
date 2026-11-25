# Sunucu bakım ekranı — yol haritası

**Tarih:** 18 Kasım 2026  
**Durum:** Planlandı. Kod yazılmadı.  
**Hedef:** Seçilen sunucunun CPU, bellek, disk ve ağ kullanımını, üzerindeki MonitraNG bileşenlerinin tüketimini, health durumunu ve sürümünü tek ekranda göstermek.

Erişim bilgileri: [../../server/access.md](../../server/access.md). Bu belge parola içermez.

İzleme kendi hattımızdan gider. Ayrı bir Prometheus veya Grafana yığını kurulmaz.

```
[Sunucu toplayıcısı] → [MngEngine] → [MngReactor ingest] → [MongoDB mon_metrics] → [Mng.Ui]
```

Sayısal örnekler `mon_metrics` içine yazılır. Ayrıntı: [MONITORING_DATA_PRODUCTION.md](../../../content/monitoring_plans/MONITORING_DATA_PRODUCTION.md).

---

## 1. Kilitli kararlar

1. Toplama, saklama ve ekran MonitraNG bileşenleridir. MngEngine okur, MngReactor ingest eder, Mng.Ui çizer.
2. Sunucu bir asset’tir. Üzerindeki konteyner veya süreç, o asset’in alt kırılımıdır. Müşteri asset modeli ile aynı hat kullanılır.
3. Ekranda üç katman ayrı durur: makine kaynağı, bileşen tüketimi, health ve sürüm.
4. Sayısal kaynak metriklerinin birincil deposu MongoDB time series koleksiyonu `mon_metrics`’tir. Süre `MONITORING_METRICS_TTL_DAYS` ile düşer.
5. OpenSearch bu ekranın sayısal serisini tutmaz. OpenSearch sıcak olay deposudur (güvenlik olayı, log, belge metni). Ölçüm ile olayı aynı indekse yazmak, SIEM ile aynı disk ve yığını paylaşır.
6. Health geçişi, konteyner yeniden başlaması ve sürüm değişimi olaydır. Sayısal seriye gömülmez. Bu olayların OpenSearch’e yazılması sonraki fazdadır.
7. Ham örnek **7 gün** tutulur. Saatlik özet (ortalama ve tepe) **90 gün** tutulur. Health ve sürümün son durumu süresizdir ve üzerine yazılır.
8. Örnekleme aralığı 30 veya 60 saniyedir. Aralık kilitlenmeden toplayıcı yazılmaz.
9. İlk sürümde alarm ve bildirim yoktur. Eşik, mevcut workflow planına sonra bağlanır.
10. OpenTelemetry planı bu ekranın kaynağı değildir. O plan Engine ve Reactor istek süresi, hata oranı ve iz sürmesi içindir.

---

## 2. Üç katman

| Katman | Ne gösterir | Örnek | Nasıl saklanır |
|--------|-------------|--------|----------------|
| Makine | Kutunun kendi kaynağı | CPU %, bellek kullanılan/toplam, disk doluluk, ağ rx/tx | `mon_metrics`, 7 gün ham |
| Bileşen | Hangi servis ne yiyor | Keeper, DataGateway, Reactor, MongoDB, RabbitMQ, Redis | `mon_metrics`, bileşen adı etiket |
| Durum | Yaşıyor mu, hangi sürüm | health, bağımlılık (Mongo, Rabbit), image veya assembly sürümü | Son durum kaydı. Grafikten ayrı |

CPU yüksek diye servis bozuk sayılmaz. Health, kaynak grafiğinden ayrı bir sütundur.

---

## 3. Toplayıcı

Hedef makinede salt okunur bir HTTP ucu tek cevapta iki blok döner.

- **Host:** cpu, bellek, disk (mount bazında), ağ (arayüz bazında).
- **Bileşen:** ad, cpu, bellek, ağ, yeniden başlama sayısı, image etiketi.

Linux kutuda kaynak cgroup ve Docker API’dir. Windows Docker Desktop kutuda aynı bilgi Docker istatistiğidir. Hyper-V host ayrıdır: orada konteyner değil, sanal makine tüketimi okunur.

MngEngine bu ucu seçilen aralıkta okur ve Reactor’a batch gönderir. Reactor her metriği ayrı time series dokümanına çevirir.

Önerilen `collectibleCode` değerleri:

| Kod | Katman | Birim |
|-----|--------|--------|
| `host.cpu` | Makine | % |
| `host.memory.used` | Makine | bayt |
| `host.memory.total` | Makine | bayt |
| `host.disk.used` | Makine | bayt, mount etiketi ile |
| `host.disk.total` | Makine | bayt, mount etiketi ile |
| `host.net.rx` | Makine | bayt/sn, arayüz etiketi ile |
| `host.net.tx` | Makine | bayt/sn, arayüz etiketi ile |
| `component.cpu` | Bileşen | % |
| `component.memory` | Bileşen | bayt |
| `component.net.rx` | Bileşen | bayt/sn |
| `component.net.tx` | Bileşen | bayt/sn |

Mevcut Linux host toplayıcısı SSH ile `vmstat`, `ps` ve `systemctl` çalıştırıp sonucu loglar. Windows toplayıcısı WMI ile işlemci ve bellek okur. İkisi de yapılandırılmış metrik üretip Reactor’a yazmaz. Bu yol haritası o prototiplerin üzerine ham komut çıktısı biriktirmez. Konteyner tüketimi için süreç listesi yetersizdir; limit ve yeniden başlama sayısı görünmez.

Health ve sürüm aynı turda bilinen adreslerden okunur (`/health`, mümkünse `/version`). Reactor’da health uçları vardır. Diğer servisler için aynı sözleşme yeter. Sonuç zaman serisine yazılmaz.

---

## 4. Süre ne işe yarar

Anlık görüntü “şu an kaç” sorusunu cevaplar. Süre şunları açar:

- Olay sonrası bakış: servis yeniden başlamadan önceki bellek ve CPU.
- Karşılaştırma: bugün 14:00 ile dün 14:00.
- Eğim: diskin dolma hızı, bir konteynerin gün içinde şişmesi.
- Tepe: ortalaması normal görünen kısa süreli CPU doygunluğu.

Tek sunucu, yaklaşık 40 seri, dakikada bir örnek: 7 günde birkaç yüz bin nokta. Kazanç ikinci bir depodan değil, sürenin kendisinden gelir.

OpenSearch’ün yeri, ölçüm ile olayı aynı zaman penceresinde aratmaktır. “14:02’de Reactor unhealthy oldu, aynı dakikada hangi log ve hangi güvenlik olayı var” sorusu olay kaydı ile sorulur. Sayısal seri Mongo’da kalır; saat bilgisi ile yan yana gelir.

Çok sunucu, dakikadan sık örnek ve tek sorguda metrik–log soruşturması birikirse ham seri için OpenSearch yeniden değerlendirilir. İlk ekranda bu eşik yoktur.

---

## 5. Ekran

Tek sayfa, üç blok.

1. Üstte makine: CPU, bellek, disk, ağ göstergeleri ve son bir saatin grafiği.
2. Ortada tablo: bileşen, cpu, bellek, ağ, durum, sürüm, son görülme. Satır, o bileşenin grafiğini açar.
3. Altta bağımlılık: Mongo, Rabbit, Redis için health cevabındaki bağlantı bilgisi.

İlk çalışan dilim geçmiş çizmez. Toplayıcıdan tek anlık görüntü gelir. Resim doğruysa seri ve grafik eklenir.

---

## 6. Fazlar

| Faz | Konu | Çıkış | Durum |
|-----|------|--------|--------|
| 0 | Kararlar | Bu belgedeki kilitli maddeler | Tamam |
| 1 | Hedef | Makine ve bileşen listesi kilitlenir | Açık |
| 2 | Anlık görüntü | Toplayıcı tek cevap döner. Ekran geçmişsiz tabloyu çizer | Bekliyor |
| 3 | Kısa seri | 30–60 sn örnek. Ham veri 7 gün. Son bir saat grafiği | Bekliyor |
| 4 | Durum sütunu | Health ve sürüm, son görülme ile tabloda | Bekliyor |
| 5 | Uzun özet | Saatlik ortalama ve tepe, 90 gün | Bekliyor |
| 6 | Olay | Health geçişi, yeniden başlama, sürüm değişimi. OpenSearch adayı | Bekliyor |
| 7 | Eşik | Workflow planına bağlı bildirim | Bu belgenin dışı |

Faz 2 bitmeden Faz 3’e geçilmez. Yanlış süreç adı veya yanlış birim, seri birikince pahalıya düzelir.

### Faz 1 — Hedef

Açık kararlar tablosu kapanır. Çıkış, makine adresi ve compose servis adlarının listesidir. Hyper-V seçilirse liste sanal makine adlarıdır.

### Faz 2 — Anlık görüntü

Toplayıcı salt okunurdur. Yazma, yeniden başlatma ve docker soketi dışında komut çalıştırma yoktur. Ekran tek poll ile dolar. `mon_metrics` bu fazda şart değildir. Amaç, isimlerin ve birimlerin doğru olduğunu görmektir.

### Faz 3 — Kısa seri

Engine batch’i Reactor ingest’e gider. Ham TTL 7 gündür. `MONITORING_METRICS_TTL_DAYS` bu ekran için 7 olacak şekilde ayrılırsa, müşteri asset metriklerinin 30 günlük varsayılanı ile çakışma ayrıca not edilir. Aynı koleksiyon paylaşılıyorsa TTL koleksiyon genelidir; ekran süresi ile ürün süresi aynı değerde tutulur ve fark saatlik özette kapatılır.

### Faz 4 — Durum sütunu

Her bileşen için son health ve sürüm üzerine yazılır. Geçmiş bu fazda yoktur. Bağımlılık satırı, health gövdesindeki Mongo ve Rabbit alanından okunur.

### Faz 5 — Uzun özet

Ham nokta 7 günden sonra düşer. Saat kovasında ortalama ve tepe ayrı bir koleksiyonda 90 gün kalır. Kapasite sorusu (disk ne hızla doluyor) bu özette cevaplanır.

### Faz 6 — Olay

Yazılan kayıtlar: sağlıklıdan çıktı, geri döndü, konteyner yeniden başladı, sürüm değişti. Saklama süresi 30 gündür. Aday depo OpenSearch’tir. Sayısal seri bu faza taşınmaz.

---

## 7. Açık kararlar

Faz 2 komutuna geçmeden bunlar kapanır.

| Konu | Seçenekler | Not |
|------|------------|-----|
| İlk makine | `app01` (`192.168.1.252`), AbtAppServer (`192.168.1.249`), Hyper-V host (`192.168.1.250`) | Linux’ta konteyner, Windows’ta Docker Desktop, Hyper-V’de sanal makine okunur. Toplayıcı buna göre değişir |
| Bileşen listesi | İlgili compose dosyasındaki servis adları | Faz 1 çıktısı. Ekrandaki satır adları bu listedir |
| Aralık | 30 sn veya 60 sn | Tek sunucuda 60 sn yeter. Aralık sonradan sıklaşırsa 7 günlük hacim katlanır |
| TTL çakışması | Koleksiyon 7 gün mü, 30 gün mü | `mon_metrics` TTL’si koleksiyon genelidir. Müşteri metrikleri aynı koleksiyondaysa 30 gün kalır; bu ekranın kısa süresi Faz 5 özetiyle ayrılır |
| Ekranın yeri | Mng.Ui içinde ayrı sayfa | Menü ve yetki Faz 4 ile birlikte netleşir |

---

## 8. Bu yol haritasında olmayanlar

- Prometheus, Grafana, node_exporter veya cAdvisor kurulumu
- Sayısal seri için OpenSearch çift yazma
- OpenTelemetry trace ve istek süresi
- Alarm, eşik ve bildirim (Faz 7, workflow planı)
- Birden fazla sunucunun tek filoda karşılaştırılması
- Hyper-V dışındaki ağ cihazları ve SNMP

---

## 9. İlişkili belgeler

| Belge | İlişki |
|-------|--------|
| [server/access.md](../../server/access.md) | Sunucu adresleri |
| [dev/KURULUM_PLANI.md](../KURULUM_PLANI.md) | `app01` üzerine MonitraNG kurulumu |
| [MONITORING_DATA_PRODUCTION.md](../../../content/monitoring_plans/MONITORING_DATA_PRODUCTION.md) | `mon_metrics` şeması, batch, TTL |
| [MONITORING_OBSERVABILITY.md](../../../content/monitoring_plans/MONITORING_OBSERVABILITY.md) | Engine ve Reactor öz gözlemi. Bu ekranın kaynağı değil |
| [MONITORING_WORKFLOW.md](../../../content/monitoring_plans/MONITORING_WORKFLOW.md) | İleride eşik ve bildirim |
