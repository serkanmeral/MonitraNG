# Yedekleme — yol haritası

**Tarih:** 23 Kasım 2026, akşam  
**Durum:** Ofiste yerel Silo çalışıyor. Portal yedek ucu dolu: `offsite/2026-11-23/16-42-39/`. Yerel geri yükleme doğrulandı. 25 Aralık 2026’da Mongo zip’i bellek yerine diske yazılıyor; zamanlayıcı `completed_with_errors` yanıtını başarısız sayıyor. Portal geri dönüşü ve ikinci uzak sunucu bilinçli ertelendi.  
**Hedef:** MongoDB, Keycloak ve dosya deposunu, bizim kurduğumuz bir veya birden fazla uzak Silo’ya, tarih ve saatli klasöre almak. İlk uzak hedef `portal.ankarabt.com`. Geri dönüş, yerel Docker Desktop üzerinde boş bir yığında denenir.

Erişim bilgileri: [../../server/access.md](../../server/access.md). Bu belge parola içermez.

```
[MngAdmin tam yedek] → [yerel Silo]
                            ↓ başarıdan sonra, her hedef için ayrı
                       [uzak Silo: offsite/YYYY-MM-DD/HH-mm-ss/]
```

Saat Türkiye saatidir. Aynı gün içindeki her çalışma kendi klasörüne yazılır.

---

## 1. Kilitli kararlar

1. Yerel tam yedek durur. `system-backup-daily` her gece 00:45’te `POST /api/v1/backup/full` çağırır. Bu çağrı sistem Mongo veritabanlarını, tenant Mongo veritabanlarını ve Keycloak PostgreSQL veritabanını alır. Domain sayfasındaki “Tam yedek al” aynı ucu çağırır.
2. Nesne deposu MinIO imajından Silo’ya geçer. Silo, Pigsty’nin MinIO sunucu fork’udur (`pgsty/silo`, imaj `docker.io/pgsty/silo`). Disk düzeni, bucket, `MINIO_*` değişkenleri ve MinIO .NET istemcisi kalır. MngAdmin’in yükleme kodu yeniden yazılmaz.
3. Geçişte mevcut volume yerinde kalır. `docker compose down -v` bu geçişte çalıştırılmaz. Volume silinirse belge ve yedek gider.
4. Uzak kopya, uygulamanın canlı deposuna yazılmaz. Portal’da canlı MinIO (Chainguard imajı) ayrıdır. Yedek Silo ayrı volume ve ayrı porttur.
5. İlk uzak sunucu `portal.ankarabt.com`, SSH portu 7522’dir. Bu iş için ayrı bir kullanıcı açılır. Kullanıcı root değildir ve portal uygulamasının kullanıcısı değildir. Ev dizini ve yedek volume bu kullanıcıya aittir.
6. Her uzak sunucuyu biz kurarız. Kalıp aynıdır: ayrı kullanıcı, ayrı Silo, ayrı volume. İkinci ve üçüncü sunucu yeni kod gerektirmez.
7. Hedefler bir listedir. Satırda ad, adres, yazma anahtarı, önek ve süre vardır. Bir hedefin kapalı kalması diğerini durdurmaz. `/apps/backup` yalnızca bu listeyi tutar; zamanlayıcıyı değiştirmez.
8. Uzak yazma anahtarının silme yetkisi yoktur. Kopya `offsite/YYYY-MM-DD/HH-mm-ss/` altına yazılır. Yereldeki `MaxBackupCount` silmesi uzağa yansımaz.
9. Uzak süre, klasör bazındadır: en yeni 10 çalışma klasörü kalır, daha eskiler silinir. Silme, portalda duran ayrı bir anahtarla saat başı yapılır. 7 günlük / 4 haftalık / 3 aylık dağılım uygulanmayacak. Plan ekranındaki üç alan duruyor ve değiştirilmeyecek; temizleyici onları okumaz.
10. Kopya, tam yedek yerel Silo’ya başarıyla yazıldıktan sonra başlar. Aynı akışta Mongo dökümü, Keycloak dökümü ve dosya kovaları birlikte gider.
11. Çalışan konteynerin `/data` dizini `rsync` ile kopyalanmaz. Tutarlı dosya `mongodump`, `pg_dump` ve Silo’nun kendi nesne kopyasıdır.
12. Geri dönüş denemesi yerel Docker Desktop’tadır. Asıl deneme boş bir yığındadır. Bu makinede başka yığınlar çalıştığı için 23 Kasım denemesi onları silmedi; `mng-restore` adlı ayrı proje kullanıldı. Portal’a geri yazılmaz.
13. İki deneme tasarlandı. İlki yerel Silo’daki dökümden kalktı ve 23 Kasım akşamı bitti. İkincisi, portal klasöründen geri dönüş, bilinçli ertelendi.
14. Geri yükleme sırası: Keycloak PostgreSQL, MongoDB, Silo nesneleri.

---

## 2. Bugün ne var

| Parça | Durum |
|-------|--------|
| Zamanlayıcı `system-backup-daily` | Gece 00:45, MngAdmin tam yedek. Yeni klasör düzeniyle ilk gece yazımı henüz doğrulanmadı |
| MongoDB | Sistem ve tenant veritabanları, zip, yerel Silo. Kovada alt çizgi tire olur (`mng__alarm_runtime` → `mng--alarm-runtime`) |
| Keycloak | PostgreSQL `pg_dump`, düz SQL, gzip, yerel Silo |
| Dosya kovaları | Ofisteki Silo’da ve portal klasöründe |
| Uzak sunucu | Portal yedek Silo, API 9190. İlk temiz kopya `offsite/2026-11-23/16-42-39/` |
| Uzak temizleme | Saatlik. En yeni 10 `YYYY-MM-DD/HH-mm-ss` klasörü kalır |
| Domain ekranı | Yerel satır ve açılır uzak kopya listesi |
| Geri yükleme | MngAdmin’de restore ucu yok. Veri denemesi `scripts/ankarabt/restore/docker-compose.yml` ile yapıldı |

Yerel yedek, veritabanı bozulmasına karşıdır. Makine diskinin kaybına karşı olan kopya portal klasörüdür.

---

## 3. Silo

| Korunan | Değişen |
|---------|---------|
| `.minio.sys` disk düzeni, bucket, anahtar | İmaj: `docker.io/pgsty/silo` |
| `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, 9000 API | Süreç adı `silo` |
| MinIO .NET SDK, imzalı indirme | Konsol yazıları |
| Mevcut volume | Etiket sabit sürüm. `latest` kullanılmaz |

Lisans AGPL-3.0-or-later. Silo ayrı konteyner olarak durur. Müşteri kurulumuna konurken kaynak (herkese açık depo) sunulabilir.

Portal’daki canlı depo bu geçişin ayrı adayıdır. Yedek planı o canlı depoya yazmaz. Yedek Silo, canlı deponun portunu ve volume’unu kullanmaz. API yalnızca yedeği gönderen makinenin adresine açıktır.

`docker-compose.ankarabt.yml` ve `docker-compose.mustafa.yml` imaj satırını artık ezmez. İkisi de temel dosyadaki sabit Silo sürümünü kullanır. Bu dosya değişikliği portalın canlı deposuna uygulanmadı. Canlı depo `9090`/`9091` ve kendi volume’unda Chainguard imajıyla duruyor.

---

## 4. Hedef listesi

| Alan | Anlamı | İlk değer |
|------|--------|-----------|
| Ad | Listedeki kısa ad | `portal` |
| Adres | O sunucudaki yedek Silo API | `http://portal.ankarabt.com:9190` |
| Anahtar | Yalnızca yazma. Silme yok | `yedek-yaz` |
| Önek | Kovaya dönüşen kök | `offsite` |
| Klasör | Her çalışmanın yolu | `offsite/YYYY-MM-DD/HH-mm-ss/` |
| Süre | Tutulan çalışma klasörü | 10 |

Kaynak, MngAdmin’in ve yerel Silo’nun çalıştığı kurulumdur. Hedef eklemek, listeye satır eklemektir.

Temizleyici `scripts/ankarabt/silo-retain-dumps.py`. Portalda `silo-retain-dumps.timer` her saat başı çalışır. Anahtar yalnızca `offsite` kovasını görür. Saat biçiminde olmayan eski deneme klasörlerine dokunmaz; 23 Kasım akşamı o deneme klasörü elle silindi.

---

## 5. Geri dönüş denemesi

Yer yerel Docker Desktop’tır. Deneme canlı ofise ve portala yazmaz.

1. Tarihli kopya dururken deneme yığını boş açılır.
2. Boş Postgres, Mongo ve Silo ayağa kalkar.
3. Keycloak dökümü, Mongo dökümü, Silo nesneleri sırayla yüklenir.
4. Giriş yapılır. Bir tenant verisi görünür. Bir dosya açılır.

İlk deneme yerel dökümü kanıtlar. İkinci deneme aynı boş yığında, portal önekinden kalkar. İkinci denemede dosya portal’dan okunur, portal’a yazılmaz.

23 Kasım akşamı ilk deneme, `16-42-39` klasörünün yerel dökümleriyle `mng-restore` projesinde yürüdü. Mevcut Desktop yığınları ve volume’ları silinmedi.

| Kontrol | Sonuç |
|---------|--------|
| Mongo | 57.596 belge. abt 184 koleksiyon, 153 dataset. Keeper’da 1 domain |
| Keycloak | 52 kullanıcı, 2 realm |
| Silo | abt kovasında 422 dosya. `blank-system.json` 1.627.145 bayt, ofisteki içerik özetiyle aynı |
| Tarayıcı girişi | Kalan iş değil. Döküm ve dosya doğrulaması fazı kapattı |

`mngtemplates` dökümü 22 bayttı ve geri yüklemede koleksiyon üretmedi.

---

## 6. Fazlar

| Faz | Konu | Çıkış | Durum |
|-----|------|--------|--------|
| 0 | Kararlar | Bu belgedeki kilitli maddeler | Tamam. 8 ve 9, 23 Kasım akşamı klasör ve 10 kayıt kuralıyla güncellendi |
| 1 | Yerel Silo | İmaj değişir. Volume durur. Bir dosya iner. Bir tam yedek Silo’ya yazılır | Ofiste geçiş tamam. Temiz tam yedek 16:42’de yazıldı. Gece 00:45 yeni klasörle doğrulanacak |
| 2 | Portal yedek ucu | Ayrı kullanıcı, ayrı Silo, ayrı port. Canlı depoya yazılmamış | Tamam. Kullanıcı `yedek`, API 9190, volume `silo_backup_data`. Canlı depo 9090/9091’de duruyor |
| 3 | Tek hedef | Listede `portal`. Klasörde döküm ve dosya kovası var | Temiz kopya `offsite/2026-11-23/16-42-39/` altında. Gece tekrarı duruyor |
| 4 | İkinci hedef | Aynı satırın kopyası. Birinin susması diğerini kesmez | Bilinçli ertelendi. Sunucu ayarlanınca açılır |
| 5 | Yerel geri dönüş | Boş yığın, yerel döküm, giriş ve dosya | Tamam. Veri ve dosya doğrulandı. Tarayıcı girişi ayrıca istenmedi |
| 6 | Uzak geri dönüş | Aynı boş yığın, portal klasöründen giriş ve dosya | Bilinçli ertelendi |

### Faz 1 — Yerel Silo

Compose imaj satırı `docker.io/pgsty/silo` ve sabit sürüm olur. Servis adı kalabilir. Volume adı değişmez. `down -v` yok.

Ofiste bu geçiş bitti. `ApplicationResources/mng_common/docker-compose.yml` imajı `docker.io/pgsty/silo:RELEASE.2026-11-12T00-00-00Z`, sağlık kontrolü `silo healthcheck ready`. Ofis bunu `docker-compose.ankarabt.local.yml` ile açıyor; o override imajı ezmiyor. Volume `mng_common_minio_data` duruyor. Geri dönüş kopyaları: `docker-compose.yml.pre-silo` ve `backups/minio-pre-silo-20261123/minio_data.tar`.

Kurulum kalıbı 23 Kasım akşamı Silo’ya çekildi. `docker-compose.ankarabt.yml` ve `docker-compose.mustafa.yml` Chainguard satırını taşımıyor. Portalın canlı deposuna bu değişiklik uygulanmadı.

### Faz 2 — Portal

SSH `portal.ankarabt.com` port 7522. Yeni kullanıcı. Silo, portal canlı MinIO’sundan ayrı volume ve portta. Güvenlik duvarı yalnızca kaynak makinenin adresini kabul eder.

Bu uç kuruldu. Konteyner `silo-backup`, imaj ofisteki ile aynı sabit sürüm, volume `silo_backup_data`, API `9190`, konsol dışarı kapalı. Erişim anahtarı `yedek`. Duvar yalnızca ofisin genel adresi `213.14.161.198` için açık. Kural `silo-backup-firewall` servisiyle açılışta yeniden yazılır.

### Faz 3 — Tek hedef

Tam yedek bittikten sonra `portal` satırına o çalışmanın klasörü kopyalanır. Yazma anahtarıyla silme reddedilir. Eski klasörleri süre anahtarı siler.

23 Kasım’da deneme kopyaları silindi. Ardından domain sayfasından alınan tam yedek `offsite/2026-11-23/16-42-39/` altına düştü. Klasörde Mongo zip, Keycloak `sql.gz` ve abt dosyaları var. Domain satırının açılır paneli bu uzak kopyayı gösterir.

### Faz 4 — İkinci hedef

İkinci sunucu Faz 2 kalıbıyla kurulur. Listeye satır eklenir. Deneme: bir hedef kapalıyken diğeri o çalışmanın klasörünü alır. 23 Kasım akşamı bilinçli ertelendi. Sunucu ayarlanınca açılır. Yeni kod gerekmez.

### Faz 5 — Yerel geri dönüş

Bölüm 5. Veri ve dosya doğrulandı. Tarayıcıdan giriş kalan iş değildir.

### Faz 6 — Uzak geri dönüş

Aynı boş yığın. Kaynak portal’daki seçilen `offsite/tarih/saat/` klasörüdür. Portal volume’una yazılmaz. 23 Kasım akşamı bilinçli ertelendi. İlk aday klasör `offsite/2026-11-23/16-42-39/` olarak duruyor.

---

## 7. Açık işler

Kapananlar: kullanıcı `yedek`, API `9190`, sürüm `RELEASE.2026-11-12T00-00-00Z`, kaynak adres `213.14.161.198`, yazma anahtarı silmez, kurulum kalıbı Silo, ilk temiz klasör `16-42-39`, yerel geri yükleme, 7 / 4 / 3 ekranı.

| Konu | Not |
|------|-----|
| Gece 00:45 | 24 Kasım. Yeni klasör düzeniyle ilk zamanlanmış yazım doğrulanacak. Beklenen yol `offsite/2026-11-24/00-45-…` |

Bilinçli ertelenenler:

| Konu | Ne zaman açılır |
|------|-----------------|
| Uzak geri dönüş | Ayrı karar. Kaynak `offsite/2026-11-23/16-42-39/` |
| İkinci uzak sunucu | Bir sunucu ayarlandığında |

---

## 8. Bu yol haritasında olmayanlar

- Canlı `/data` dizininin `rsync` ile kopyalanması
- Yedek nesnelerinin portal’daki canlı MinIO’ya yazılması
- MngAdmin içine restore API’si (deneme, döküm araçları ile yapılır)
- Bucket replication ile sıcak kesinti yedeği
- Uygulama içi AES. Hat yalnızca kaynak adrese açıktır ve yazma anahtarının silme yetkisi yoktur
- Sunucu bakım ekranı. O iş [../server_bakim/ROADMAP.md](../server_bakim/ROADMAP.md) altındadır

---

## 9. İlişkili belgeler

| Belge | İlişki |
|-------|--------|
| [server/access.md](../../server/access.md) | Portal adresi ve SSH portu |
| [dev/KURULUM_PLANI.md](../KURULUM_PLANI.md) | `app01` kurulum planı |
| [MngAdmin ROADMAP](../../../content/MngAdmin/main/ROADMAP.md) | Tam yedek, MinIO yükleme, retention |
| [server_bakim/ROADMAP.md](../server_bakim/ROADMAP.md) | Kaynak ekranı. Bu belgenin konusu değil |
