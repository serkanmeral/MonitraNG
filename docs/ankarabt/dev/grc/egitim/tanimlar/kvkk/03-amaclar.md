# İşleme amaçları ne işe yarar

**Amaç**, kişisel verinin neden işlendiğini söyler. Sözleşme, hukuki yükümlülük ve meşru menfaat tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Amaçlar**.

Özlük işlemi sözleşme ve hukuki yükümlülük amaçlarını seçer. Tedarikçi kaydı meşru menfaat seçer. Amaç, hukuki sebep ile yan yana durur. İkisi aynı şey değildir: amaç işin gerekçesi, sebep kanuni dayanaktır. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| sozlesme | Sözleşme | 1 |
| hukuki | Hukuki yükümlülük | 2 |
| mesru | Meşru menfaat | 3 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Amaçlar** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Hukuki sebep değildir. Sebep listesi ayrı sekmededir.
- Faaliyet adı değildir. Faaliyet, “Personel özlük işlemleri” gibi kayıttır.
- Aktarım dayanağı değildir.

Sıradaki: [Hukuki sebepler](./04-hukuki-sebepler.md)
