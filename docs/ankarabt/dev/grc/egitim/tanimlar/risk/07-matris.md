# Risk matrisi ne işe yarar

**Matris**, etki çarpı olasılık sonucunu bir seviyeye yerleştirir. Demo 5×5 çarpımdır. En düşük 1, en yüksek 25’tir.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Matris**.

Doğal skor ve kalan skor aynı matrise bakılır. Skor, satırın en düşük ve en yüksek puanı arasındaysa o seviye yazılır. Aralıklar birbirinin üstüne binmemelidir. Boşluk kalırsa o puan seviyesiz durur.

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
| Ad | Seviye adı. |
| En düşük puan | Aralık başı. |
| En yüksek puan | Aralık sonu. |
| Renk | Yonga rengi. |
| Sıra | Seviye sırası. Kabul eşiği buna bakar. |
| Durum | Kapalı satır hesaba girmez. |

Sıra, kabul eşiği karşılaştırmasında da okunur. Düşük 1, kritik 4 kalmalıdır.

## Örnekte ne görürsünüz?

| Kod | Ad | En düşük | En yüksek | Renk | Sıra |
|---|---|---|---|---|---|
| dusuk | Düşük | 1 | 4 | success | 1 |
| orta | Orta | 5 | 9 | info | 2 |
| yuksek | Yüksek | 10 | 16 | warning | 3 |
| kritik | Kritik | 17 | 25 | error | 4 |

Tedarikçi riskinde doğal skor 12’dir; matris **Yüksek** der. Renk, listedeki yonganın rengidir. `success`, `info`, `warning`, `error` kullanın.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Matris** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Olasılık listesi değildir.
- Etki sınıfı değildir.
- İç kontrol risk seviyesi değildir. O liste ağırlık tutar; 5×5 çarpım yapmaz.

Sıradaki: [Aksiyon durumları](./08-aksiyon-durumlari.md)
