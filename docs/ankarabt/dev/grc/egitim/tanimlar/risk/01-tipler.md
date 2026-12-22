# Risk tipleri ne işe yarar

**Risk tipi**, kütük kaydının hangi iş ailesine girdiğini söyler. Operasyonel, uyum, finansal, BT ve itibar tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Tipler**.

Risk kartında tip seçilir. Tedarikçi seçimi riski **Operasyonel**dir. Geri yükleme riski **BT**dir. Tip, etki sınıfı değildir. Operasyonel tipindeki bir riskin finansal etkisi de puanlanabilir.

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
| operasyonel | Operasyonel | 1 |
| uyum | Uyum | 2 |
| finansal | Finansal | 3 |
| bt | BT | 4 |
| itibar | İtibar | 5 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Tipler** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Etki sınıfı değildir. Sınıf, puan satırının adıdır.
- Faaliyet değildir. Faaliyet, satın alma veya yedekleme gibi iş koludur.
- İç denetim bulgu grubu değildir.

Sıradaki: [Faaliyetler](./02-faaliyetler.md)
