# İç denetim bulgu durumları ne işe yarar

**Bulgu durumu**, iç denetim bulgusunun yaşam adıdır. Değer aksiyonlardan türer. İç kontroldeki üç adla aynı kural işler. Liste ayrıdır.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Bulgu durumları**.

Bütün aksiyonlar kapalıysa bulgu kapanır. Bir kısmı kapalıysa kısmen kapalı olur. Demo yedekleme bulgusunda iki aksiyon açıktır. Görev ayrılığı bulgusunda tek aksiyon kapanış talebindedir.

## Liste

Listenin üstünde **Yeni Kayıt**, yenile ve dışa aktarma durur. Arama kutusu kod ve adda arar. Satıra tıklayınca kayıt penceresi açılır.

| Düğme | Ne işe yarar |
|---|---|
| Yeni Kayıt | Boş pencere açar. Kod ve ad yazılmadan kayıt olmaz. |
| Yenile | Listeyi sunucudan tekrar okur. |
| Dışa aktarma | Görünen satırları JSON veya CSV olarak indirir. |
| Satır düzenle | Aynı pencereyi dolu açar. Kod bu pencerede kilitlidir. |


## Alanlar

| Alan | Ne işe yarar |
|---|---|
| Kod | Kısa kimlik. Kayıt açıldıktan sonra değişmez. Küçük harf ve alt çizgi kullanın. Örnek: `erisim`. |
| Ad | Listede ve seçim kutusunda görünen ad. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | **Açık** yeni kayıtta seçilir. **Kapalı** satır listede durur; yeni kayıtta seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Sıra |
|---|---|---|
| acik | Açık | 1 |
| kismen | Kısmen Kapalı | 2 |
| kapali | Kapalı | 3 |

Kodları değiştirmeyin. Adı düzeltmek yeter.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç denetim → Bulgu durumları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İç kontrol bulgu durumu değildir. İki liste ayrıdır.
- Aksiyon durumu değildir. Aksiyonun kendi üç adı vardır.
- Gecikme bayrağı değildir. Gecikme, hedef tarihi geçen açık aksiyondadır.

Sıradaki: [Aksiyon durumları](./07-aksiyon-durumlari.md)
