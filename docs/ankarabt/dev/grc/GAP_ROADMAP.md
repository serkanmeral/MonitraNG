# GRC — kalan şartname işleri yol haritası

**Tarih:** 22 Aralık 2026  
**Kaynak şartname:** [Teknik_Şartname.pdf](./Teknik_Şartname.pdf)  
**Mevcut ürün haritası:** [ROADMAP.md](./ROADMAP.md)  
**Durum:** GRC-10 yerelde kuruldu. Kullanıcı kabulü bekleniyor. GRC-6 … GRC-9 ve GRC-11 başlamadı. Dilim ancak “kodla” dendikten sonra başlar.

Bu belge, 22 Aralık 2026 karşılaştırmasında **kısmen karşılanan** ve **karşılanmayan** şartname maddelerini toplar. GRC-0 … GRC-5 ile kapanmış işler burada tekrar edilmez.

İlk hedef yine yerel Docker Desktop’tır. Ofis taşıması, ilgili dilim yerelde kabul edildikten ve siz istedikten sonra yapılır. Arayüz ofise alınmaz.

Yeni motor yazılmaz. Dataset, ilişki, kişi, doğrulama, liste, aggregate, grafik, grup yetkisi, zamanlayıcı, bildirim, DI ve MngLLM yerinde kullanılır.

---

## 1. Bu haritanın sınırı

| Konu | Karar |
|---|---|
| Kapsam | Şartnamede olup bugün eksik veya yarım kalan ürün işleri |
| Dışarıda | Kiralama, SLA, ceza, CV, destek taahhüdü gibi ihale maddeleri |
| Dışarıda | GRC-0 … GRC-5’in yerelde yeniden yazılması |
| Önkoşul | Mevcut altı dilimin sizin incelemesi. İncelemede çıkan düzeltme bu haritadan önce kapanır |
| BKM göçü | Ayrı proje. Ürün dilimlerinden sonra gelir |
| Satır / sütun yetkisi | Ayrı DataGateway konuşması. Bu harita görünürlük filtresiyle yürür |

İhale ve sözleşme maddeleri ürün dilimi değildir. Teslim, kurulum cezası, SLA ve iş devri ticari iş olarak kalır.

---

## 2. Bugün duran taban

Yerelde kurulu olanlar: çekirdek süreç ve kontrol, iç kontrol, iç denetim, risk kütüğü, KVKK envanterinin ilk dilimi, iç kontrol yapay zekâ önerisi.

Bu tabanın üstüne kalan işler biner. Mevcut kayıtlar, gruplar ve menü korunur.

Bilinen açık düzeltme, incelemeden bağımsız olarak durur:

- GRC-2 aylık raporda GMY mevkii yoksa arayüz `Yonetim`e düşeceğini yazar. Arka uç yalnız sahipleri bilgilendirir.

---

## 3. Madde envanteri

Durum sütunu: **Kısmen** = işin bir parçası var. **Yok** = ilk sürümde bırakıldı veya hiç kurulmadı.

### 3.1 Ortak platform

| Madde | Durum | Bugün ne var | Kalan iş |
|---|---|---|---|
| Birim / bölüm bazlı yetki, org ile merkezi yönetim | Kısmen | Grup, menü, dataset yetkisi | Birimin org’dan gelmesi; satır yetkisi ayrı iş |
| Kritik işlem logu, NTP uyumlu zaman | Kısmen | Dataset `logging: self` | Kurum NTP’sine bağın doğrulanması |
| Konfigüre edilebilir dashboard | Kısmen | Sabit özet sayfaları | Şartname “mümkünse” der. İstenirse mevcut tasarımcı bağlanır |
| Çapraz sorgu | Kısmen | Süreç, kontrol, bulgu, risk bağları | Modüller arası ortak sorgu ekranı |
| Üçüncü parti entegrasyon | Kısmen | Platform API | BKM sistem bağları yok |
| Hazır ürün, yalnız özelleştirme | Kısmen | Genel GRC kurulumu | BKM kırılımı ve göç ayrı proje |

### 3.2 İç kontrol

| Madde | Durum | Bugün ne var | Kalan iş |
|---|---|---|---|
| BKM alan kırılımı | Yok | Genel bulgu alanları | BKM alan listesi gelince sözlük ve form |
| Gecikme gerekçesi | Kısmen | Alan şemada durur | Kartta yazma ve görme |
| Gecikme gününün yönetici tarafından güncellenmesi | Yok | Gün tarihten hesaplanır | İstenirse yönetici düzeltmesi; şartname “mümkünse” der |
| Combobox arama, tüm tanımlı alanlar | Kısmen | Liste metin araması | Alan bazlı süzgeç |
| Arama sonucunun dışa aktarılması | Yok | İç kontrol listesinde CSV yok | Süzülmüş listenin CSV / Excel çıkışı |
| Aylık, çeyreklik, yıllık dönem raporu | Yok | Dashboard ve takvim | Dönem seçimli rapor |

### 3.3 İç denetim

| Madde | Durum | Bugün ne var | Kalan iş |
|---|---|---|---|
| Combobox arama ve dışa aktarma | Kısmen | Liste süzgeci sınırlı | İç kontrol ile aynı liste olgunluğu |
| Dönem raporu | Yok | Aylık rapor sayfası | Çeyrek ve yıl; konfigüre çıktı |
| BKM performans skoru formülü | Kısmen | Sözlük ağırlığı ile skor | BKM formülü gelince ayarlanır |
| Aylık GMY ve sahip raporu | Kısmen | Sayfa ve gönderim var | GMY yoksa `Yonetim` yedeğinin arka uçta kapanması |
| Org / AD’den sorumlu güncellemesi | Kısmen | Kişi boşalınca iş yöneticiye düşer | Görev değişiminde tam otomatik yenileme |

### 3.4 Risk

| Madde | Durum | Bugün ne var | Kalan iş |
|---|---|---|---|
| Risk iştahı / limit | Yok | Kabul seviyesi sözlüğü | İştah ve limit kütüğü; aşım izi |
| Birim ve unvanın org’dan gelmesi | Kısmen | Sorumlu kişi seçilir; birim metin | Org bağının risk kartına alınması |
| Ek alan ihtiyacı | Kısmen | Dataset alanı eklenebilir | Yönetici için alan ekleme yolu, istenirse |
| Excel ve süzülmüş rapor | Kısmen | CSV indirme | Excel ve süzgeçli çıktı |

### 3.5 KVKK

İlk dilimde duranlar: faaliyet, envanter, taraf, aktarım, saklama süresi tanımı, aydınlatma belgesi, taslak / yayın, rapor, tarihçe.

| Madde | Durum | Kalan iş |
|---|---|---|
| Saklama ve imha | Kısmen | Süre dolunca görev, hatırlatma, imha tarihi, yöntemi, sorumlusu, kanıtı |
| Aydınlatma ve açık rıza süreci | Kısmen | Belge yüklenebilir. Versiyonlu rıza süreci yok |
| İlgili kişi başvurusu | Yok | Kayıt, atama, yasal süre, sonuç |
| İhlal yönetimi | Yok | Kayıt, değerlendirme, aksiyon, süre |
| KVKK risk ve aksiyon | Yok | Süreç sahibi girer, Hukuk inceler, Uyum koordine eder |
| Görev ve yasal süre hatırlatması | Yok | Başvuru, ihlal, imha süreleri |
| Başvuru, ihlal, imha raporları | Yok | Envanter raporunun genişlemesi |
| Mevzuat değişince güncelleme | Kısmen | Sözlük konfigüre edilir. Mevzuat izleme kaydı yok |

### 3.6 İş akışı

| Madde | Durum | Bugün ne var | Kalan iş |
|---|---|---|---|
| Süreç kaydı, ilişki, doküman, kontrol / risk bağı | Karşılanıyor sayılır | Süreç kartı, süreç kütüphanesi | Çizim bu kayda bağlandı |
| Akışın uygulamada çizilmesi | Yerelde var | Süreç kartı Akış sekmesi | Kabul bekleniyor |
| Dışarıda çizilmiş akışın alınması | Kısmen | JSON ve PNG | BPMN ve Visio sonra |
| Akış üzerinde birinci seviye kontrol | Yerelde var | Tuval birinci seviye kontrolü çizer | İkinci seviye elle bağlanır |
| Grup, bölüm, birim, unvan, kişi eşlemesi | Kısmen | Adımda birim, unvan, kişi | Org bağı GRC-7 |
| Akış üzerinden hatırlatma, aksiyon, bulgu | Kısmen | Tuval mevcut bulguya bağlanır | Yeni bulgu ve aksiyon formdan açılır |
| İz ve versiyon | Yerelde var | Çizim sürümü, yayın ve geçmiş | Kabul bekleniyor |

### 3.7 Entegrasyon

| Madde | Durum | Kalan iş |
|---|---|---|
| LDAP / LDAPS | Platformda var | BKM dizininin bağlanması kurulum işidir |
| SMTP | Platformda var | BKM posta sunucusunun bağlanması kurulum işidir |
| Mevcut SQL kayıt ve tarihçe göçü | Yok | BKM şeması gelince ayrı proje |
| Mevcut kanıt dosyalarının alınması | Yok | Aynı göç projesi |

### 3.8 Kullanıcı sayısı

Şartname 100–150 kullanıcı, yapay zekâ için en fazla 20 kişi der. Ürün bu sayıyı yazılımla kesmez. Yapay zekâ grubu 20 kişi sınırını uygular. Kapasite ölçümü ofis kabulünde yapılır.

---

## 4. Dilim sırası

Sıra, mevcut ürünü bozmadan şartname boşluğunu kapatır. Bir dilim bitmeden sonrakine geçilmez.

```text
İnceleme düzeltmesi
        │
GRC-6  Liste, gerekçe, dönem raporu
        │
GRC-7  Org bağları
        │
GRC-8  Risk iştahı ve limit
        │
GRC-9  KVKK ikinci dilim
        │
GRC-10 İş akışı çizimi
        │
GRC-11 BKM göçü ve kırılım     ← ayrı proje
```

GRC-6, bugünkü ekranların şartnameye yaklaşmasıdır. GRC-9 büyük yeni yüzeydir. GRC-10 yerelde kuruldu. GRC-11 ürün değil, BKM geçişidir.

---

## 5. Dilimler

### GRC-6 — Liste, gerekçe, dönem raporu

İç kontrol ve iç denetim listesini şartnamedeki arama ve rapor maddesine yaklaştırır.

İşler:

- İç kontrol kartında gecikme gerekçesi yazılır ve görünür.
- İç kontrol ve iç denetim listesinde kod, konu / grup, risk, durum için seçimli süzgeç.
- Süzülmüş listenin CSV çıkışı.
- Aylık, çeyreklik, yıllık dönem raporu. İç kontrol ve iç denetim ayrıdır.
- GRC-2 aylık raporda GMY yoksa `Yonetim` yedeği arka uçta da işler.
- Gecikme günü hesabı durur. Yönetici düzeltmesi bu dilimde konuşulur; şartname “mümkünse” dediği için varsayılan kapalıdır.

Çıktı: kullanıcı bulguyu alana göre süzer, dışa alır, dönem raporu görür. Gecikme gerekçesi iç kontrolde de yazılır.

Bu dilimde olmayanlar: çizim, KVKK ikinci dilim, BKM formülü.

### GRC-7 — Organizasyon bağları

Şartnamenin “birim ve unvan org’dan gelsin” maddesini kapatır.

İşler:

- Risk, bulgu ve süreç sahibinin birimi org kaydından okunur. Metin yedek olarak kalabilir.
- Unvan Keeper kartından veya mevki yayınından görünür.
- Sorumlu değişince birim ve yönetici izi yenilenir.
- İç denetim aksiyonundaki yönetici ve grup yöneticisi org’dan önerilir.

Çıktı: kişi seçilince birim ve unvan elle yazılmadan gelir.

Bu dilimde olmayanlar: satır yetkisi, AD göçü.

### GRC-8 — Risk iştahı ve limit

Şartnamenin amaç maddesindeki risk iştahı / limit boşluğunu kapatır.

İşler:

- İştah ve limit sözlüğü. Tip veya birim bazında eşik.
- Risk kartında kalan seviyenin iştaha göre izi.
- Limit aşımında yönetim özetinde ayrı sayı.
- Kabul süreci mevcut onay kutusunu kullanır.

Çıktı: kütük, “kabul edilebilir mi” sorusunun yanında “iştahın neresinde” sorusunu da cevaplar.

Bu dilimde olmayanlar: BKM’ye özel iştah formülü. Formül gelirse sözlük değeri olarak yüklenir.

### GRC-9 — KVKK ikinci dilim

Şartnamenin KVKK maddelerinden ilk sürümde bırakılanları alır.

Sıra:

1. Saklama ve imha: süre, görev, hatırlatma, imha kaydı ve kanıt.
2. Aydınlatma ve açık rıza: doküman versiyonu, süreç durumu.
3. İlgili kişi başvurusu: kayıt, atama, yasal süre, sonuç.
4. İhlal: kayıt, değerlendirme, aksiyon, süre.
5. KVKK risk ve aksiyon: süreç sahibi, Hukuk incelemesi, Uyum koordinasyonu.
6. Bu kayıtlara rapor ve hatırlatma.

Çıktı: envanterin yanında başvuru, ihlal ve imha da izlenir.

Kilitlenmesi gerekenler, koddan önce:

- Yasal sürelerin gün sayısı.
- Hukuk grubunun adı ve yetkisi.
- İmha kanıtının DI klasörü.

Bu dilimde olmayanlar: mevcut KVKK uygulamasından veri göçü.

### GRC-10 — İş akışı çizimi

Şartnamenin beşinci fonksiyonunu tamamlar. Süreç kaydı durur. Çizim bu kayda bağlanır. 22 Aralık 2026’da yerelde kuruldu. Kullanıcı kabulü bekleniyor.

Kilitlenen kararlar: tam GRC-10; içe aktarma JSON + PNG; BPMN ve Visio sonra; adımdan yalnız mevcut bulgu bağlanır; ayrı iş akışı motoru yoktur.

Yerelde duranlar:

- Süreç kartında akış çizimi, kayıt, yayın, sürüm ve geçmiş.
- JSON ve PNG alma. JSON ile tuvale yükleme.
- Birinci seviye kontrolün çizimde gösterilmesi.
- Etkilenen süreçlerin kartta ve tuval altında görünmesi.
- Adımın birim, unvan ve kişi ile eşlenmesi. Birim ve unvan serbest metindir.
- Çizimden mevcut bulguya bağ. Yeni bulgu iç kontrol formundan açılır.
- Süreç kütüphanesi. Klasör süreç oluşunca açılır.

Çıktı: süreç hem kayıt hem çizim olarak durur. Kontrol ve risk bağları korunur.

Bu dilimde olmayanlar: ayrı bir iş akışı motoru. Onay, mevcut GRC onay kutusu ile yürür. BPMN ve Visio aktarımı. Org’dan zorunlu birim.

### GRC-11 — BKM göçü ve kırılım

Ayrı projedir. Ürün dilimleri bittikten ve BKM kaynak şeması geldikten sonra başlar.

İşler:

- BKM alan kırılımının sözlük ve forma yüklenmesi.
- BKM performans skoru formülünün ayarlanması.
- SQL kayıt ve tarihçe aktarımı.
- Kanıt dosyalarının DI’ya alınması.
- BKM LDAP ve SMTP kurulumunun doğrulanması.
- Risk matrisi ve iştah değerlerinin BKM’den yüklenmesi.

Çıktı: BKM kullanıcısı kendi eski kaydını yeni platformda görür.

Bu dilimde olmayanlar: ihale teslim tutanağı, SLA işletimi.

---

## 6. Dilimlerin şartnameye etkisi

| Dilim | Kapattığı boşluk |
|---|---|
| GRC-6 | İç kontrol ve iç denetim arama, dışa aktarma, dönem raporu, gecikme gerekçesi, GMY yedeği |
| GRC-7 | Birim, unvan, org güncellemesi |
| GRC-8 | Risk iştahı / limit |
| GRC-9 | KVKK imha, rıza, başvuru, ihlal, Hukuk akışı |
| GRC-10 | İş akışı çizimi ve aktarma |
| GRC-11 | BKM göçü, kırılım, skor formülü |

GRC-6 … GRC-10 bitince şartnamenin ürün maddeleri büyük ölçüde kapanır. GRC-11 olmadan BKM geçiş maddesi kapanmaz.

---

## 7. Koddan önce kilitlenecekler

Bu maddeler tahmin yürütülerek yazılmaz. Dilim başlamadan konuşulur.

| Dilim | Kilit |
|---|---|
| GRC-6 | Dönem raporu CSV mi, ekran mı, ikisi mi. Gecikme günü yönetici tarafından ezilsin mi |
| GRC-7 | Birim org’dan zorunlu mu, metin yedek kalsın mı |
| GRC-8 | İştah kurum geneli mi, tip veya birim bazında mı |
| GRC-9 | Yasal süreler, Hukuk grubu, imha kanıt klasörü |
| GRC-10 | Kilitlendi: JSON + PNG. BPMN ve Visio sonra |
| GRC-11 | BKM SQL şeması, kanıt deposu, skor formülü |

---

## 8. Ortam

| Adım | Yer |
|---|---|
| Dilim kodu ve kurulum | Yerel Docker Desktop, alan `abt` |
| Kabul | Siz yerel arayüzden bakarsınız |
| Ofis | Dilim kabulünden sonra, sizin isteğinizle |
| Arayüz | Ofise alınmaz; `npm run dev` ile bakılır |
| Demo kayıt | Ofise kopyalanmaz. Ofiste tohum yeniden yüklenir |

Bir dilim yerelde kurulmadan ofise gitmez. GRC-11 ofis BKM ortamı netleşmeden başlamaz.

---

## 9. Bilinçli olarak bu haritada olmayanlar

| İş | Neden |
|---|---|
| Kiralama, 1 ay kurulum, SLA, ceza, iş devri eğitimi | Ticari madde |
| Yapay zekânın kaydı kendisinin açması | Kilitli karar: öneri, kabul kişiye ait |
| DataGateway satır ve sütun yetkisi | Ayrı konuşma |
| Mevcut GRC-0 … GRC-5’in ofise alınması | Ürün boşluğu değil; kabul sonrası taşıma |
| Tanımlamalar eğitim sayfalarının ofise yayını | İstendiğinde ayrı iş |

---

## 10. Önerilen ilk adım

Önce yerelde GRC-0 … GRC-5 ve Süreçler incelenir. GRC-10 yerelde kuruldu. İnceleme kapanınca GRC-6 konuşulur. GRC-6 küçük ve mevcut ekranlara yakındır. KVKK ikinci dilim ondan sonra gelir.
