# AnkaraBT GRC — son durum

Yol haritası: [ROADMAP.md](./ROADMAP.md). Kalan şartname işleri: [GAP_ROADMAP.md](./GAP_ROADMAP.md).

## Son Çalışılan Konu

28 Aralık 2026’da GRC-6 kapandı. İç kontrol ve iç denetimde dönem raporu, gecikme günü düzeltmesi ve yönetici yetkisi yazıldı. Yönetici, Keeper manager kullanıcıları ile bildirim ayarında seçilen gruplardır.

## Tamamlanan İşler

- GRC-0 … GRC-5 ve GRC-10 ofiste kuruludur. Yerel arayüz `http://localhost:4000` ofis gateway’ine bakar.
- Süreç üst bağında döngü yoktur. Süreç silme; alt süreç, kontrol, bulgu, risk, KVKK, çizim ve etkilenen süreç bağında durur.
- Kontrol silme; bulgu, risk ve akış kutusunda durur. Çalışma listesi kontrolle birlikte silinir.
- Aynı süreçte aynı adlı kontrol ikinci kez açılmaz. Kontrol kaydı yalnız Kontroller sayfasından açılır.
- Eksiklik raporu süreç önerisinden alınır. Kabul, süreç klasörüne markdown yazar. Kontrol, bulgu veya aksiyon açılmaz.
- Bulgu listesi ve kartı süreç / kontrol olgunluğundadır. Kapalı bulgu düzenlenebilir. Süreç ve kontrol oluştururken isteğe bağlıdır.
- Bulgu silme; aksiyon veya çizim bağında durur.
- Aksiyon düzenlenir. Yalnız açık ve kanıtsız aksiyon silinir. Kapanış talebi sorumluya bağlıdır. Kanıt adı görünür.
- Bulgularım ve onay kutusu liste olgunluğundadır.
- İç kontrol ve iç denetim özeti ile takvim, geciken ve yaklaşan aksiyonu karta bağlar.
- GRC-6: liste süzgeci ve CSV, gecikme gerekçesi, aylık / çeyreklik / yıllık dönem raporu ekran + CSV.
- Gecikme günü tarihten hesaplanır. Yönetici günü gerekçeyle ezer.
- Yönetici yetkisi: manager kullanıcıları + iç kontrol ve iç denetim bildirim ayarında seçilen Keeper grupları. Bu yetki gecikme günü, gecikme gerekçesi ve kapanış yedeğindedir.
- GMY mevki yoksa aylık denetim raporu arka uçta `Yonetim`e düşer.

## Devam Eden İşler

- GRC-7 org bağları başlamadı. Birim ve unvan hâlâ metin yedek kullanabilir.
- Risk ve KVKK listeleri iç kontrol listesi olgunluğunda değildir.
- Bildirim kişi / grup alanları ve iç denetim aksiyon yönetici alanları arayüzde kullanılmıyor.
- İkinci seviye kontrol çizime kendiliğinden konmaz.
- Süreç silinince DI klasörü silinmez.

## Sonraki Adımlar

1. Kullanıcı GRC-6’yı yerel arayüzden kabul eder. Arayüz `http://localhost:4000`. Gateway `http://192.168.1.249:5040`.
2. Kabul sonrası sıradaki dilim GRC-7’dir: birim ve unvan org’dan gelsin.
3. UI ofise alınmaz. Backend değişince yalnız ilgili servis ofiste yenilenir.

## Önemli Notlar

- Ofis sunucusu `192.168.1.249`. Compose: `docker-compose.production.yml` + `docker-compose.ankarabt.local.apps.yml`.
- Demo kayıt ofise kopyalanmaz. Ofiste aynı tohum durur.
- AI önerir, kişi kabul eder, model kayıt açmaz.
- Yönetici grubu Tanımlamalar → Bildirim ayarları içinden seçilir. İç kontrol ve iç denetim ayrı satırdır.
- Parola bu dosyada durmaz.

## Son Güncelleme

28 Aralık 2026, akşam. GRC-6 yazıldı. Dönem raporu, gecikme günü ve yönetici grup seçimi duruyor.

## Nerede Kalmıştık

GRC-6 bitti. Sıradaki konuşma GRC-7 org bağlarıdır. Arayüz ofise alınmadı.
