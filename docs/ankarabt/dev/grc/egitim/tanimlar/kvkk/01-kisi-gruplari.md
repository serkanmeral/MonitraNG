# Kişi grupları ne işe yarar

**Kişi grubu**, kişisel verisi işlenen insan kümesini söyler. Çalışan, müşteri, tedarikçi ve ziyaretçi tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Kişi grupları**.

Envanter kartında kişi grubu seçilir. Personel özlük işlemi **Çalışan** grubundadır. Tedarikçi iletişim kaydı **Tedarikçi** grubundadır. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| calisan | Çalışan | 1 |
| musteri | Müşteri | 2 |
| tedarikci | Tedarikçi | 3 |
| ziyaretci | Ziyaretçi | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Kişi grupları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Taraf kaydı değildir. Taraf, veri sorumlusu veya işleyendir.
- Keeper grubu değildir. `GRC KVKK` bir yetki grubudur; kişi grubu envanter sözlüğüdür.
- Alıcı grubu değildir. Alıcı, verinin kime gittiğini söyler.

Sıradaki: [Veri kategorileri](./02-veri-kategorileri.md)
