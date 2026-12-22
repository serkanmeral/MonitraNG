# Etki sınıfları ne işe yarar

**Etki sınıfı**, riskin hangi bakımdan zarar verdiğini söyler. Finansal, operasyonel, itibar ve uyum tohum olarak durur. Doğal ve kalan puan her sınıfta ayrı yazılır.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Etki sınıfları**.

Risk kartında her açık sınıf için 1–5 etki puanı istenir. Doğal skor, sınıflardaki en yüksek etki ile sıklığın çarpımıdır. Kalan skor, kontroller sonrası aynı hesaptır. Tedarikçi riskinde doğal operasyonel etki 4, sıklık orta yani 3’tür; doğal skor 12 olur.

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
| finansal | Finansal | 1 |
| operasyonel | Operasyonel | 2 |
| itibar | İtibar | 3 |
| uyum | Uyum | 4 |

Yeni sınıf eklemek kartta yeni puan satırı açar. Kullanılmayan sınıfı kapatın.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Etki sınıfları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Risk tipi değildir. Tip, kaydın ailesidir.
- Olasılık değildir. Olasılık, çarpımın ikinci yanıdır.
- Matris seviyesi değildir. Matris, çarpım sonucunu Düşük–Kritik aralığına yerleştirir.

Sıradaki: [Olasılıklar](./04-olasiliklar.md)
