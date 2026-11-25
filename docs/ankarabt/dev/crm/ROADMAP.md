# CRM — yol haritası

**Tarih:** 19 Kasım 2026  
**Güncelleme:** 24 Kasım 2026  
**Durum:** CRM-1’den CRM-8’e kadar kuruldu. Paket sürümü 1.4.0. Yol haritasında sıradaki dilim yok. Hatırlatma, operations imajı yayınlanınca gider.  
**Hedef:** MonitraNG üzerinde kurulabilen, ikinci bir firmaya da satılabilen bir CRM paketi. AnkaraBT bu paketin ilk müşterisi ve tasarım ortağıdır. Gösteride kendi kurumlarını dolu görür. Kurum adları paketin içine gömülmez.

Bu belge ürün sınırıdır. Dataset alan listesi ve ekran yerleşimi ayrıca yazılır. Uygulama kodu bu belgeyle yazılmaz.

---

## 1. Kilitli kararlar

1. CRM ayrı bir motor değildir. Dataset, ilişki, kişi, doğrulama, liste, aggregate, grafik, grup yetkisi, zamanlayıcı ve bildirim yerinde kullanılır. Yeni motor yazılmaz.
2. Ürün dört nesnedir: müşteri, kişi, fırsat, aktivite. Dördü de dataset’tir. Fırsat, Operasyon Çekirdeği iş kaydı yapılmaz. Müşteri bir dataset, fırsat bir iş kaydı olursa iki profil çıkar ve müşteri kartı parçalanır.
3. Aktivite müşteriye bağlıdır. Kişi ve fırsat isteğe bağlı ikinci ve üçüncü bağdır. Bir görüşmeyi üç nesneye birden asan polimorfik ilişki bu yol haritasında yoktur.
4. Wow ekranı müşteri kartıdır. Üstte kimlik ve ilişki hali, altta kişiler, fırsatlar ve aktivite çizelgesi durur. Çizelgenin yanında görüşme yazma kutusu vardır.
5. Satış panosu, fırsat dataset’indeki aşama alanına göre kolonlara bölünür. Kolonda tutar toplamı görünür. Operasyon Çekirdeği panosu bu iş için ödünç alınmaz. Pano, seçim alanına göre gruplanan genel bir dataset görünümü olarak bir kez yazılır.
6. İlk görünürlük, kayıt üzerindeki sahip alanıdır. Liste “benim kayıtlarım” diye süzülür. Yönetici hiyerarşisi ve paylaşım kuralı bu yol haritasının dışındadır.
7. AnkaraBT kurulumu, paketin birinci kurulumu olur. TEİAŞ, DHMİ, PTT, Çaykur, ÇŞB ve GSB tohum veridir. Müşteri kartı, o kurumun mevcut çalışma alanlarına isteğe bağlı bağlanır. Çalışma alanı olmayan kurulumda kart bu bağ olmadan açılır.
8. Teklif, fatura, e-posta senkronu, takvim senkronu, kampanya, fiyat listesi, mükerrer kayıt birleştirme ve mobil uygulama bu yol haritasına girmez.
9. Müşterinin bir doküman kökü vardır. Kök, kart ilk açıldığında oluşur. Fırsatın dosyası bu kökün altındadır. Her fırsata ayrı kök açılmaz.
10. Görüşme, müşteri kartındaki çizgidir. Toplantının tutanağı müşteri kütüphanesinde sayfadır. Haftalık seri, ayrı takvim ve iş kaydı aksiyonu bu yol haritasının dışındadır.

---

## 2. Bugün platformda olan

| Parça | CRM’de karşılığı |
|---|---|
| Dataset, ilişki, kişi, grup, doğrulama, artan numara | Dört nesnenin şeması |
| Liste, filtre, arama, aggregate | Müşteri duvarı ve rapor |
| Grafik widget | Aşama tutarları, açık fırsat |
| Dataset yetkisi (grup bazlı okuma, yazma, silme) | Paketi kim açar |
| Domain ayrımı | Her firmanın kendi verisi |
| Zamanlayıcı ve bildirim | Aktivite hatırlatması CRM-5’te buna oturdu. İş Abt’te duruyor. Tarama ucu MngOperations kaynağında. Abt’teki operations imajı bu ucu henüz içermiyor |
| Kart görseli | Müşteri logosu CRM-7’de duruyor. Görsel yoksa baş harf kalır. Tohumda logo yok |
| Proje doküman kökü | Müşteri başına bir kök CRM-6’da buna oturdu. Kök, kart ilk açıldığında oluşur |
| Operasyon Çekirdeği profili (zaman çizelgesi, yorum) | Yalnızca iş kaydında. Dataset kaydında yok. Örnek alınır, kopyalanıp iş kaydına bağlanmaz |
| İzin ve PDKS kurulumları | Dataset uygulamasının kurulabildiğini gösterir. Her biri müşteriye özel script’tir |

---

## 3. Bu yol haritasının yazdırdığı eksikler

| Eksik | Neden ürünü keser |
|---|---|
| Dataset kayıt sayfası | Müşteri formunun altında kişiler, fırsatlar ve aktiviteler listelenmez. İlişki bugün çocuk kayıttan ebeveyne bakar |
| Dataset aktivite çizelgesi | Görüşme yazma ve geçmiş, iş kaydının profilinde durur |
| Aşama panosu | Kolonlu satış panosu iş kaydına aittir. Fırsat dataset’inde yoktur |
| Sahip süzgeci | Yetki dataset’in tamamınadır. İki satışçı birbirinin kaydını ayıramaz |
| Sürümlü paket | İkinci firma, AnkaraBT script’inin kopyasını alır. Şema, form, menü, pano ve aşamalar tek sürümle kurulmaz |

Bu dört eksik CRM-1’den CRM-4’e kadar kapandı.

---

## 4. Nesneler

| Nesne | Tutar | Bağ |
|---|---|---|
| Müşteri | Kurum veya şahıs. Unvan, kısa ad, sektör, ilişki hali (aktif, teklif, bakım, sessiz), sahip | Kişiler, fırsatlar ve aktiviteler buna bakar. AnkaraBT’de çalışma alanı bağı isteğe bağlıdır |
| Kişi | Muhatap. Ad, rol, telefon, e-posta | Bir müşteriye bağlıdır |
| Fırsat | Konuşulan iş. Konu, tutar, kapanma tarihi, aşama, sahip | Bir müşteriye bağlıdır. Aşama bir seçim alanıdır |
| Aktivite | Arama, toplantı, not. Metin, tarih, sonraki tarih | Müşteri zorunlu. Kişi ve fırsat isteğe bağlıdır |

Müşteri duvarında üç özet yeter: açık fırsat sayısı, son aktiviteden bu yana geçen gün, ilişki hali. Sessiz kalan kurum bu duvarda görünür.

---

## 5. Dilimler

Sıra değişmez. Bir dilim bitmeden sonrakine kod yazılmaz. AnkaraBT gösterisi CRM-1 bittiğinde yapılır. Pano ve sahip olmasa da kart, kendi kurum adlarıyla dolu durur.

| Dilim | Durum |
|---|---|
| CRM-1 Kayıt sayfası | Kuruldu. Dört dataset, müşteri duvarı, kart ve altı kurum tohumu Abt’te duruyor |
| CRM-2 Aşama panosu | Kuruldu. Fırsatlar aşama kolonlarında |
| CRM-3 Sahip | Kuruldu. “Benim kayıtlarım” süzgeci duruyor |
| CRM-4 Paket | Kuruldu. Şema, form, menü ve metinler tek sürüm. İkinci kurulum AnkaraBT tohumunu taşımaz |
| CRM-5 Hatırlatma | İş kuruldu. `crm-activity-reminder` Abt’te on beş dakikada bir çalışacak şekilde duruyor. Tarama kodu MngOperations içinde. Abt’teki operations imajı bu ucu içermiyor. İmaj yayınlanınca hatırlatma gider |
| CRM-6 Müşteri kütüphanesi | Kuruldu. Müşteri ve fırsat kartında Kütüphane sekmesi var. Klasör, kart ilk açılınca oluşur. Tohum klasör açmaz |
| CRM-7 Logo | Kuruldu. Kimlik sekmesinde Logo alanı var. Duvar kartı görseli basar. Görsel yoksa baş harf kalır |
| CRM-8 Toplantı tutanağı | Kuruldu. Toplantı yer ve katılanları taşır. Tutanak, kayıt yazılınca Görüşme notları klasöründe sayfa olur. Tohum sayfa açmaz |

### CRM-1 — Kayıt sayfası

Dataset kaydı bir formdan ibaret kalmaz. Sayfada üst bilgi, alt listeler ve aktivite çizelgesi vardır. Alt liste, bu kayda bakan çocuk dataset’ten gelir. Çizelgede yeni aktivite yazılır.

Bu dilimde dört dataset, müşteri duvarı ve müşteri kartı kurulur. AnkaraBT tohumu bu karta bağlanır: TEİAŞ açılınca TAS, yemekhane, turnike ve TEDAŞ aynı yüzde durur ve mevcut panoya gider.

### CRM-2 — Aşama panosu

Fırsatlar aşama kolonlarındadır. Kolon başında adet ve tutar toplamı durur. Kart kolonlar arasında taşınınca aşama alanı yazılır. Aynı görünüm başka bir dataset’te, seçilen bir seçim alanıyla da açılabilsin diye iş kaydına gömülmez.

### CRM-3 — Sahip

Müşteri ve fırsatta sahip alanı vardır. Liste “benim kayıtlarım” diye süzülür. Grup yetkisi durur. Bu dilim, kaydı kimin göreceğini dataset grubundan ayırır. Hiyerarşi yoktur.

### CRM-4 — Paket

Şema, form, menü, müşteri duvarı, kayıt sayfası, aşama panosu ve aşama listesi tek sürümdür. İkinci kurulum AnkaraBT verisini taşımaz. Paket metinleri Türkçe ve İngilizcedir. AnkaraBT script’i, bu paketin birinci kurulumu ve tohumudur.

### CRM-5 — Hatırlatma

Aktivite üzerindeki sonraki tarih, mevcut zamanlayıcı ve bildirimle hatırlatılır. Yeni bir bildirim motoru yazılmaz. Alıcı, fırsat sahibi varsa odur. Yoksa müşteri sahibidir. Sahip yoksa kayıt damgalanmaz. E-posta bu dilime girmedi.

### CRM-6 — Müşteri kütüphanesi

Her müşterinin bir doküman kökü vardır. Kök, kart ilk açıldığında kısa adla oluşur ve kimliği müşteri kaydında durur. Yol `Dökümanlar / CRM / kısa ad` altındadır. Kurulum klasör açmaz. Varsayılan klasörler Teklifler, Sözleşmeler ve Görüşme notlarıdır. Fırsatın dosyası bu kökün altında durur. Fırsat kartı aynı kökü açar. Yetki, projedeki gibi devralmayı kırar ve admins, managers, Yonetim gruplarına verilir. Kütüphane dosya tutar. Teklif belgesi üretmez. Kişiye ayrı kök bu dilime girmedi.

### CRM-7 — Logo

Müşteride isteğe bağlı görsel vardır. Duvar kartında görünür. Görsel yoksa baş harf kalır. Tohuma uydurma logo girilmez.

### CRM-8 — Toplantı tutanağı

Arama ve not çizgide kalır. Toplantı türü zaman, yer ve müşterinin kişilerini taşır. Tutanak, o müşterinin Görüşme notları klasöründe bir sayfa olur. Satır sicil olarak kartta durur. Haftalık seri, ayrı takvim ve iş kaydına aksiyon bu dilime girmez.

---

## 6. Bu yol haritasında olmayanlar

Bunlar profesyonel CRM’de vardır. İlk satışı açmaz. Buraya kod yazılmaz.

- Aday kaydı ve adayın müşteri, kişi, fırsata dönüşmesi
- E-posta ve takvim senkronu
- Teklif, fiyat listesi, fatura
- Kampanya
- Mükerrer kaydı birleştirme
- Yönetici hiyerarşisi ve paylaşım kuralları
- Tahmin ve yöneticinin tahmin düzeltmesi
- Mobil uygulama
- Fırsat başına ayrı doküman kütüphanesi
- Haftalık toplantı serisi, ayrı takvim ve görüşmeden açılan iş kaydı

---

## 7. AnkaraBT gösterisi

Gösteri CRM-1’dir. Duvar kurumları listeler. TEİAŞ kartı açılır. Kişiler, fırsatlar, son görüşme ve bu kuruma bağlı çalışma alanları aynı karttadır. Tohum, `docs/ankarabt/dev/yazilim_gelistirme_calisma_alanlari.md` içindeki kurumlardan kurulur. Kişiler, tutarı boş fırsatlar ve birkaç görüşme de tohumdadır. Fırsat konusu, kurumun çalışma alanının adıdır. Uydurma fırsat tutarı, logo, kütüphane klasörü ve tutanak sayfası tohumda yoktur. Tutar yazılacaksa AnkaraBT’nin verdiği gerçek iş kullanılır. Tutanak sayfası, toplantı satırı kaydedilince açılır.
