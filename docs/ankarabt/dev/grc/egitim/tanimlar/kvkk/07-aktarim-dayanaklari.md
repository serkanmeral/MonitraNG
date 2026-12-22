# Aktarım dayanakları ne işe yarar

**Aktarım dayanağı**, kişisel verinin başka tarafa hangi hukuki dayanakla gittiğini söyler. Açık rıza, yeterlilik ve taahhütname tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Aktarım dayanakları**.

Özlük aktarımı **Demo bordro işleyen** tarafına **Taahhütname** ile gider. Tedarikçi kaydındaki yurt dışı aktarım da taahhütname kullanır. Dayanak, hukuki sebep listesinden ayrıdır. İşleme sebebi kanun olabilir; aktarım yine taahhütname isteyebilir. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| acik_riza | Açık rıza | 1 |
| yeterlilik | Yeterlilik | 2 |
| taahhutname | Taahhütname | 3 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Aktarım dayanakları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Hukuki sebep değildir.
- Aktarım satırı değildir. Satır, yön, taraf, dayanak ve açıklama taşır.
- Taraf kaydı değildir.

Sıradaki: [Taraflar](./08-taraflar.md)
