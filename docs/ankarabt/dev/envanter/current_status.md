# AnkaraBT Envanter — son durum

## Son Çalışılan Konu

Personel zimmeti fiş, tutanak ve telefon imzası ile yürüyor. Tanımlamalara tek sayfalık Ayarlar eklendi. Teslim listesi kişiye ve gruba göre süzülüyor.

## Tamamlanan İşler

- Yan menü **AnkaraBT-Envanter**. Tanımlamalar ve Giriş fişleri yöneticiler, `Yonetim` ve `idari isler` içindir. Teslim menüsünü çalışan da açar; tanımları ve giriş fişini açamaz.
- Manager grubu tanımlamalar ve teslim sayfasına grup yetkisi aranmadan girer ve bütün teslim fişlerini görür.
- Tanımlamalar sol sekmeli. **Ayarlar** liste değildir. Tek sayfada Envanter yönetim grupları seçilir. Kayıt `zimmet_ayarlar`, anahtar `ayar`. Seçimi Manager grubu kaydeder.
- Seçilen gruplar bütün teslim fişlerini görür. Diğer kişiler yalnız personel oldukları veya teslim ettikleri fişleri görür.
- Depo, raf, ürün türü, marka, katalog ve tedarikçi tanımları duruyor. Raf sözü ekranda raf. Veri kümesi adı `zimmet_depo_lokasyonlari`.
- Giriş fişi stoğa alınca demirbaş `depoda` açılır. Teslim fişi (`zimmet_teslim_fisleri`) taslaktan **Teslim et** ile `teslim_edildi` olur. Teslim eden, oturumdaki kişidir (`teslimEdenId`).
- Tutanak Word şablonu `ZIMMET-TUTANAK`. Gövde fiş ve demirbaş satırlarıdır. Teslim eden ve teslim alan imza kutuları şablonda yok. İmzalar ayrı sayfadadır.
- İşlemler menüsü Teslim, Tutanak, İmza ve Kayıt olarak ayrılır. Her maddenin ikonu vardır.
- İmza telefondadır. Teslim eden ve teslim alan ayrı kod açar. Herkes yalnız kendi fişinde kendi imzasını görür. İkinci imza aynı PDF’i günceller. Teslim alan imzalayınca kabul bekleyen demirbaş `zimmetli` olur.
- İmzalı tutanak ayrı sütundadır. **İmzayı doğrula**, Word tutanağın yeniden üretilen özeti ile imzada saklanan kodu karşılaştırır. Kod, PDF’in her seferinde değişen belge kimliğini ve tarih damgasını ayıklar.
- Liste sütunları: ilk Word tutanak ve imzalı PDF.

## Devam Eden İşler

- İade, zimmetlerim ve etiket yok.
- Daha önce üretilmiş Word tutanak eski şablondadır. İmza varsa yeniden üretilmez.
- Eski imza sayfasındaki uzun kod, belge kimliğini de içerir. Düğmenin kaydettiği kodla aynı dizi olmayabilir. Yeni imzalarda sayfadaki kod ile düğme aynı kodu kullanır.

## Sonraki Adımlar

1. İade: zimmetli demirbaş depoya döner, iade tutanağı ve imzası ayrıca konuşulur.
2. Zimmetlerim ve etiket.

## Önemli Notlar

- Eski Operation Core depo girişi ve personel zimmeti duruyor. Yeni ekranlar `AnkaraBT-Envanter` altındadır.
- Katalog kartı tür, ad, marka ve modeldir. Tedarikçi giriş fişindedir.
- Kişi kimliği `mng_person_id` ile eşleşir. Oturum kimliği (`sub`) kişi kaydı değildir.
- Ayar ve fiş verisi ofisteki `abt` alanındadır. Adres `http://192.168.1.249:5040`.
- Kurulum: `docs/ankarabt/dev/envanter/scripts/setup-abt-envanter-ayarlar.py`.

## Son Güncelleme

10 Aralık 2026, akşam. Ayarlar sayfası, teslim görünürlüğü, tutanak şablonu, telefon imzası ve imza doğrulama ofis verisine ve koda işlendi.

## Nerede Kalmıştık

Teslim fişi, tutanak ve iki taraflı telefon imzası çalışıyor. Sıradaki iş iade.
