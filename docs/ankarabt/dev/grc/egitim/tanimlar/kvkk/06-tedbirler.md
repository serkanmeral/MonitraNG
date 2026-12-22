# Tedbirler ne işe yarar

**Tedbir**, kişisel veriyi korumak için alınan teknik veya idari önlemdir. Erişim kontrolü, şifreleme, log ve eğitim tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Tedbirler**.

Özlük envanteri erişim kontrolü, şifreleme ve log seçer. Tedarikçi kaydı erişim ve log seçer. Eğitim tohumda durur; demo özlük kaydı onu seçmez. Süreç sahibi envanter taslağında bu listeden seçim yapar. `GRC Uyum` listeyi görür. Yazma **GRC KVKK** grubundadır. Kapalı satır yeni envanterde seçilmez.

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
| erisim | Erişim kontrolü | 1 |
| sifreleme | Şifreleme | 2 |
| log | Log | 3 |
| egitim | Eğitim | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **KVKK → Tedbirler** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Kontrol kaydı değildir. GRC kontrolü, süreç üzerindeki iş kuralıdır.
- Kanıt dosyası değildir. Kanıt, DI klasöründedir.
- Envanter durumu değildir.

Sıradaki: [Aktarım dayanakları](./07-aktarim-dayanaklari.md)
