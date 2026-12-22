# İç kontrol risk seviyeleri ne işe yarar

**Risk seviyesi**, iç kontrol bulgusunun ağırlığını söyler. Düşük, orta, yüksek ve kritik tohum olarak durur. Ağırlık, performans skorunda bu sayıyla çarpılır.

Menü: **GRC → Tanımlamalar**. Solda **İç kontrol → Risk seviyeleri**.

Bulgu açılırken seviye seçilir. Demo kayıtta onaysız sipariş **Yüksek**, kapanmamış hesap **Kritik** durur. Seviye adı listede ve kartta görünür. Ağırlık büyüdükçe aynı gecikme skoru daha çok etkiler.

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

Ağırlık 5, kritiğin diğerlerinden belirgin ayrılması içindir. Kurum kendi skalasını yazabilir. Sıra, kabul eşiği değildir; o kural risk kütüğündedir.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç kontrol → Risk seviyeleri** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Risk kütüğü kaydı değildir. Kütük, doğal ve kalan puanı ayrı hesaplar.
- İç denetim risk seviyesi değildir. İki liste ayrı durur; adları benzese de kayıtlar karışmaz.
- Matris rengi değildir. Renk, risk matrisindedir.

Sıradaki: [Konular](./02-konular.md)
