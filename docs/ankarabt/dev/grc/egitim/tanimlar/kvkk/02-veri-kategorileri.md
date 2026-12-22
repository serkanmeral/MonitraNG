# Veri kategorileri ne işe yarar

**Veri kategorisi**, işlenen kişisel verinin türünü söyler. Kimlik, iletişim, finans, özlük ve lokasyon tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Veri kategorileri**.

Özlük envanteri kimlik, iletişim, özlük ve finans seçer. Tedarikçi kaydı kimlik ve iletişim seçer. Kategori, tek bir alan adı değildir. “T.C. kimlik no” kimlik kategorisinin içindedir. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| kimlik | Kimlik | 1 |
| iletisim | İletişim | 2 |
| finans | Finans | 3 |
| ozluk | Özlük | 4 |
| lokasyon | Lokasyon | 5 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Veri kategorileri** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İşleme amacı değildir. Amaç, neden işlendiğini söyler.
- Tedbir değildir. Tedbir, nasıl korunduğunu söyler.
- Envanter kaydı değildir.

Sıradaki: [Amaçlar](./03-amaclar.md)
