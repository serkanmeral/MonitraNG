# İç denetim risk seviyeleri ne işe yarar

**Risk seviyesi**, iç denetim bulgusunun ağırlığını söyler. İç kontroldeki listeyle aynı adları taşır. Kayıtlar ayrıdır. Bir listedeki adı değiştirmek diğerini değiştirmez.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Risk seviyeleri**.

Denetim bulgusu açılırken seviye seçilir. Demo yedekleme bulgusu **Yüksek**, görev ayrılığı bulgusu **Kritik** durur. Ağırlık, denetim skorunda çarpan olur.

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
| Kod | Kısa kimlik. Kayıt açıldıktan sonra değişmez. |
| Ad | Bulgu kartında görünen seviye adı. |
| Ağırlık | Performans skoru bu sayı ile çarpılır. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı seviye yeni bulguda seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Ağırlık | Sıra |
|---|---|---|---|
| dusuk | Düşük | 1 | 1 |
| orta | Orta | 2 | 2 |
| yuksek | Yüksek | 3 | 3 |
| kritik | Kritik | 5 | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç denetim → Risk seviyeleri** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İç kontrol risk seviyesi değildir. İki ekip ayrı sözlük kullanır.
- Risk kütüğü puanı değildir. Kütük, etki çarpı olasılık hesaplar.
- Risk açıklaması değildir. Açıklama, hazır gerekçe metnidir.

Sıradaki: [Risk açıklamaları](./03-risk-aciklamalari.md)
