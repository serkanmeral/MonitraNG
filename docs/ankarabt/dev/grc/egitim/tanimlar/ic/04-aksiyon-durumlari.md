# İç kontrol aksiyon durumları ne işe yarar

**Aksiyon durumu**, bir düzeltme işinin nerede durduğunu söyler. Açık iş yürür. Kapanış talebi onay bekler. Kapalı iş bitmiştir.

Menü: **GRC → Tanımlamalar**. Solda **İç kontrol → Aksiyon durumları**.

Sorumlu kanıt yükleyip kapanış ister. Durum **Kapanış talebi** olur. Onaycı kabul ederse **Kapalı** olur. Reddederse iş yeniden açık kalır. Demo hesap aksiyonu talep durumundadır. Sipariş aksiyonları açıktır; biri hedef tarihi geçmiştir.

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
| talep | Kapanış talebi | 2 |
| kapali | Kapalı | 3 |

Kodlar kilitlidir. Yeni durum eklemek onay zincirini değiştirmez.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç kontrol → Aksiyon durumları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Bulgu durumu değildir. Bulgu, aksiyonların toplamından türer.
- Bildirim ayarı değildir. Hatırlatma günü ayrı sekmededir.
- Risk aksiyon durumu değildir. Risk kendi listesini kullanır.

Sıradaki: [Bildirim ayarları](./05-bildirim-ayarlari.md)
