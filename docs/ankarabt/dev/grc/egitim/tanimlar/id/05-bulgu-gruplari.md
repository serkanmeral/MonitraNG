# Bulgu grupları ne işe yarar

**Bulgu grubu**, iç denetim bulgusunu iş ailesine ayırır. Operasyon, BT, uyum ve finans tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Bulgu grupları**.

Yedekleme bulgusu **BT** grubundadır. Tedarikçi seçimi bulgusu **Operasyon** grubundadır. Grup, birim adı değildir. Bilgi İşlem birimi BT grubunda da uyum grubunda da bulgu taşıyabilir.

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
| operasyon | Operasyon | 1 |
| bt | BT | 2 |
| uyum | Uyum | 3 |
| finans | Finans | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç denetim → Bulgu grupları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İç kontrol konusu değildir. Konu listesi ayrıdır.
- Risk tipi değildir. Tip, risk kütüğündedir.
- Denetim dönemi değildir. Dönem, Denetimler sekmesindedir.

Sıradaki: [Bulgu durumları](./06-bulgu-durumlari.md)
