# İç kontrol bulgu durumları ne işe yarar

**Bulgu durumu**, iç kontrol bulgusunun yaşam adıdır. Değer elle seçilmez. Aksiyonların durumundan türer. Bu sayfa, o üç adın ekranda nasıl yazılacağını tutar.

Menü: **GRC → Tanımlamalar**. Solda **İç kontrol → Bulgu durumları**.

Bütün aksiyonlar kapalıysa bulgu **Kapalı** olur. Bir kısmı kapalıysa **Kısmen Kapalı** olur. Aksi halde **Açık** kalır. Demo sipariş bulgusunda iki aksiyon da açıktır; bulgu açık durur. Hesap bulgusunda tek aksiyon kapanış talebindedir; talep henüz onaylanmadığı için aksiyon kapalı sayılmaz.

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

Bu listede satır silmek yerine adı düzeltin. Kodları `acik`, `kismen`, `kapali` olarak bırakın.

## Örnekte ne görürsünüz?

| Kod | Ad | Sıra |
|---|---|---|
| acik | Açık | 1 |
| kismen | Kısmen Kapalı | 2 |
| kapali | Kapalı | 3 |

Kodlar sistem tarafından okunur. Adı “Tamamlandı” yapmak kapanış kuralını değiştirmez. Yeni bir dördüncü durum eklemek iş akışını genişletmez.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç kontrol → Bulgu durumları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Aksiyon durumu değildir. Aksiyonun kendi üç adı ayrı listededir.
- Gecikme bayrağı değildir. Hedef tarihi geçen açık aksiyon gecikmeli sayılır; durum adı bundan değişmez.
- Onay kutusu değildir. Kapanış, sorumlu talep eder, onaycı onaylar.

Sıradaki: [Aksiyon durumları](./04-aksiyon-durumlari.md)
