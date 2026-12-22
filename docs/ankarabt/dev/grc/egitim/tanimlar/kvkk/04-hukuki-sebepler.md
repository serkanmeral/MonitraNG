# Hukuki sebepler ne işe yarar

**Hukuki sebep**, işlemenin kanuni dayanağını söyler. Açık rıza, sözleşme, kanun ve meşru menfaat tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Hukuki sebepler**.

Özlük işlemi sözleşme ve kanun sebeplerini seçer. Tedarikçi kaydı meşru menfaat seçer. Açık rıza tohumda durur; demo envanter onu seçmez. Rıza gereken yeni faaliyette bu satır kullanılır. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| sozlesme | Sözleşme | 2 |
| kanun | Kanun | 3 |
| mesru | Meşru menfaat | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Hukuki sebepler** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İşleme amacı değildir.
- Aktarım dayanağı değildir. Yurt dışı aktarımın kendi dayanak listesi vardır.
- Aydınlatma metni değildir. Aydınlatma, faaliyet kartından yürür.

Sıradaki: [Alıcı grupları](./05-alici-gruplari.md)
