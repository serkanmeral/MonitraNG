# AnkaraBT — son durum

## Son Çalışılan Konu

PDKS kişi kaydı. Rapordaki isimden bir personelin giriş, çıkış, mola ve geçiş karesi açılır.

## Tamamlanan İşler

- Sayfa `/apps/pdks/kisi`. Aralık ve lokasyon rapordaki seçimle gelir. Günler yeniden eskiye dizilir.
- En son gelinen gün açık başlar. Diğer günler kapalıdır. Başlığa tıklayınca açılır. Kapalı günün karesi istenmez.
- Çıkış açık molayı kapatmışsa dönüş satırı yoktur. Çıkışın altında “Mola çıkışla kapandı.” yazar.
- Kare ayrıca istenir, tıklanınca büyür. Yoksa “Fotoğraf yok” yazar. Kare kimlik değildir.
- Uç `GET /api/v1/pdks/people/{personId}` ve `GET /api/v1/pdks/passages/{id}/photo`. Görme yetkisi raporla aynıdır.
- Ofisteki MngExtensions 20 Kasım akşamı bu uçlarla yeniden yayınlandı. Konteyner sağlıklı. Kayıt yerel arayüzde görüldü.
- Giriş yer tutucusu Türkçede “Kullanıcı adınızı giriniz”, İngilizcede “Enter your password” ile aynı biçimde “Enter your username” oldu. Bu yalnız yerel arayüzdedir.

## Devam Eden İşler

- Kişi kaydı ofisteki Mng.Ui imajında yoktur. Deneme, ofis ağ geçidine bağlı yerel arayüzdedir.
- Yan menü satırı `docs/ankarabt/dev/pdks/scripts/setup-abt-pdks-menu.py` içindedir. Betik ofiste çalıştırılmadı. Sayfaya rapordaki isimden girilir.
- Kişi kaydı, günün açılıp kapanması ve giriş yer tutucusu henüz commit edilmedi.
- PDKS planına kişi kaydı kararı yazılmadı.

## Sonraki Adımlar

1. Kişi kaydı sayfasını ofisteki Mng.Ui imajına almak.
2. Menü betiğini çalıştırıp **Kişi kaydı** satırını yan menüye koymak.
3. Yerel değişiklikleri commit etmek. Kapsam: kişi sayfası, rapor bağlantısı, MngExtensions kişi ucu, giriş yer tutucuları.
4. İstenirse PDKS planına bu sayfayı eklemek.

## Önemli Notlar

- Ofisteki MngExtensions bu ucu taşır. Arayüz imajı taşımaz. Canlı sitede `/apps/pdks/kisi` henüz yoktur.
- Reddedilen ve yok sayılan satırlar bu sayfada yoktur.
- Geçiş grubu `Abt Calisan` dur. `idari isler` raporu ve kişi kaydını görür, kapıdan geçemez.
- Karşılama mesajı kabuğu 17 Kasım’da bitti. Ofisteki Mng.Ui imajı onu da henüz taşımaz.

## Son Güncelleme

20 Kasım 2026, akşam. Kişi kaydı yerel arayüzde açıldı, günler açılır kapanır yapıldı, MngExtensions ofiste yayınlandı.

## Nerede Kalmıştık

Kişi kaydı çalışıyor. Sıradaki iş, aynı sayfayı ofis arayüzüne almak ve commit etmektir. Menü satırı betikte durur, ofiste kurulmadı.
