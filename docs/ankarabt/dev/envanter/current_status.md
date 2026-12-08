# AnkaraBT Envanter — son durum

## Son Çalışılan Konu

Personel zimmetini Operation Core iş kaleminden çıkarıp tanımlar ve giriş fişi ile kurmak. Tanımlamalar kapatıldı. Giriş fişi ilk hali ofisteki veriye yazıldı.

## Tamamlanan İşler

- Yan menüde **AnkaraBT-Envanter**. Altında **Tanımlamalar** ve **Giriş fişleri**. Görme: yöneticiler, `Yonetim`, `idari isler`. `Abt Calisan` görmez.
- Tanımlamalar sol sekmeli: Depolar, Raflar, Ürün türleri, Markalar, Katalog, Tedarikçiler.
- Depoda tek varsayılan depo (`DEP-ANA`). Raf sayısı listede hesaplanır. Evet/Hayır yerine ikon.
- Raf sözü ekranda raf. Veri kümesi adı `zimmet_depo_lokasyonlari` duruyor.
- Ürün türü listesinde Seri no, Demirbaş ve Aktif yeşil onay / kırmızı çarpı.
- Marka birden fazla ürün türü taşır (`urunTuruIds`). Katalogda marka kutusu seçilen türe göre daralır. Türü boş marka gelmez. Tür değişince seçili marka silinir.
- Kişi seçici: arama, departman süzgeci, seçili satır. Departman süzgeci Keeper’da olmadığı için ilk 500 kayıt yerelde süzülür.
- İlişki kutularında kayıt kimliği görünmez. Aynı addan iki kayıt varsa sağda kod etiketi durur.
- Tedarikçi formu ofiste yoktu, açıldı. Dört örnek kayıt var. Ödeme vadesi formda yok. Notlar zengin metin. Ana tedarikçi listede ünvan.
- Katalog tedarikçi tutmaz. Kart tür, ad, marka ve modeldir.
- Giriş fişi (`zimmet_giris_fisleri` / `zimmet_giris_satirlari`) ofiste oluşturuldu. Fiş kaydedilince satır eklenir. **Stoğa al** her satırdan `depoda` bir demirbaş açar, hareket yazar, fişi kilitler. Depo boşsa varsayılan depo kullanılır. Seri no ile takip edilen üründe seri no zorunlu.

## Devam Eden İşler

- Giriş fişi ofis arayüz imajında yok. Yerel `npm run dev` ile bakılır. Ofisteki `mngui` ve `mngdatagateway` imajları bu kodu ancak yayınlanınca taşır.
- Markaların çoğunun ürün türü boş. Katalogda marka kutusu tür seçilmeden ve tür işaretlenmeden boş kalır.
- Kendi kendine bağ (ana tedarikçi) veri katmanında tek seviye açılacak şekilde kodlandı. Ofisteki DataGateway imajı bunu henüz taşımayabilir. Liste ünvanı arayüz satırdan okur.

## Sonraki Adımlar

1. Giriş fişini yerel arayüzde dene: fiş, satır, stoğa al, demirbaş `depoda`, varsayılan depo.
2. Markalara ürün türü işle, katalogda süzgeci dene.
3. Sonra zimmet atama ve teslim. Teslim kabul bekler. İmza oturumun üstündedir. Yönetici onayı bu turda yok.
4. Sıra: tutanak PDF, imza, iade, zimmetlerim, etiket. Adetle takip, garanti süreci, hurda ve sayım daha sonra.

## Önemli Notlar

- Eski Operation Core depo girişi ve personel zimmeti duruyor. Yeni ekranlar kullanılana kadar silinmez.
- Demirbaş alanı `lokasyonId`. Ekranda adı raf. Alan kodu değişmedi.
- Katalogdaki eski `marka` metin alanı formda yok. Yeni kart `markaId` kullanır.
- Vergi dairesi bu turda yok. Vergi numarası yeter. Tedarikçi fişte durur, katalog kartında durmaz.
- Kişi, izin ve belge verisi ofis Mongo’dadır. Bu oturumun form ve fiş kayıtları `http://192.168.1.249:5040` üzerindeki `abt` alanına yazıldı.

## Son Güncelleme

8 Aralık 2026, akşam. Tanımlamalar kapatıldı, giriş fişi veri kümesi ve formu ofise yazıldı. Deneme yarına kaldı.

## Nerede Kalmıştık

Tanımlar bitti. Sıradaki deneme giriş fişi. Menü **AnkaraBT-Envanter / Giriş fişleri**. Fiş kaydı, satır, **Stoğa al**. Olursa zimmet atama ve teslim konuşulacak.
