# Alıcı grupları ne işe yarar

**Alıcı grubu**, kişisel verinin kurum içinde veya dışında kime aktarıldığını söyler. İş birimi, iştirak, tedarikçi ve kamu tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Alıcı grupları**.

Özlük envanteri iş birimi ve tedarikçi seçer. Bordro işleyeni tedarikçi alıcısıdır. Alıcı grubu, taraf kaydının adı değildir. Taraf, “Demo bordro işleyen” gibi tek kurumdur. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| is_birimi | İş birimi | 1 |
| istirak | İştirak | 2 |
| tedarikci | Tedarikçi | 3 |
| kamu | Kamu | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Alıcı grupları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Taraf listesi değildir. Taraf, Taraflar sekmesindedir.
- Kişi grubu değildir. Kişi grubu, verisi işlenen insan kümesidir.
- Aktarım satırı değildir. Aktarım, yön, taraf ve dayanak taşır.

Sıradaki: [Tedbirler](./06-tedbirler.md)
