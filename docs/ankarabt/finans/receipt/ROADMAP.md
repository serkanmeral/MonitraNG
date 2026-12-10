# Fiş okuma — yol haritası

**Tarih:** 8 Aralık 2026  
**Durum:** Kararlar kilitlendi. Kod yok.  
**Hedef:** Alışveriş fişini bilgisayardan veya telefon kamerasıyla bir kaleme bağlamak, Claude ile satırlara ayırmak ve şirket gideri sayılacak satırları seçmek.

Bu iş masraf modülünün dışında bir ar-ge sayfasıdır. Masrafın kaydı, onayı ve hesapları durur. Bakınız [../../dev/masraf/ROADMAP.md](../../dev/masraf/ROADMAP.md).

Bir dilim bitmeden sonrakine geçilmez.

## Kilitli kararlar

1. Sayfanın kendi kalem kaydı vardır. Onay, KDV, masraf türü ve muhasebe fişi bu işe girmez.
2. Bir kalemde bir fiş görseli durur. Seçilen satırlar ayrı kayıt açmaz. Aynı kalemin taslak satırlarıdır.
3. **Kameradan seç**, o kaleme bağlı tek kullanımlık bir adresin QR kodunu açar. Telefonda oturum yoktur. Adres tahmin edilemez. Süre dolunca, yükleme bitince veya modal kapanınca düşer.
4. Modal dört durumu gösterir: bekleniyor, telefon açtı, yükleniyor, geldi. Kod düşünce yeni yükleme yazılmaz. Düşmeden önce kaleme yazılmış görsel durur.
5. Çekim JPEG üretir. QR kodu ofisin yayınladığı adresi taşır: `https://mng.ankarabt.com`. Kalıp PDKS kapı koduyla aynıdır. PDKS adresi `https://mng.ankarabt.com/gecis?n={nonce}` biçimindedir. Fiş sayfası da bu adreste, kendi yolunda, tek kullanımlık kodla açılır. Telefon ofis ağında olmak zorunda değildir. Mobil veri aynı adresi açar. `localhost` kullanılmaz. PDKS telefon sayfası Keycloak oturumu ister. Fiş sayfası istemez. İzin, koddadır.
6. Fişi ofisteki Ollama okumaz. Okuma online görüntü modelidir. Sağlayıcı Claude’dur. İlk model Haiku’dur. Satırlar yetersiz kalırsa Sonnet’e geçilir.
7. Claude çağrısını yalnız MngLLM yapar. Offline hat bugünkü Ollama yoludur. Sohbet, çeviri ve metin çıkarımı orada kalır. Online hat fiş okumadır. Alan ayarı bütün işleri Claude’a taşımaz.
8. Anahtarın kalıcı yeri Domain kaydıdır. Keeper saklar. Sayfa açık değeri geri vermez. Aynı hesapta bu iş için ayrı bir Console anahtarı açılır. Kredi havuzu hesapla ortaktır.
9. Kullanım, MngLLM’in yazdığı satırlardan gelir: alan, iş, model, token, tahmini tutar. Kalan, yöneticinin yazdığı aylık tavan ile bu toplamın farkıdır. Claude’un kendi bakiyesi Console’da kalır.
10. Model satır önerir. Yükleyen kişi işaretler ve düzeltir. Kayıt kendiliğinden ilerlemez. Çözülen gövde satıcı, fiş tarihi ve genel toplamdı. Satırda ad, tutar ve okunabilirse KDV oranı vardır. Model satıra şirket gideri önerisi de yazar. Masraf türü yoktur.
11. Kalem ofis sunucusundaki abt alanındadır. Deneme sayfası da `https://mng.ankarabt.com` üzerindedir. Geliştirme makinesindeki kayıt telefonun hedefi değildir.
12. Kod beş dakika yaşar. PDKS kapı kodu on saniyedir. Kapı kodu ekranda yenilenir. Fişte kişi telefonu açar, kareyi seçer ve gerekirse tekrarlar. Modal kapanınca kod düşer. O ana kadar yazılmış görsel kalemde durur. Yeni çekim aynı görselin yerine geçer.

## Dilimler

### FIS-1 — Sayfa ve kalem

Taslak kalem açılır ve listelenir. Bilgisayardan eklenen resim kalemin görseli olur.

### FIS-2 — Telefondan çekim

Kameradan seç QR kodunu açar. Kod `https://mng.ankarabt.com` üzerindeki fiş sayfasını taşır ve beş dakika yaşar. Telefon sayfası kamerayı açar. Kötü kare tekrarlanır. Gönderilen JPEG kaleme yazılır. İkinci çekim aynı görselin yerine geçer. Masaüstü durumu ve önizlemeyi görür. Modal kapanınca kod düşer.

Anahtar gerekmez.

### FIS-3 — MngLLM online hat

Claude adaptörü görüntüyü ve yönergeyi alıp satır JSON’u ile token döner. Gövde satıcı, fiş tarihi ve genel toplamdı. Satırda ad, tutar, okunabilirse KDV oranı ve şirket gideri önerisi vardır. Her çağrı bir kullanım satırı yazar. Bu dilimde anahtar sunucu ayarından okunur.

Ofisteki MngLLM kabı bugün boş bekliyor. İmaj `alpine`, komut `sleep infinity`, bellek sınırı 32 MB’dir. Bu dilimde kap gerçek servis olur. Ollama kabı sohbet ve çeviri için yerinde kalır. Tek görüntüyle denenir.

### FIS-4 — Domain anahtarı ve kart

Anahtar Keeper’daki domain kaydına taşınır. MngLLM onu oradan okur. Kart anahtarın kayıtlı olduğunu, bu ayın okuma ve tutarını, aylık tavanı ve kalanı gösterir.

Kalıcı kullanım bu dilimdir. FIS-4 olmadan sayfa sunucu anahtarıyla çözebilir.

### FIS-5 — Satır seçimi

Kalemdeki görsel MngLLM’e gider. Dönen satırlar taslak olur. Kişi şirket gideri sayılacakları işaretler. Ad ve tutar düzeltilebilir.

Yöneticinin istediği sonuç bu dilimdir.

## Bu sürümde olmayanlar

- Masraf kaydı, onay, red, ödeme ve rapor
- KDV hesabı, masraf türü ve masraf merkezi
- Muhasebe fişi, e-Fatura ve kart ekstresi
- Ollama ile fiş okuma
- Claude ön ödemeli bakiyesini API’den okuma
- HEIC saklamak
- Sohbet ve çeviriyi Claude’a taşımak
- Seçilen satırdan masraf kalemi üretmek
- Yan menüye madde eklemek. Sayfayı adresi bilen açar
