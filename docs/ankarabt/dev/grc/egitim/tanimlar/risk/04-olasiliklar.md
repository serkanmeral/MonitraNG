# Olasılıklar ne işe yarar

**Olasılık**, riskin ne sıklıkla gerçekleşebileceğini 1 ile 5 arasında söyler. Nadir 1, çok sık 5’tir. Doğal ve kalan sıklık aynı listeden seçilir.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Olasılıklar**.

Tedarikçi riskinde doğal olasılık **Orta** yani 3, kalan olasılık **Düşük** yani 2’dir. Geri yükleme riskinde doğal **Sık** yani 4, kalan **Orta** yani 3’tür. Değer değişirse skor değişir. Ad değişince skor değişmez.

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
| Kod | Kısa kimlik. Kayıt açıldıktan sonra değişmez. |
| Ad | Kartta görünen ad. |
| Değer | 1–5 çarpan. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı olasılık yeni riskte seçilmez. |

Kod metin kalır. `1` yazmak yerine `nadir` kullanın. Sistem kodu sayı sanmasın diye tohum böyle durur.

## Örnekte ne görürsünüz?

| Kod | Ad | Değer | Sıra |
|---|---|---|---|
| nadir | Nadir | 1 | 1 |
| dusuk | Düşük | 2 | 2 |
| orta | Orta | 3 | 3 |
| sik | Sık | 4 | 4 |
| cok_sik | Çok sık | 5 | 5 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Olasılıklar** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Kontrol sıklığı değildir. Kontrol sıklığı, kontrolün ne zaman işlediğidir.
- Matris puanı değildir. Matris, etki çarpı olasılık sonucuna bakar.
- Etki puanı değildir. Etki, sınıf satırında 1–5 yazılır.

Sıradaki: [Cevaplar](./05-cevaplar.md)
