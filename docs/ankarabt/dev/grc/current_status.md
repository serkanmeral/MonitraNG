# AnkaraBT GRC — son durum

Yol haritası: [ROADMAP.md](./ROADMAP.md). Kalan şartname işleri: [GAP_ROADMAP.md](./GAP_ROADMAP.md).

## Son Çalışılan Konu

22 Aralık 2026’da mevcut GRC sayfaları gözden geçirildi. Tanımlamalar, Kontroller ve Süreçler yerelde işlendi. Süreç kartına akış çizimi, süreç kütüphanesi ve süreç ağacı eklendi. Gün, Süreçler listesindeki ağaç görünümünde kapandı.

## Tamamlanan İşler

- Kilitli kararlar K1–K21 ve dilim şemaları `ROADMAP.md` içindedir.
- GRC-0 … GRC-5 yerel Docker Desktop üzerinde kuruludur. Menü, dataset, grup ve demo tohum yerelde durur.
- Tanımlamalar tek sayfada toplandı. Her sekmede yardım düğmesi ve eğitim sayfası vardır.
- Kontroller listesi tam tablodur: arama, sütun süzgeci, gelişmiş arama, sıralama, CSV, oluşturma, düzenleme, silme.
- Kontrol kartında kişiye ait çalışma listesi vardır. Yapay zekâ isteğe bağlı taslak doldurur. Geçmişte zaman ve kişi görünür.
- Süreçler listesi Kontroller ile aynı tabloyu kullanır. Liste ve Ağaç görünümü vardır. Ağaçta açma oku Kod sütunundadır. Seviye sınırı yoktur.
- Süreç kartında düzenleme, silme, etkilenen süreç etiketi, akış çizimi, geçmiş ve doküman kütüphanesi vardır.
- Akış çizimi: vue-flow tuvali, kayıt, yayın, sürüm, JSON/PNG alma, Reset, birinci seviye kontroller, mevcut kontrol ve bulgu bağlama. Kontrol ve bulgu seçimi dataset picker iledir. Kart linkleri yeni sekmede açılır.
- Kontrol kaydı yalnız Kontroller sayfasından açılır. Süreç kartındaki Kontroller sekmesi listedir. Tuval, bu listedeki kaydı kutuya bağlar.
- Bir kontrol tek sürece bağlıdır. Ortak kural süreç başına ayrı kayıt olarak durur.
- Süreç oluşunca DI klasörü açılır: `Dökümanlar / GRC / Süreçler / {kod}`. Dokümanlar sekmesi Projeler kütüphanesi gibidir. Proje bağları ve proje klasör şablonu GRC’ye alınmadı.
- Satın alma klasörüne örnek belgeler kondu: prosedür, tedarikçi seçim talimatı, sipariş onay talimatı, teklif karşılaştırma formu.
- Ağacı görmek için Satın alma altına örnek alt süreç `SRC-0008 Teklif toplama` eklendi.
- Dataset picker sütun süzgeci başlığa alındı. Sıralama DataGateway `field` / `-field` biçimine düzeltildi.

## Devam Eden İşler

- Kullanıcı GRC-0 … GRC-5 ve bugünkü Süreçler işini birlikte gözden geçiriyor. Ofise alınmadı.
- GRC-6 … GRC-9 ve GRC-11 başlamadı. GRC-10 yerelde kuruldu; kabul bekliyor.
- GRC-2 aylık raporda GMY yoksa arayüz `Yonetim`e düşeceğini yazar. Arka uç yalnız sahipleri bilgilendirir.
- Süreç silinince DI klasörü silinmez.
- Üst süreç seçiminde döngü kontrolü yoktur. Ağaç döngülü kaydı kök gibi gösterir.
- İkinci seviye kontrol çizime kendiliğinden konmaz. Kutuya elle bağlanır.
- Süreç adımı birim ve unvanı serbest metindir. Org bağı GRC-7’dedir.

## Sonraki Adımlar

1. Yarın Süreçler ve süreç kartından devam edilir. Arayüz `http://localhost:4000`. Gateway `http://localhost:5040`.
2. Süreçler kabulünden sonra sıradaki konuşma mevcut yol haritasındaki diğer sayfalar, ardından şartname boşluklarıdır.
3. Ofis taşıması ancak kullanıcı o dilimi ofise almayı istedikten sonra yapılır. UI ofise alınmaz.
4. GRC-2 aylık rapor `Yonetim` yedeği incelemede konuşulursa kapatılır.

## Önemli Notlar

- İlk hedef yerel Docker Desktop, alan `abt`. Ofis `192.168.1.249` bu kurulumun ilk hedefi değildir.
- Demo kayıt ofise kopyalanmaz. Ofiste aynı tohum yeniden yüklenir.
- Kontrol kaydı Kontroller sayfasından açılır. Süreç kartı ve tuval mevcut kaydı kullanır.
- Etkilenen süreç hiyerarşi değildir. Ağaç yalnız `ustSurecId` ile kurulur.
- Süreç kütüphanesi süreç belgesi içindir. Kanıt `Dökümanlar / GRC / Kanıtlar` altındadır.
- `GRC İç Kontrol AI` en fazla 20 kişidir. Model kayıt açmaz. Kabul kişiye aittir.
- Yerel compose: `docker-compose.production.yml` + `docker-compose.ankarabt.local.apps.yml` + `docker-compose.ankarabt.desktop.apps.yml`.
- Parola bu dosyada durmaz.

## Son Güncelleme

22 Aralık 2026, akşam. Süreç listesi, süreç kartı, akış çizimi ve süreç kütüphanesi yerelde duruyor. Gün burada kapandı.

## Nerede Kalmıştık

Süreçler ağacı Kod sütunundan açılıyor. Yarın Süreçler üzerinden devam edilecek. Ofis taşıması yok.
