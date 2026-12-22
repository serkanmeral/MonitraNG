# Risk aksiyon durumları ne işe yarar

**Aksiyon durumu**, risk azaltma işinin nerede durduğunu söyler. Açık, kapanış talebi ve kapalı. Kural, bulgu aksiyonu ile aynıdır.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Aksiyon durumları**.

Tedarikçi riskinde iki aksiyon açıktır; biri gecikmiştir. Geri yükleme aksiyonu kapanış talebindedir. Kodlar kilitlidir.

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
| acik | Açık | 1 |
| talep | Kapanış talebi | 2 |
| kapali | Kapalı | 3 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Aksiyon durumları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Risk durumu değildir. Risk kaydı taslak veya yayında olabilir; aksiyon ayrıdır.
- İç kontrol aksiyon durumu değildir. Liste ayrıdır.
- Kabul onayı değildir. Kabul, risk cevabı Kabul iken ayrı yürür.

Sıradaki: [Bildirim ayarları](./09-bildirim-ayarlari.md)
