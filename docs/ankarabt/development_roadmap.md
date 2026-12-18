# AnkaraBT — geliştirme yol haritası

AbtApp (`192.168.1.249`, `https://app.ankarabt.com`) üzerindeki ürün işleri. Sunucu, etki alanı ve posta notları `server/` altındadır.

Belge indeksi ve antivirüs taraması bitti. OperationCore’da kalan kesitler duruyor.

OperationCore maddeleri [OC workspace oluşturma planı](../odak/operationcore/OC_WORKSPACE_CREATION_PLAN.md) (26 Ekim 2026) içinden gelir. O planda kütüphane kökü, kütüphane görünümü, yazılım paketi kataloğu, paket kurulumu ve sihirbaz bitmiştir. Aşağıya yalnızca kalan kesitler yazıldı.

Durumlar: **konuşuldu**, **planlandı**, **yapılıyor**, **bitti**.

Toplantı modülünde konuşulan işler bitti. Takvim dosyası ve kabul-ret bu işe girmedi. Antivirüs taraması, belge indeksi hatası ve yazılım paketinin toplanması bitti. Yazılım paketinin özet ve sprint panosu pakete girdi. Help Desk paketi kuruldu. Bağı olmayan çalışma alanının kütüphane klasörü artık alanın adını taşır. Kullanıcı eğitim seti yazıldı ve indekslendi. Envanterin çekirdeği ve günlük kullanım dilimi abt alanındadır; 4 Kasım 2026’da duraklatıldı. OperationCore’da sıradaki kod işi OC-03 görsel akıştır. OC-14 ve DG-01 aynı gün bitti. İzin çalışma alanı, kısa zincir, talep kuralları, izin formu ve iki rapor abt alanına kuruldu. Özet, hareket yazılınca yenilenir. Sıradaki izin işi dönem açılışının zamanlayıcıyla kendiliğinden çalışmasıdır. Özlük ve açılış bakiyesinin dosyadan alınması en sona bırakıldı. Yazılım çalışma alanlarının bildirim politikaları ve bildirim postası 10 Kasım 2026’da abt alanında bitti. Kütüphane klasörünün yetkisi aynı gün çalışma alanının gruplarından kopyalandı. Elle ayrılmış klasörlerin üzerine yazılmadı. Kişisel menü aynı gün kişinin kendi hareket panosuna bağlandı. Pano içinde bulunulan haftayı açar. PDKS kapı geçişi 19 Kasım 2026’da mola ve devam panosuyla canlıdadır. Saat satırı 09:00, 18:00 ve 15 dakika olarak yazıldı. Gün listesi menüde. 20 Kasım 2026’da pano boş liste açığı kapandı. Anlık durum ve rapor yazıldı. Provaları yerel arayüzdedir. Aynı akşam organizasyon şeması planlandı. 16 Kasım 2026’da mevki kaydı AbtAppServer üzerindeki abt alanına kuruldu. Aynı gün tuval `/apps/organizasyon` sayfasında açıldı ve yayın denendi. Şemanın unvan ve departmana sahip olması ile onay mevkisi aynı gün AbtAppServer imajlarına alındı. Aynı gün pano listesindeki talep eden adı abt imajına girdi. Yanlışlıkla açılan PM HEY alanı ve HEY projesi, TEIAS-Taşınır alanı ve TEIAS-Turnike’deki Turnike panosu kaldırıldı. Yazılım alanı HEY duruyor. İzin talebi abt alanında açılıp onaylandı. Boş gün tavanı ve boş dönem limiti talebi kesmez. Deneme kayıtları silindi. 17 Kasım 2026’da Mng.Ui karşılama mesajı abt alanına kuruldu. Girişten sonra tarihi gelmiş mesajlar ardışık modal olarak açılır. Sayfa yenilemesi yeni giriş sayılmaz. Grup boşsa herkes görür. Yazma `admins`, `managers`, `Yonetim` ve `idari isler` gruplarındadır. İlk mesaj aynı gün yazıldı: MonitraNG’ye hoş geldiniz. Aralığı 17 Kasım 2026 ile 31 Mart 2027’dir. PDKS kapı cümleleri bu kaydın dışındadır.

## DI-01 — Yüklenen dosyaların antivirüs taraması

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Belge indeksi hatası ile aynı turda kapandı. |
| İstek | Document Intelligence’a yüklenen her dosya ClamAV ile taransın. Sonuç hem yükleme bitince hem dosya listesinde görünsün. |

### Akış

Yükleme bugün iki adımdır: MngDocument kaynak kaydını açar, dosyanın kendisi DataGateway üzerinden MinIO’ya yazılır. Tarama bu ikinci adımın hemen ardından çalışır.

Tarama, yükleme isteğinin içinde bekletilmez. Dosya kaydı listeye **taranıyor** durumuyla düşer. Tarama bitince aynı satır güncellenir. Yükleme penceresi kapanmadan önce bu son durumu da gösterir; liste ile aynı alandan okur.

Sonuç kaynak kaydında (`dm_resources`) durur. MngDocument dosyayı indirir, ClamAV ile tarar ve sonucu kaynağa yazar. Liste, yükleme özeti ve indirme kararı bu alana bakar. İçerik indeksi rozetiyle aynı türden bir kolondur.

### Görünen durumlar

| Durum | Anlamı |
|---|---|
| Taranıyor | Dosya duruyor, tarama henüz bitmedi |
| Temiz | Bilinen imzaya rastlanmadı |
| Tehdit | İmza eşleşti |
| Taranamadı | Motor kapalı, zaman aşımı veya dosya okunamadı. Bu durum temiz sayılmaz |

### Tehdit

Kayıt listede kalır. İndirme, önizleme ve Collabora açılışı kapalıdır. Dosya silinmez; karantinaya alınır. Kim yüklediği ve taramanın ne bulduğu durur.

Yeni sürüm yüklenince tarama yeniden çalışır. Sistemin kendi ürettiği dokümanlar kuyruğa girmez. Taranacak olan kullanıcının yüklediği dosyadır.

### Sınırlar

ClamAV imza tabanlıdır. Bilinen zararlıları yakalar. Parolalı arşivin içini ve daha önce görülmemiş bir dosyayı görmez. Motor bellek olarak yaklaşık 1 GB ister. İmza güncellemesi için sunucunun dışarıya çıkması gerekir. AbtApp bu yükü kaldırır.

DataGateway yol haritasında aynı tarama için eski bir taslak vardır (`docs/content/MngDataGateway/support/guides/ROADMAP_MngDataGateway.md`). O taslak uygulanmamıştır. Bu madde, sonucun DI listesine ve yükleme bitişine bağlanmasını da kapsar.

## DI-02 — Belge indeksi hata veriyor

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Antivirüs taraması ile aynı turda kapandı. |

OpenSearch ayaktadır. Eksik dosyada indeks artık ham `404` ile kırılmaz. Toplu indekste bu sonuç «Dosya okunamadı» olur. Metni olmayan dosya ayrı kalır: «Belgeden metin çıkmadı».

27 Ekim’de görülen iki kayıt veri olarak durabilir. `6e430842-d6a6-43b5-8883-e6125a24e362` bir `.txt` yolunu gösteriyordu; dosya MinIO’da yoktu. `fdf11a45-e5b4-4521-a247-0296d84a3960` için metin çıkmamıştı. Kod bu dosyaları geri getirmez.

İş kaydı indeks tetiklemez. İndeks Belge Zekâsının kendi kaydıdır.

## OC-01 — İş kaydındaki dosya ekini kapatmak

| | |
|---|---|
| Durum | Bitti (2026-10-27). |
| Sıra | Alt işten ve görsel akıştan önce. |

Ekler sekmesi kütüphane belgesi seçer veya yeni belgeyi kütüphane köküne ya da alt klasöre yazar. Belgeler Belge Zekâsında kalır; iş kaydı `libraryDocumentIds` ile belge kimliğini tutar. Bağı düşürmek belgeyi silmez. Kütüphaneden silinen belge işte kopuk bağ olarak görünür. İndeks, Belge Zekâsının kendi kaydıdır. İş kaydı indeks tetiklemez.

İş kaydına doğrudan dosya yükleyen liste kapalıdır. Formdaki dosya alanı yükleme kabul etmez. Sunucu `attachments` alanını reddeder. Daha önce iş kaydına yüklenmiş dosyalar bu listede görünmez. Yorum ekleri dosya olarak kalır.

Kök sonradan proje klasörüne dönerse, Operasyon klasörüne bağlı belgeler işte durur ve kopuk sayılmaz. Yeni seçim ve yeni belge yalnızca güncel kökün altına gider.

## OC-02 — Alt iş

| | |
|---|---|
| Durum | Bitti (2026-10-28). |
| Sıra | Dosya eki kapandıktan sonra. Yazılım paketindeki üst iş ve iş tiplerine dayanır. |

Ayrı bir Epic kaydı yoktur. Üst iş normal bir iş kaydıdır. Alt işler `parentItemId` ile bağlanır. Derinlik ikidir; alt işin altına yeni iş girmez.

Yazılım paketinde `type.epic` üst iştir ve altına `type.work` alır. `type.work` alt iş almaz. İş, üst işe bağlanmadan da açılabilir. İzin paketinde alt iş yoktur. Hangi tipin üst olabileceği pakette `childTypeKeys` ile yazılır.

Alt iş aynı workspace’te kalır, kendi kodunu alır ve kendi tipinin akışını kullanır. Üstün durumu altları değiştirmez. Altlar kapanınca üst kendiliğinden kapanmaz. Üst iş, altında iş varken silinmez. Döngü kurulamaz. Üst iş sprinte girmez.

İş profilinde Alt işler bölümü listeyi ve durumu gösterir, yeni alt iş açar. Alt işi olmayan iş aynı bölümden bir üst işe taşınır; bağı değiştirir veya kaldırır. Sprint ve durum bu taşımada değişmez. Pano alt işi normal kart olarak gösterir. Üst işin kartında alt iş sayısı durur. Liste tipi sütun olarak taşımaz; üst iş süzgeci bu dilimde yoktur.

## OC-03 — Görsel durum akışı

| | |
|---|---|
| Durum | Planlandı (2026-10-26). Kod yok. Sıradaki iş. |
| Sıra | Alt iş bitti. Paketin yazdığı geçiş listesini düzenler. |

Tuval, alarm akış laboratuvarındaki kabuktur: palet, düğüm, ok, taslak, yayın. Düğüm durumdur. Ok geçiştir. Geçişte etiket, zorunlu alanlar ve uygulayabilecek grup durur. Kural, otomasyon, posta ve SLA ayrı düğüm olmaz; seçilen okun yanına yazılır. Eşik, toplama ve hata ayıklama düğümleri gelmez. Bu tuval, otomasyon merkezindeki genel iş akışı motoru değildir.

Paket akışı liste olarak taşır. Tuval bu listenin editörüdür. Sihirbaz çizmez. İş kaydı, tipinde akış varsa onu kullanır; yoksa workspace’in varsayılan akışını kullanır.

Tuval seçilen akışın taslağını düzenler. Taslak akış kaydında durur. Sayfadan çıkmak taslağı silmez. Vazgeçmek yayımlanmış listeye döner. Akışta tek başlangıç düğümü vardır. Başlangıcı olmayan taslak yayınlanmaz. Tuvalden açılan yeni durum ad ve kategori sorar. Kategori açık, devam veya kapalıdır.

Yayın, üzerinde iş bulunan bir durumu akıştan çıkarmışsa o işler durumlarında kalır. O durumdan çıkan geçişler kalkar. Düğümün yerini taslak saklar. İş kayıtları bu yeri okumaz.

## OC-04 — Envanter

| | |
|---|---|
| Durum | Duraklatıldı (2026-11-04). Çekirdek ve günlük kullanım abt’de. Katalog paketi yok. |
| Sıra | Görsel akıştan (OC-03) ayrı. Dönüşte kalanlar aşağıdadır. |

Adı **Envanter**. Stok, depo, demirbaş ve zimmet bu adın altındadır. Operasyon Merkezi ağacında klasör bu adı taşır. Altında Zimmet Depo ve Personel Zimmet durur. Dinamik form menüsü **Envanter Yönetimi**dir.

Ayrıntı: [stok, depo, demirbaş ve zimmet](stok_depo_demirbas_zimmet_plani.md). Kurulum katalog paketi değildir. Ayrı bir zimmet servisi yoktur. Kapanış, çalışma alanının geçişindedir.

Abt alanına inenler: ürün grubu, marka, katalog, depo, lokasyon, demirbaş ve yaşam hareketi; mevcut tedarikçi bağı; iki çalışma alanı; üç kapanış kuralı; demirbaş envanteri, personel özeti ve garanti raporları; teslim ve iade tutanakları. Marka serbest metin değildir; `zimmet_markalar` kaydına bağlanır. Form başlıklarında Zimmet öneki yoktur. Demirbaş listesinin adı Demirbaş Envanteri’dir ve `rpt_zimmet_demirbaslar` raporundan açılır.

Çekirdek emanet takibidir. Stok muhasebesi, taşınır defteri ve satınalma bu dilimin dışındadır.

### Bu turda kapanan

- Teslim, demirbaşın depo ve rafını temizler. İade, depo ve rafı iş kaydından yeniden yazar; kişi ve zimmet iş kodunu siler. Envanter listesinde Depoda süzgeci zimmetli satırı göstermez.
- Demirbaş formunda durum, kişi, depo, raf ve giriş tarihi kilitlidir. Konum ve kişi geçişten değişir.
- Demirbaş envanteri ürün grubunu ve markayı gösterir, ikisini de süzer. Grup katalogdaki bağdan okunur. Depoda, zimmetli, bakımda, hurda ve kayıp süzgeçleri listede durur.
- Demirbaş satırında yaşam kaydı durur. Zaman çizelgesi `zimmet_demirbas_hareketleri` kaydından okunur. İade, son iş kodunu silince hikâye kaybolmaz. Kanıt belgesi, klasörü tanımlıysa bağlanır.
- Teslim ve iade geçişi tutanağı kendisi yazar. Şablon, çıktı klasörü ve satır filtresi rapor bağındadır. Teslim ve iade düğmeleri yalnız zimmetli satırda görünür. Üretilen belge ilgili yaşam satırına bağlanır.
- Katalog formunda kayıt belgeleri kartı vardır. Kök klasör boşsa kart görünmez. Abt’de kart Envanter / Kataloglar klasörünü açar.
- Belge davranışı form, rapor ve geçiş ayarındadır. Arayüzde zimmete özel bir dal yoktur. Tutanak gövdesi `ReportingZimmetTutanakDocxFactory` iskeletidir; istek anında kullanılmaz.

AbtApp’e 3 Kasım 2026’da indi: `mngui` 6.0.35, `mngkeeper` 1.3.17, `mngoperations`, `mngdocument`. Commit `4c7691ed`. Odak test sunucusu bu turda yenilenmedi.

### Aralık 2026 — fiş ve imza

Günlük zimmet, Operation Core geçişinden ayrı fişlere alındı. Menü **AnkaraBT-Envanter**. Tanımlamalar, giriş fişi ve teslim fişi dinamik formdur. Eski çalışma alanları durur; yeni ekran onları çağırmaz.

Teslim fişi taslaktan teslim edilir. Teslim eden oturumdaki kişidir. Tutanak Word şablonu `ZIMMET-TUTANAK` ile üretilir. İmza kutuları şablonda yoktur. Teslim eden ve teslim alan telefondan ayrı imza atar. İkinci imza aynı PDF’i günceller. Teslim alan imzalayınca kabul bekleyen demirbaş zimmetli olur. **İmzayı doğrula**, imzada saklanan kodu güncel tutanakla karşılaştırır.

Tanımlamalarda Ayarlar tek sayfadır. Kayıt `zimmet_ayarlar`. Seçilen envanter yönetim grupları ve Manager grubu bütün teslim fişlerini görür. Diğer kişiler yalnız kendi fişlerini görür. Ayrıntı `docs/ankarabt/dev/envanter/current_status.md`.

İade, zimmetlerim ve etiket bu turda yok.

### Dönüşte

- İade fişi ve iade tutanağı. Grup bağının adı Ayarlar sayfasında yazılır.
- Üretici seri numarası demirbaşa yazılır. Grup bayrağı, seri listesi boşsa üretilmiş numaraya izin verir.
- Garanti bitişi, katalogdaki ay ile giriş tarihinden hesaplanır.
- Hurda ve kayıp bir geçişle işlenir. Sözlük ve liste süzgeci durur. Bakımda geçiş oku yoktur. Formdan işaretlenmez.
- Satınalma çalışma alanı depo girişine bağlanır.
- Ürün görseli. Katalog belgesi (broşür, teknik föy) bağlanabilir; bu bir görsel alanı değildir.

Miktar bakiyesi (bir satırda adet) ayrı bir stok kartıdır. Bu gövdeye girmez.

İzin paketi ayrıca konuşulur. Yazılım paketi (`software` `1.3.4`) katalogdadır. Kurulum bugün kütüphane alt klasörü olan paketi kurmaz. Envanter klasör veya hazır belge taşırsa o adım da açılır.

## OC-05 — Sprint ve proje bağlantısı

| | |
|---|---|
| Durum | Sprint dilimi bitti (2026-10-28). Proje bağlantısı sonraya bırakıldı. |
| Sıra | Uygulama sırasının dışında. |

Sprint kaydı çalışma alanına aittir. Bir alanda tek aktif sprint vardır. Kapanış işin durumunu değiştirmez. Bitmeyen iş yerinde kalır. Üst iş sprinte girmez. Liste, üyeliği ve pano süzgeci bu dilimdedir. Hız ve burndown yoktur.

Sprint, takvim ve Gantt sekmeleri çalışma alanı ayarındadır (`settings.views`). Anahtar yoksa sekme kapalıdır. Yazılım paketi kurulumda yalnızca boş anahtarı açar; kullanıcının kapattığı anahtarın üstüne yazmaz.

Proje ile workspace arasındaki iletişim bu sıranın dışındadır. Sihirbaz proje sormaz. «Proje» tipi, Projeler kaydına bağ değildir. Yeni workspace bağsız açılır.

## OC-06 — Yazılım sürecini pakete toplamak

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Sprint diliminin kapanışı. Yeni ekran açmaz. |

Yazılım paketi `1.4.0` durumları, geçişleri, tipleri, formu, profili ve panoyu kurar. Paket dosyası durum renklerini, profil bölümlerini, Vade, Başlangıç ve İzleyenler etiketlerini, öncelik kataloğunu, formun varsayılan önceliğini, liste sütunlarını ve kanban kartındaki alanları taşır. Kurulum, sprint, takvim ve Gantt görünümünü yalnızca anahtar boşsa açar.

Paket bu parçaları veri olarak taşır. Kurulum, aynı adlı önceliği ve havuz alanını ikinci kez açmaz; alanda varsa onu seçer. Formun varsayılan önceliği paketten gelir. Liste sütunları ve kart alanları paket kaydındadır. Kurulum kodu yazılım kelimelerini tanımaz.

Sprint motorun kaydıdır. Paket yalnızca «bu alan sprint kullanır» der. İzin, stok ve demirbaş paketleri bunu demez; sprint sekmesi onlarda açılmaz. Deneme işleri ve sprint kayıtları pakete girmez. Her kurulum boş alan açar.

## OC-07 — Takvim görünümü

| | |
|---|---|
| Durum | İlk dilim bitti (2026-10-28). |
| Sıra | Görsel akıştan önce açıldı. İlk dilim kapandı. |

Takvim, çalışma alanının sekmesidir. Panonun üçüncü görünümü değildir. Sekme `settings.views.calendar` açıksa görünür. Kişinin ajandası değildir. Toplantı, izin veya dış takvim bağlanmaz.

Ay görünümü, içinde bulunulan ayı açar. Hafta pazartesi başlar. Günün işi, vadesi o güne düşen kayıttır: no, başlık, durum, atanan. Vadesi olmayan kayıt günlere yazılmaz; ayın altında Tarihsiz listesinde durur. Nokta, durumun tema rengidir.

Sprint bandı, sprint görünümü açıksa sprintin kendi başlangıç ve bitişindedir. Bant, tarihsiz işi güne koymaz. Takvim başlangıç tarihini okumaz. Sürükleyerek tarihi değiştirmek, hafta görünümü ve başlangıç-bitiş aralığı bu dilimde yoktur.

## OC-08 — Gantt

| | |
|---|---|
| Durum | İlk dilim bitti (2026-10-28). |
| Sıra | Takvimle birlikte açıldı. İlk dilim kapandı. |

Gantt, çalışma alanının sekmesidir. Panonun dördüncü görünümü değildir. Sekme `settings.views.gantt` açıksa görünür.

Çubuğun boyu takvim günüdür. Başlangıç ve vade birlikte aralığı kurar. Biri varsa çubuk bir gündür. İkisi de yoksa kayıt Tarihsizdedir. İş puanı boyu belirlemez. Çubuğun rengi durumun tema rengidir. Profildeki geçiş düğmesi, gidilecek durumun rengini kullanır. Bağımlılık oku yoktur. Çubuğu sürüklemek tarihi yazmaz.

Satır iş kaydıdır. Üst iş grup satırı değildir; ayrı satırda durur. Sprint bandı, sprint görünümü açıksa takvimdekiyle aynıdır.

## OC-09 — Sprint raporu

| | |
|---|---|
| Durum | Konuşuldu (2026-10-28). |
| Sıra | Yazılım paketi toplandı. Belge üreticisine ve çalışma alanı kütüphanesine dayanır. |

Rapor, motorun ürettiği sabit bir PDF değildir. Yazılım paketi bir belge şablonu gösterir. Üretim, sprintin adını, amacını, tarihini, durumunu ve iş tablosunu şablona basar. Tabloda no, başlık, durum, atanan, öncelik ve iş puanı durur. Reddedilen iş satırda kalır. Hız ve burndown hesaplanmaz.

Dosya, çalışma alanının kütüphane klasörüne yeni bir belge olarak yazılır. Önceki raporun üstüne yazılmaz. Aktif sprintten de alınabilir. Üretilen belge sistem belgesidir. Antivirüs kuyruğuna girmez.

Kurulum, kütüphane alt klasörü olan paketi bugün kurmaz. Şablon bu yüzden belge üreticisinin şablonudur. Paket yalnızca şablonun anahtarını taşır. Çıktı kütüphaneye sonradan düşer.

## OC-10 — Yazılım paketi özet panosu

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Yazılım paketi toplandı. Help Desk paketinden önce kapandı. |

İki pano vardır. İkisi de kanban değildir. `op_dashboards` kaydıdır. Genel pano tasarımcısındaki personel panosu bu işe girmez.

**Yazılım özeti** varsayılandır. Sprint bilmez. Üstte dört durum kartı durur: Yeni, Geliştirmede, İncelemede, Testte. Yanında açık işlerin puan toplamı vardır; aynı kart puanı yazılmamış açık işi de sayar. Ortada iki grafik vardır: açık puan durumlara bölünür, Yeni işler önceliğe bölünür. Altta iki liste vardır: incelemedeki işler ve kişiye atanmış açık işler. Satırda no, başlık, durum, atanan ve iş puanı durur.

**Sprint** ikinci panodur. Varsayılan değildir. Sprint görünümü kapalı alanda kurulmaz. Üç kart vardır: sprintteki iş, sprintte açık puan, sprintte kapanan puan. Bir grafik sprintteki işi duruma böler. Liste sprintin işlerini aynı satırla gösterir. Aktif sprint yoksa pano boş kalır. Hız ve burndown yoktur.

Grafik yazısı açık ve koyu temayı şablondaki grafiklerden okur. Açık iş sorgusu kapanmış kaydı saymaz. Yerel alanda pano **Yazılım geliştirme** çalışma alanına kuruldu.

## OC-11 — Özet panoyu yazılım paketine koymak

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | OC-10 ile aynı turda kapandı. |

Yazılım paketi `1.5.0` iki panoyu taşır. Kurulum `op_dashboards` yazar. Aynı adlı pano varsa ikincisini açmaz ve duran panonun üzerine yazmaz. Yeni kurulan alan Yazılım özeti ile açılır. Sprint panosu, sprint görünümü açıksa kurulur. Kurulu bir alan bu sürümü açık yükseltmeyle alır. Yerel **Yazılım geliştirme** alanı bu sürümle açıldı.

## OC-12 — Help Desk çalışma alanı

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Yazılım panosu pakete girdikten sonra kapandı. |

Help Desk ayrı bir pakettir: `helpdesk` `1.0.0`. İzin, stok ve demirbaş gövdeleri bu iş değildir. Sprint ve iş puanı yoktur. Aynı paket iki kuyruk açar. Ayrım çalışma alanındadır.

Tipler Talep, Hata ve Değişikliktir. Yeni kayıt Talep olarak açılır. Durumlar Yeni, İşlemde, Beklemede, Kapatıldı ve Reddedildi. Geçişler Üstlen, Beklet, Sürdür, Kapat, Reddet ve Yeniden açtır. Bekletme, kapatma ve reddetme yorum ister. Üstlenme ve yeniden açma atanan kişi ister. Öncelikler yazılım paketiyle aynıdır: Acil, Yüksek, Normal, Düşük. Varsayılan Normal. Alanlar başlık, açıklama, tip, öncelik, talep eden, atanan, izleyenler ve vadedir. Konu listesi pakette yoktur.

Pano adı Kuyruktur. Varsayılan özet Yardım özetidir. Dört kart Yeni, İşlemde, Beklemede ve bana atanan açık işi sayar. İki grafik açık kayıtları önceliğe ve tipe böler. İki liste yeni kuyruğu ve bana atanan açık işi gösterir. Bana atanan kart çalışma alanına kilitli değildir; kişinin alandaki bütün açık işini sayar.

Yerelde iki alan açıldı: **Monitra Yardım** (`MYD`) ve **IT Help Desk** (`IT`). Görme ve düzenleme managers ve admins gruplarındadır. Üç çalışma alanı kütüphanesinde Yonetim ve Abt Calisan tam yetkilidir.

## OC-13 — Operasyon klasörünün adı

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Kütüphane kökü açıldıktan sonra. Görünen adı düzeltir. |

Bağı olmayan çalışma alanı `Dökümanlar / Operasyon` altında durur. Klasörün görünen adı çalışma alanının adıdır. Kod (`WS-0004`) klasör adı değildir. Bağ `op_workspaces.diFolderId` alanındadır. Çocuklar, dosyalar ve yetkiler bu ad değişince yerinden oynamaz.

26 Ekim planında görünen adın klasör adı olmayacağı yazıyordu. O kural bu maddeyle değişti. Alanın adı sonradan değişirse klasör kendiliğinden yeniden adlandırılmaz. Klasör hâlâ kod adındaysa, kütüphane ilk açıldığında alanın adına çekilir. Kullanıcının kendi verdiği ad yerinde kalır.

Projeye bağlı çalışma alanı ayrı Operasyon klasörü açmaz. Projenin klasörünü kullanır: `Dökümanlar / Projeler / {proje kodu}`.

Yerelde üç klasör ada çekildi: Yazılım geliştirme, Monitra Yardım, IT Help Desk. Bağı olmayan boş klasörler silindi. İçinde dosya olan ve çalışma alanına bağlı olmayan `WS-0003` duruyor.

## OC-14 — Geçişte dataset sorgusu

| | |
|---|---|
| Durum | Bitti (2026-11-04). |
| Sıra | İzin talebinin düşen günü, çakışması ve tavanı bu aksiyonu bekler. Görsel akıştan (OC-03) ayrıdır. |

Geçiş, kayıt yazılmadan önce dataset’teki adlandırılmış sorguyu çalıştırır. Parametreler iş kaydından gelir. İstemcinin gövdesi parametre olmaz. Sonuç, seçilen alanların üstüne yazılır. Kullanıcının aynı alana yazdığı değer durmaz. Dönen adet veya sayı, bugünkü koşul diliyle kıyaslanır. Koşul bozulursa geçiş durur.

Yönetici sorgu metni yazmaz. Dataset’te duran sorguyu seçer. Aynı geçişte birden fazla sorgu üstten alta çalışır. Boş gün tavanı ve boş dönem limiti aşım değildir. 11 Kasım 2026’da yıllık iznin yazılmamış tavanı talebi kesiyordu; sorgu düzeltildi. Türdeki tavan durur.

Kural penceresine yeni bir adım girer. Sorgu, koşuldan ve sonraki aksiyonlardan önce durur. Alan yazma, satır oluşturma ve satır güncelleme onun yazdığı alanı kullanır. Ayrı bir tanım sayfası açılmaz. Geçiş listesi durum sırası olarak kalır.

Bu aksiyon izin kelimesi taşımaz. İzin talebi ilk kullanıcısıdır. Onaya göndermede sırayla talep kuralı, düşen gün, açık dönem, yazım anahtarı, çakışma ve tavan çalışır. Talep kuralı doğumun bitişini yazar. Çıkış, kapalı tür, cinsiyet, mazeret nedeni, belge, yarım gün ve yerine bakacak kişi koşulla geçişi durdurur. Çakışma adedi ve gün tavanı da öyle. Bloke, kullanım ve iade bugünkü satır yazma aksiyonuyla bu sayıdan üretilir. Dönem açılışı, bant farkı, tatil yılı ve özet satırı bu aksiyon değildir. Onların geçişi yoktur. Onlar DG-01’dedir.

Ayrıntı: [personel izin planı](dev/izin/personel_izin_plani.md).

## OC-15 — Bildirimler ve bildirim postası

| | |
|---|---|
| Durum | Bitti (2026-11-10). |
| Sıra | Yedi yazılım çalışma alanı abt alanına indikten sonra. |

Yedi yazılım çalışma alanında altışar bildirim politikası açıktır: HEY, CarbonIT, TAS-DHMI, TAS-TEI, Caykur, WebPortal, ERP. Kanal e-posta ve uygulama içidir. İş açılınca atanan ve izleyenler gider. Geliştirmede, Testte ve yeniden açılışta aynı kişiler gider. Tamamlandı ve Reddedildi’de talep eden de eklenir. İşlemi yapan kişi alıcıdan düşer. E-posta `work-item-created` ve `work-item-transitioned` şablonlarını kullanır. Uygulama içi şablonlar bunların `-inapp` karşılıklarıdır.

Monitra Yardım, IT Help Desk ve Tasarım bu politikalara girmedi. Mesaj sekmesi (`@message_templates`) bu işe girmedi.

Posta, domain kaydındaki SMTP ile `webmaster@ankarabt.com` adresinden çıkar. Deneme kayıtları HEY-0001, HEY-0002 ve HEY-0003 `smeral@ankarabt.com` adresine ulaştı.

Şablon önizlemesi örnek iş metnini korur. Adı ve logoyu oturumdaki domainden basar. Örnek bağlamdaki Odak markası ekranda kalmaz. Varsayılan düzenin başlığı satır içi renkle yazılır; mor bant ve beyaz şirket adı posta istemcisinde durur. `abt` logo adresi `https://ankarabt.com/images/logo-white.png` oldu. Logo açık renktir ve mor bandın üstünde durur.

## OC-16 — Kütüphane klasörünün yetkisi

| | |
|---|---|
| Durum | Bitti (2026-11-10). |
| Sıra | Bildirim postası kapandıktan sonra. |

Bağımsız klasör Belge Zekâsı’nda kalır. Çalışma alanına bağlı klasörün iznini alanın görme, düzenleme ve yönetim listesi yazar. Proje klasörünün iznini projenin iş alanı yazar. Toplantı alanı aynı klasörü açar, izin yazmaz.

Görme `view` ve `download` alır. Düzenleme `create`, `edit`, `delete`, `upload` ve `move` ekler. Yönetim `share` ekler. Sahip grubu belge izni almaz. Listeler boşsa klasör mirasa döner. Doluysa miras kırılır. Alt klasörün kırık mirasına dokunulmaz.

Kök izin son kopyayla aynıysa yeniden yazılır. Farklıysa klasör ayrılır ve üzerine yazılmaz. Kütüphane paneli “Klasör yetkisi alandan ayrıldı” der. Yönetim grubu veya `share` yetkisi “Alandan yeniden yaz” ile güncel listeyi basar. Kopya, klasör ilk açılınca, genel sekme kaydedilince ve proje bağı değişince çalışır.

10 Kasım 2026 abt turu yazılanlar: HEY Dev-ÇŞB ve Yonetim, TAS-DHMI Dev-DHMI ve Yonetim, TAS-TEI Dev-TEIAS ve Yonetim, Caykur Dev-Caykur ve Yonetim, WebPortal ve ERP Dev-PTT ve Yonetim. PM ASYS ile Zimmet Depo Yonetim. Personel Zimmet, Personel izin ve Tasarım Abt Calisan, Yonetim, admins ve managers. PM HEY’in klasör yetkisi bu turda yazılmadı. 11 Kasım 2026’da bu alan panosu, akışı, formu, profili, kuralı ve kütüphane klasörüyle birlikte kaldırıldı. Yanındaki HEY projesi de kaldırıldı. Yazılım çalışma alanı HEY (WS-0013) ve onun klasörü duruyor.

Ayrılanlar durdu: Monitra Yardım ve IT Help Desk üzerinde Abt Calisan, Yonetim, admins ve managers. CarbonIT klasöründe CarbonIT ve Yonetim duruyor. Dev-CarbonIT bu turda yazılmadı. Yeniden yaz, Dev-CarbonIT ve Yonetim basar.

## OC-17 — Kişisel hareket panosu

| | |
|---|---|
| Durum | Bitti (2026-11-10). |
| Sıra | Kütüphane yetkisi kapandıktan sonra. |

Giriş menüsündeki Kişisel, kişinin kendi hareket panosuna bakar. Adres ana sayfadır. Pano dashboard kaydıdır, slug `personel`. Yönetici menüsündeki Personel hareketi aynı kaydı açar ve başkasını seçebilir. Kişisel sayfa kişiyi kendine kilitler. Yönetici olmayan kişi `/dashboards/personel` adresine girmez.

Açılış, içinde bulunulan haftadır. Hafta İstanbul takviminde pazartesiden pazara gider. Açık iş sayısı ve açık iş listesi aralıktan bağımsızdır. Kapanan iş, puan, toplantı ve belge haftanın içindendir.

Üstte üç sayı durur: açık iş, kapanan iş, iş puanı. İş listesinde kod etiket olarak durur. Toplantı ve belge tablo değildir. Satırda başlık, zaman ve durum etiketi vardır. Boş kutuda sayfalama yoktur.

16 Kasım 2026 akşamı pane kimlik şeridi, açık yıllık izin bakiyesi, şemadan yönetici, fotoğraf, açık işin açılış tarihi ve yeni sekmede iş profili eklendi. Toplantılar haftalık takvimdedir. Zimmet bu pane girmedi. Ayrıntı [personel hareket panosu](dev/personel/personel_hareket_panosu.md). `abt` menüsündeki Kişisel kaydı `/` adresine alındı.

## OC-18 — Pano listesinde talep eden

| | |
|---|---|
| Durum | Bitti (2026-11-11). |
| Sıra | Help Desk panosunun liste sütunu. Görsel akıştan ayrı. |

Liste, talep edeni ek alan sanıyordu. Talep eden iş kaydının üst alanıdır. Hücre bu yüzden tire basıyordu. Liste kartı alanı taşır. Kişi çözümlemesi kimliği ada çevirir. Sütun adı panoda duruyorsa o ad kullanılır. Yoksa «Talep eden» yazılır.

Abt imajları aynı gün yenilendi. MngOperations liste yanıtına talep edeni koyar. Mng.Ui hücreyi kişi adıyla basar. Monitra Yardım kuyruğunda ad görünür. Tarayıcı eski paketi tutuyorsa sayfa sert yenilenir.

Operations imajı kalkınca DataGateway de yeniden kalktı. Arayüz nginx’i eski adresi tuttuğu için ana sayfa 502 verdi. Nginx yenilenince site düzeldi. Sonraki arayüz imajı bağımlılıkları yeniden kurmadan alındı.

## OC-19 — Abt alanındaki fazla kayıtlar

| | |
|---|---|
| Durum | Bitti (2026-11-11). |
| Sıra | Yazılım alanları kurulduktan sonra. Yeni alan açmaz. |

Yanlışlıkla açılan PM HEY çalışma alanı ve HEY projesi silindi. Yazılım alanı HEY duruyor. TEIAS-Taşınır alanı akışı, panosu, bildirimleri, formu, profili ve kendi kütüphane klasörüyle silindi. Paylaşılan TEIAS klasörü duruyor. TEIAS-Turnike altındaki Turnike panosu silindi. HikVision varsayılan pano olarak duruyor.

## DG-01 — Sorgunun satırlarını yazmak

| | |
|---|---|
| Durum | Bitti (2026-11-04). |
| Sıra | OC-14’ten ayrıdır. İzin dönem açılışı, bant farkı, tatil yılı ve özet bu adımı bekler. |

DataGateway’de durur. İş kaydı ve geçiş yoktur. MngOperations bu yola girmez. Yazma, sorgunun içine gömülmez.

Aksiyon dataset üzerinde kayıtlıdır. Çalıştıran serbest sorgu metni göndermez. Kayıtlı aksiyonu seçer.

| Parça | Anlamı |
|---|---|
| Kaynak | Dataset ve adlandırılmış sorgu |
| Parametre | Çağrıdan gelen değer. Dönem açılışında bugünün tarihidir |
| Hedef | Satırların yazılacağı dataset |
| Anahtar | Aynı satırı tanıyan alanlar |
| Yazma | `atla` veya `yenile` |

`atla`, anahtar duruyorsa satıra dokunmaz. `yenile`, anahtar duruyorsa satırın üstüne yazar. Yüz satırdan biri düşerse öncekiler durur. Sonuç yazılan, atlanan ve düşen sayısını verir.

Zamanlayıcı ve form düğmesi aynı aksiyonu çağırır. Düğme «kayıtlı aksiyonu çalıştır»dır. İzin ekranı değildir. İzin ayar formunda dört düğme durur: dönemi aç, bant farkı, tatil yılını aç, özeti yenile. Özet aksiyonu `afterWrite` taşır. Hareket satırı yazılınca, değişince veya silinince özet bir kez yenilenir. Aksiyonun kendi yazdığı satır ikinci bir tur açmaz. Zamanlayıcı kaydı henüz yoktur. DataGateway imajı 4 Kasım 2026 akşamı bu bayrakla yenilendi.

İzin dört aksiyon seçer. Formül sorgudadır.

| Aksiyon | Yazma | Anahtar |
|---|---|---|
| Dönem açılışı | Atla | Personel, dönem, hareket |
| Bant farkı | Atla | Personel, dönem, bant |
| Tatil yılını aç | Atla | Tarih |
| Özet | Yenile | Personel, dönem, tür |

Ayrıntı: [personel izin planı](dev/izin/personel_izin_plani.md).

## IZN-01 — Personel izin kurulumu

| | |
|---|---|
| Durum | Yapılıyor (2026-11-11). Sözlük, çalışma alanı, kısa zincir, talep kuralları, form, iki rapor ve özet yenileme abt alanındadır. Talep açılıp onaylandı. |
| Sıra | OC-14 ve DG-01 bitti. Sıradaki iş zamanlayıcıdır. Dosyadan özlük ve açılış bakiyesi en sona bırakıldı. |

Sözlükler dataset’tedir: personel kartı, ayarlar, kıdem bantları, türler, mazeret nedenleri, tatil kalıpları, gerçekleşen tatil günleri, hareket ve özet. Formüller adlandırılmış sorgudadır. MngOperations’a izin hesabı yazılmadı.

Çalışma alanı `Personel izin`, önek `IZN`. Zincir kısadır: taslak, yönetici onayı, onaylandı, reddedildi, iptal. Onay ve red `Yonetim` grubundadır. İK adımı yoktur; çalışma alanı ayarından sonra eklenebilir. Onaylanınca kütüphanede `IZN_FORM` ile izin formu üretilir ve işe bağlanır. Şablon Document Intelligence’ta durur. Yeniden kurulum mevcut şablonun üstüne yazmaz.

Varsayılan akış çalışma alanındadır: `IZN - Ana akis`. Tip genel olduğu için akış tipe yazılmadı. Akış boşken talep açılmıyordu. Talep formunda ve profilde ikinci açıklama alanı yoktur. Açıklama çekirdek alandır. Onay formundaki açıklama satırı bu alandan dolar.

11 Kasım 2026’da dört sorgu düzeltildi. Talep hakkı çalışır: personel kendisi, yönetici ekibi, İK herkes. Kişi kimliği metin olduğunda sorgu düşüyordu; kimlik dizi değilse tek elemana sarılır. Açık dönem, işe giriş metnini tarihe çevirmeden okuyordu. Gün tavanı ve dönem limiti hiç yazılmamışsa aşım sayılırdı. Boş tavan sınır değildir. Yıllık iznin tavanı ve dönem limiti boştur; kıdem bantlarına dokunulmadı. Babalık, evlilik ve ölüm tavanı durur. Ücretsiz iznin 30 günlük dönem limiti durur.

Aynı gün girilen deneme kayıtları silindi. İkisi de `IZN-0001`, başlığı Serkan Deneme, yıllık izin ve onaylıydı. Hareket satırları da silindi. Silme özeti yeniledi. Dönem bakiyesi 0’a döndü.

İki rapor vardır: kişi bakiyesi ve dönem kullanımı. Kaynak özet satırıdır. Personel satırı olmadığı için listeler boştur. Yan menüye madde eklenmedi.

Yerine bakacak kişi personel kartından seçilir. Tür listesi yalnız açık türleri gösterir. Cinsiyeti boş kişi yalnız herkese açık türleri görür. Bu süzme yerel arayüzdedir. Yayınlanan `app.ankarabt.com` imajı henüz bu süzmeyi ve onayda form doldurmayı taşımaz. Geçişi durduran kurallar sunucudadır.

| Kalan | |
|---|---|
| Zamanlayıcı | Dönem açılışı, bant farkı ve tatil yılı kendiliğinden çalışsın. Düğmeler durur. |
| Yan menü | Form, pano ve raporlar menü yöneticisinden girer. |
| Arayüz imajı | Talep alanlarının forma yazılması ve kütüphane bağının yayınlanan imaja girmesi. |
| Dosya | Özlük ve açılış bakiyesi en sonda, birlikte ve elde işlenir. |

Ayrıntı: [personel izin planı](dev/izin/personel_izin_plani.md).

## MT-01 — Toplantı günü ve seri

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Toplantı modülünün tabanı. |

Seri bir kalıptır. Günler `mt_meetings` satırıdır. Günün kendi tutanağı, kalıptan ayrı gündemi, davetli dışında bir katılım durumu, katılım notu, farklı katılımcı listesi, görevlendirmesi veya değişmiş saati varsa seri kaydı o günü yeniden yazmaz.

Toplantı penceresi sekmelerden oluşur: olay, katılımcılar, gündem, tutanak, ekler, görevlendirmeler, davet. Sayfa takvimle açılır. Liste, arama, özet, rapor ve ayarlar onun yanındadır.

## MT-02 — Toplantı konusu

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Arama ve özete zemin. |

Konu düz bir listedir: ad, kısa kod, renk, arşiv. Ağaç yoktur. Konu Ayarlar’da tanımlanır. Toplantı ve seri onu listeden seçer. Seri kaydı, konusu ayrıca seçilmemiş günlere konuyu kopyalar. Günün konusu seriden ayrıldıysa yalnız o alan korunur; başlık ve saat yine kalıptan gelir. İptal gri kalır. Diğer günler konunun rengini takvimde kullanır.

## MT-03 — Ekler

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Gündem ve tutanaktan ayrı. |

Ek, o güne bağlanan bir kütüphane belgesidir. Dosya kopyalanmaz. Kütüphaneden seçilir, taranarak yüklenir veya boş bir sayfa olarak açılır. Gündem ve tutanak ek sayılmaz. Seri kaydı ekleri değiştirmez. Toplantı silinince bağ silinir; belge kütüphanede kalır.

## MT-04 — Arama

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Konu ve eklerden sonra. |

İki kip vardır. Toplantı araması kaydın kendi alanlarına bakar. Üstte başlık ve tarih durur. Gelişmiş satırlar birlikte aranır: başlık, yer, konu, durum, düzenleyen, katılımcı, kurum dışı kişi, katılım durumu, seri, tutanak, gündem belgesi, ek, görevlendirme. Katılımcı birden fazla kişi alır. Şunlardan biri, hepsi ve hiçbiri ayrıdır.

İçerik araması en az üç karakter ister. Gündem metnine, tutanağa ve indekslenmiş eklere bakar. Sonuçta rol ve kısa parça görünür. İndeksi dolmamış ek bu listede çıkmaz.

## MT-05 — Katılım notu ve kurum dışı kişiler

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Aramadan sonra. |

Not, katılımcının o güne ait satırındadır. Belge ve tutanak değildir. İsteğe bağlıdır. Notu olan günün katılım listesini seri kaydı silip baştan yazmaz.

Kurum dışı kişiler Ayarlar’da tanımlanır. Giriş hesabı değildir. Toplantı ve seri onları listeden seçer. Bir toplantıda veya seride kayıtlı kişi silinmez.

## MT-06 — Konuya göre özet

| | |
|---|---|
| Durum | Bitti (2026-11-01). Varsayılan pano bu şekliyle yeterli. |
| Sıra | MT-05 bitti. |

Özet, takvimden sonraki görünümüdür. Üstte dört sayı durur: yaklaşan gün, tutanağı eksik gün, açık görev, gecikmiş görev. Yaklaşan, başlangıcı şu andan sonra olan ve 14 günü aşmayan gündür. Tutanağı eksik, bitişi geçmiş, son 30 günün içinde kalan ve tutanak belgesi olmayan gündür. Gecikmiş, termini İstanbul takviminde bugünden önce olan açık görevdir. Bugün terminli olan gecikmiş sayılmaz.

İki grafik vardır. İlki önümüzdeki 14 günü gün gün, konunun rengiyle böler. Sütun, o günün yaklaşan kayıtlarını listede öne alır. İkincisi açık görevleri konuya göre, gecikmemiş ve gecikmiş olarak ayırır. Çubuk o konunun görev listesine iner. Sayı kartı ilgili sütuna iner.

Altta konular aynı üç listeyle durur. Konusu olmayanlar Konusuz başlığındadır. Üçü de boş olan konu gizlenir. İptal edilmiş gün hiçbir yere girmez. Kişisel pano ve sürüklenebilir kutu yoktur.

## MT-07 — Konu raporu

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | MT-06 bitti. |

Rapor, özetin ardından ayrı bir görünümdür. Bir konu ve bir tarih aralığı seçilir. Aralık varsayılan olarak içinde bulunulan İstanbul ayıdır. İptal edilmiş günler girmez. Konusu olmayanlar Konusuz başlığındadır.

Her satırda tarih, başlık, durum, tutanak ve görevler durur. Açık görev önce gelir. Tamamlanan görev de listelenir. Başlık toplantıyı açar. Tutanak belgesi varsa önizlenir. İstenirse aynı liste kütüphanede boş bir sayfaya yazılır. Sayfa, tutanakların gövdesini taşımaz; günün adını, durumunu, tutanak adını ve görevleri yazar. Yeni bir belge motoru açmaz.

## MT-08 — Açık güne Word tutanağı

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | MT-07 ile birlikte. |

Toplantı penceresi açıkken ve gün kayıtlıyken aktarım, dosyayı o günün tutanağı yapar. Gün planlandıysa yapılmışa döner. İptal edilmiş gün yapılmışa çevrilmez. Günün gündemi, katılım listesi ve görevleri silinmez. Belgeden gelen kişi listede yoksa kurum dışı ve katıldı olarak eklenir. Belgeden gelen görev, mevcut görevlerin ardına yazılır. Günün tutanağı zaten varsa değiştirmeden önce sorulur. Önceki kütüphane dosyası durur. Kayıtsız günde önce toplantının kaydedilmesi gerekir. Pencere kapalıyken araç çubuğundaki aktarım, takvimde günü olmayan eski bir tutanak için yeni bir yapılmış gün açmaya devam eder.

## MT-09 — Seri kaydının hızı

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | MT-01 kuralının üstüne. |

Seri kaydı, alanları ve katılımcı üyeliği kalıpla aynı olan düz günü yeniden yazmaz. Görev ve katılım toplu okunur. İstisna kuralları aynı kalır: tutanak, not, davetli dışı katılım, görev, ayrılmış gün, iptal ve güne özel konu korunur. Güne özel oda da yalnız o alanda korunur.

## MT-10 — Davet postası

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Seri kaydından sonra. |

Davet, açık olan güne aittir. Serinin bütün günlerine tek düğmeyle posta gitmez. Kayıt sırasında kendiliğinden gönderilmez. Toplantı penceresindeki Davet sekmesi alıcıları ve o güne ait gönderim kayıtlarını gösterir. Kayıt zamanı, türü, kime gittiğini, kime gitmediğini ve sonucu tutar. Postanın kendisi saklanmaz.

Daha önce davet gitmemişse düğme davet gönderir. Davet gitmiş bir günde başlık, saat veya yer değiştiyse güncelleme gider. Davet gitmiş gün iptal edildiyse iptal bildirimi gider. Hiç davet gitmemiş bir iptal için düğme kapalı kalır. Adresi olmayan kişi listede durur, postaya girmez. Her kişiye ayrı posta gider.

Ayarlar’daki Bildirimler sekmesi üç satır tutar: davet, güncelleme, iptal. Her birinin anahtarı ve şablonu vardır. Üçü de kapalı başlar. Şablon seçilmeden veya anahtar açılmadan gönderilemez.

## MT-11 — Oda ve çakışma

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | En son toplantı işi. |

Yer serbest metin olarak kalır. Oda, kendi takvimi olan bir yerdir: ad, isteğe bağlı kapasite, arşiv. Oda Ayarlar’da tanımlanır. Toplantı ve seri onu listeden seçer. Takvimde bir oda seçilince yalnız o odanın günleri görünür. Seri günü serinin odasını kullanır. O gün için başka oda seçilirse yalnız o günün odası ayrılır.

Aynı odada süreleri kesişen iki gün kaydı durdurmaz. Uyarı çıkar ve kayıt istenirse yine yapılır. İptal edilmiş günler uyarıya girmez. Takvim dosyası ve kabul-ret yoktur.

## EG-01 — Kullanıcı eğitim seti

| | |
|---|---|
| Durum | Bitti (2026-11-01). |
| Sıra | Ürün kodu değildir. Sayfalar kütüphanededir. |

Yer `Dökümanlar / MonitraNG / Eğitim`dir. Dört klasör vardır.

| Klasör | Sayfa |
|---|---|
| Proje | 22 |
| Kütüphane | 11 |
| Operasyon Merkezi | 13 |
| Toplantılar | 12 |

Proje sayfaları proline eğitiminden kopyalandı. Proline’daki asıllar durur. İç bağlantılar abt kopyasına çevrildi. Diğer üç set aynı yerde, Atölye kabulü örneğiyle yazıldı. 58 sayfa indekslendi. Kütüphane aramasında başlık ve içeriklerinden bulunur.

## PDKS-01 — Kapı geçişi

| | |
|---|---|
| Durum | Yapılıyor (2026-11-20). Kapı, tarayıcı geçişi, mola, devam panosu, anlık durum ve rapor canlıda. Android kamera penceresi Chrome’a bırakılır. |
| Sıra | Yayın (MBL-07) bir Play Console hesabına kadar durur. Bildirim (MBL-06) şirket kararına bırakıldı. Oturumun 30 gün dolmadan düşmesi ayrıca duruyor. |

Personel, kapı monitöründeki kısa ömürlü kodu telefon kamerasıyla okutur. Kimlik, telefonundaki Keycloak oturumudur. Kayıt bir kapı olayıdır. Kapı ekranı Mng.Ui içinde menüsüz bir sayfadır. Prosedür MngExtensions içindedir. MngNotifier iskeletindedir ve MngGateway arkasında `/extensions` önekiyle durur. MngExtensions ve kapı arayüzü 12 Kasım 2026’da AbtAppServer’a alındı. Kapı adresi `https://mng.ankarabt.com/kapi` dir.

Dört dataset abt alanındadır. Kapı, lokasyon ve saati yönetici kendi oturumuyla yazar. Geçiş satırını bugün yerel ortamda `abt_admin` yazar. Ayrı teknik kullanıcı henüz seçilmedi. Personelin telefon jetonu kimliği kanıtlar. Kod bu dataset’lerde durmaz. Dataset yetkileri boş bırakıldı.

| Dataset | İş |
|---|---|
| `pdks_lokasyonlar` | Yer, isteğe bağlı saat. Pano seçimi buraya taşınacak. |
| `pdks_kapilar` | Kapı, lokasyon, jeton özeti, yön kipi, isteğe bağlı saat. Eski pano alanı seçimin kaynağı değil. |
| `pdks_gecisler` | Kişi, kapı, yazıldığı andaki lokasyon anahtarı, yön, zaman, sonuç |
| `pdks_ayarlar` | Giriş 09:00, çıkış 18:00, tolerans 15. Karşılama cümleleri aynı satırda. |

Abt alanında lokasyon `merkez` ve kapı `merkez-giris` durur. Eski kapı anahtarı `merkez` artık kapı değildir. Jeton özeti bu yeniden adlandırmada korundu.

Kapı adresi `https://mng.ankarabt.com/kapi` dir. Yerel prova `http://localhost:3000/kapi` dir. Adreste kapı anahtarı ve jeton yoktur. İlk açılışta ekran bağlanmamış der. Yönetici parolasıyla lokasyon ve kapı seçilir. Sunucu jetonu döndürür, sayfa bunu tarayıcıda saklar. Aynı kapıya ikinci monitör bağlanırsa eski ekranın jetonu düşer. Eski uzun adres, kayıt boşsa bir kez kabul edilir ve `/kapi` adresine döner. Seçili alanın koyu tema logosu ve adı sol üsttedir. Tek alan olduğu için Alan kutusu gizlidir.

Kod yaklaşık on saniye yaşar ve bir kez kullanılır. Aynı kişinin aynı işlemi otuz saniye içinde ikinci kez okutması yok sayılır. Satır yine yazılır ve kod döner. Girişten sonraki mola ayrı işlemdir. Yön, Europe/Istanbul günündeki son kabul edilmiş giriş veya çıkışa göredir. Mola ve dönüş bu sırayı değiştirmez. Aynı günde kabul edilmiş giriş ve ondan sonraki çıkış günü kapatır. Sonraki okutma satır yazmaz. Üst bant kodu ve karşılama şeridini gösterir. Alt bant `kapi-is-ozeti` için devam panosudur: bugün gelen, içeride, molada, çıkan. Kabul edilen her satır damgayı artırır. Kapı sayfası bunu kod yoklamasında alır. 20 Kasım 2026’da pano günü bellekte ayırır. Yeni geçiş saati UTC tarih olarak yazılır. Eski metin satır da okunur.

Telefon sayfası `/gecis` canlıdadır. Ana sayfa, kod okuma ve karar ekranından oluşur. Devam grubu tam olarak `Abt Calisan` dir. `idari isler` geçemez. Reddin sebebi `yetki` dir. Yenileme ikinci kayıt açmaz. Mola, girişten sonra aynı kodla açılır. Dönüş molayı kapatır. Açık moladayken çıkış, sessiz bir dönüş satırı da yazar. Android’de Chrome olmayan kamera penceresi aynı adresi Chrome’a bırakır.

Tanımlar elle yazılmış sayfa değildir. AnkaraBT menüsünde **PDKS / Tanımlamalar** altındadır. Lokasyonlar, Kapılar ve Saatler dinamik formdur. Anahtar kayıt açıldıktan sonra değişmez. Silme kapalıdır. Kapatma aktif alanıyla yapılır. Jeton formda üretilmez. Saat formunda ilk satırın tekil değeri `ayar` olmalıdır. Kapı saati doluysa lokasyonun saatini ezer. Kapı boşsa lokasyonun saati, o da boşsa `ayar` satırı geçerlidir. Bu seçim kuralı sınıf sorgusunda okunacak. Saat değeri uydurulmadı.

| Dilim | İş | Durum |
|---|---|---|
| PDKS-01 | Dört dataset şeması | Abt alanında kuruldu. Saat satırı yazıldı. |
| PDKS-02 | Kod üretme, tüketme, ekran bağlama | Sunucuda çalışıyor. Yazıcı hâlâ `abt_admin`. |
| PDKS-03 | Menüsüz kapı sayfası | `/kapi` canlıda. Alt bant devam panosunu çizer. |
| PDKS-04 | Telefon sayfası | Canlıda. Ana sayfa, okuma ve karar ekranı durur. |
| PDKS-05 | Tanımlar ve gün listesi | Formlar ve gün listesi menüde. |
| PDKS-06 | Erken, zamanında, geç | Saat satırı hazır. Sınıf ilk giriş ve son çıkışa bakar. Mola sınıfa girmez. |
| PDKS-07 | Şifre sırasında kodu tutma | Kodlandı. Oturum yoksa kod bir kez doksan saniye tutulur. |
| PDKS-08 | Karşılama | Şerit kodlandı. Kabul edilen geçişte ad soyad ve cümle şeritte yaklaşık sekiz saniye durur. |
| PDKS-09 | Lokasyon panosu | `kapi-is-ozeti` devam panosudur. Damga kabul edilen harekette artar. 20 Kasım 2026’da boş liste açığı kapandı. |
| PDKS-10 | Mobil uygulama | 17 Kasım 2026. MBL-01’den MBL-05’e kadar denendi. Android yayın bir Play Console hesabına kadar durur. Bildirim (MBL-06) şirket kararına bırakıldı. Kurulu paket mola butonunu taşımayabilir. |
| PDKS-11 | Mola ve dönüş | 19 Kasım 2026. Aynı kapı kodu. Yönler `break` ve `return`. Gün kapanmaz. |
| PDKS-12 | Anlık durum | 20 Kasım 2026. `/apps/pdks/anlik-durum`. Lokasyon `/api/data` yolundan seçilir. Dört sayı kapı panosuyla aynıdır. Yenileme geçiş damgasıyledir. |
| PDKS-13 | Rapor | 20 Kasım 2026. `/apps/pdks/rapor`. Personel satırı ve gün grupları. Alt sütunlar giriş, çıkış, mola sayısı, mola süresi, çalışma. |

12 Kasım akşamı mobil uygulama kilitlendi. 17 Kasım 2026’da araç React Native ve Expo oldu. Flutter kabuğu bırakıldı. Telefonu tanıyan şey, telefonda üretilen ve İK’nın onayladığı anahtardır. Gizli anahtar telefonda kalır. AD kullanıcısı Keycloak’ta salt okunur olduğu için açık anahtar ve onay Keeper’daki personel kaydındadır. IMEI, telefon numarası, yüz ve parmak izi kapıyı açmaz. `smeral` kendi telefonunu onaylayamaz; onayı başka bir yönetici verdi. PDKS arka kamerayla QR okur. İK isterse ön kamera kareyi aynı istekle gönderir. Kare doksan gün sonra silinir. Karşılama cümlesi telefonda da görünür. Aynı gün giriş ve sonraki çıkış yapılmışsa gün kapanır. QR aynı `https` adresidir. Uygulama kurulunca link uygulamayı açar. Kurulu değilse tarayıcıdaki şifreli geçiş durur. Expo Go kurulu uygulama değildir. Güncelleme mağaza sürümüdür. Anahtar, onay ve sunucu adresi sürüm değişince durur. İlk paket bu yolu taşır. Oturum, 30 gün kuralından önce düşebiliyor. Düşünce şifre bir kez sorulur; anahtar ve onay durur. Bu düşüşün silme kaydı yok. Sıradaki dilim yayın. Android tarafı bir Play Console hesabına kadar durur. Bildirim şirket kararına bırakıldı. 19 Kasım 2026’da mola, dönüş ve devam panosu tarayıcıdaki kapıya alındı. 20 Kasım 2026’da iPhone kodu jsQR ile okur. Anlık durum ve rapor aynı gün yazıldı ve canlı arayüze alındı. Menü satırları abt alanındadır. Aynı gün dizin şifresi, onay kontrolü ve kamera penceresinin Chrome’a bırakılması da canlıya alındı. Ayrıntı plandadır.

Ayrıntı: [PDKS kapı ekranı planı](dev/pdks/pdks_plani.md).

## ORG — Organizasyon şeması

| | |
|---|---|
| Durum | Şema ofiste kullanılıyor (2026-11-16). Yayın yapıldı. Çalışanlar aynı kutudadır. |
| Sıra | ORG-06 konuşuldu (2026-11-16). Normal onay tek mevki. İstisna ek mevki listesi. Kod yok. AD’ye yazılmaz. Ortam AbtAppServer. Erişim [server/access.md](server/access.md). |

Düğüm mevkidir. Departman kutunun etiketidir. Kullanıcı yerel veya dizin olabilir ve tek koltuğa oturur. Tuval ağaçtır. Kutu başka kutunun altına bırakılır. Serbest ok çizilmez. Keşif ağacı taşınmaz.

Yayın, oturanın unvanını ve departmanını kutunun departmanından yazar ve bu iki alanın sahipliğini işaretler. Çalışanın unvanı durur; departmanı koltuğun etiketidir. Yöneticisi oturandır. Oturan boşsa yöneticisi bir üst koltuğun oturanıdır. Oturanın yöneticisi üst koltuğun oturan kişisidir. Üst boşsa yönetici boş kalır. Departmanı boş koltuğa oturan varsa yayın durur. `Yonetim` yedeği durur. Dizin kullanıcısında ad, e-posta ve grup yazılmaz. Sahiplik açıkken dizin senkronu unvan ve departmanı ezmez. AD’ye yazılmaz. Bu karar 16 Kasım 2026’da kilitlendi. Aynı gün abt şeması yayınlandı. Akşamki kural bir sonraki yayını bekler.

Çalışan ayrı kutu değildir. Kutuda üç isim görünür. Fazlası **ve N kişi** listesindedir. Liste salt okunurdur, ada göre sıralanır, aranır ve 20’şer sayfalanır. Kişi penceresi açılışta ada göre sıralıdır. Kutu başlığı departmandır. Başlığa tıklamak ayar penceresini açar. Sağ panel yoktur. Mevki adı pencerede durmaz.

Onay geçişinde mevki seçilmemişse grup durur. Seçilmişse karar anında koltuktaki kişi bakar. Boş koltuk üste, o da boşsa gruba çıkar. İzin talebinde onaylayan mevki boşsa `Yonetim` durur. Zimmet aynı seçimi akış düzenleyicisinden yapar.

16 Kasım 2026 öğleden sonra ORG-06 konuşuldu. Normal yol tek mevkidir. Talep onaya giderken yöneticinin oturduğu mevki yazılır. Aynı adımda ek yetki, talebin ek mevki listesidir. Kalıcı istisna personel kartından kopyalanır. Listedeki koltuklardan biri adımı kapatır. Sırayla ikinci onay ayrı adımdır. Listeye kişi yazılmaz. Eski talepler ve duraklatılmış zimmet akışı kendiliğinden değişmez. Kod yok.

| Dilim | İş | Durum |
|---|---|---|
| ORG-01 | `org_mevkiler` ve ağaç kuralı | Kuruldu (2026-11-16). Deneme satırları silindi |
| ORG-02 | Ağaç tuvali | Açıldı (2026-11-16). Menüde. Deneme satırları silindi |
| ORG-03 | Yayın: unvan, departman, izin yöneticisi | Açıldı (2026-11-16). Deneme kartları eski haline alındı |
| ORG-04 | Alan sahipliği ve onay mevkisi | Açıldı (2026-11-16). Üç imaj yenilendi |
| ORG-05 | AD’ye yazma | Yok. 16 Kasım 2026’da kapatıldı |
| ORG-06 | Onay mevkisi şemadan. İstisna ek mevki listesi | Konuşuldu (2026-11-16). Kod yok |

Ayrıntı: [Organizasyon şeması](dev/org/organizasyon_semasi.md).

## TAKP — UAB Türk Arama Kurtarma Portalı

| | |
|---|---|
| Durum | Bitti (2026-12-08). Proje abt alanındadır. Arayüz imajı aynı gün yenilendi. |
| Sıra | İş kaydı ağacı iki katta kaldı. Plan ağacı WBS ve Gantt’tadır. |

Kaynak `UAB Projesi-PUT_v02`. Dosya kökü atlandı. Proje kodu TAKP, adı UAB TÜRK ARAMA KURTARMA PORTALI GELİŞTİRME PROJESİ. Plan 17 Nisan 2026 – 17 Kasım 2028. WBS 142 satır, 56 FS bağı, üç taraf ataması (İdare, Türksat, Yüklenici). Saatler sıfırdır; başlangıç ve bitiş tarihleri yazıldı. Belge klasörü `Dökümanlar / Projeler / TAKP` (Wiki, Kararlar, Toplantı notları, Yüklemeler).

Projenin çalışma alanı PM TAKP’tır. Klasörü PMO’dur. Ön ek PMTKP’tır; Dev-TAKP’ın TAKP ön ekiyle çakışmaz. Görme ve düzenleme Dev-TAKP, Yönetim ve PMO’dadır. Yönetim sahip ve yöneticidir. Hazır PMO iş paketi uygulanmadı. İş kayıtları WBS satırlarına bağlıdır. Üst iş yalnız kökün doğrudan çocuklarındadır. Daha derin satırların üstü iş kaydında yoktur.

Gantt sol sütunu iki hareket bilir. Altı olan satır açılıp kapanır; çubuklar ve FS okları görünen satırlara göre çizilir. Sütunun sağ kenarı sürüklenir. Genişlik 180 ile 960 piksel arasındadır. Çift tıklama 260 piksele döner. Seçilen genişlik tarayıcıda kalır.

Operasyon sekmesi projenin kendi alanını ve teslim alanlarını yan yana açar. Liste `pm_projects.deliveryWorkspaceIds` alanındadır. Eski tek `deliveryWorkspaceId` okunur ve kayıt sırasında listeye alınır. Genel sekmesindeki kutu çoktan seçmelidir. Görme yetkisi olmayan alan satıra gelmez. TAKP’ın teslim alanı Dev-TAKP’tır. Dev-TAKP’ın panosu taşınmadı.

İş kaydında üst iş iki katta durur. Alt işin altına iş açılmaz. TAKP’taki beş katlık plan bu alana kopyalanmaz. Gantt o ağacı WBS’ten okur.

## HBR — Haftalık brifing

| | |
|---|---|
| Durum | Teknoloji sunumu canlı (2026-12-18). Yönetim sunumu üretildi, grup postası kapalı. |
| Sıra | Yönetim önizlemesi uygun. Gönderim ayrıca açılacak. Diğer ofisler bölüm olarak eklenecek. |

Teknoloji Ofisi sunumu Cuma 17:30 İstanbul’da yeniden hesaplanır. Alıcı, grubun aktif üyeleridir. Posta belge bağlantısını ve PPTX ekini birlikte taşır. Yönetim dosyası aynı hesabın üzerine kapak ve ofis özeti koyar. Bugün tabloda tek satır Teknoloji’dir. Tasarım ve Proje Yönetim hazır olunca satır ve bölüm eklenir. İzin, zimmet ve CRM bu dosyada yoktur.

Ayrıntı: [Haftalık brifing](../content/MngOperations/support/guides/WEEKLY_BRIEFING.md).
