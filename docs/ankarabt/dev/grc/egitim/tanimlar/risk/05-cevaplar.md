# Risk cevapları ne işe yarar

**Cevap**, kurumun risk karşısında ne yapacağını söyler. Kabul, azalt, devret ve kaçın tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Cevaplar**.

Tedarikçi riskinin cevabı **Azalt**tır. Geri yükleme riskinin cevabı **Kabul**dür. Kabul seçilince kalan seviye, kabul eşiğini aşıyorsa onay talebi açılır. Azalt, devret ve kaçın bu talebi açmaz.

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

Kod `kabul` kilitlidir. Adı “Üstlen” yapmak kabul kuralını bozmaz; yine de tohum adı kalsın ki eğitim ve rapor aynı dili konuşsun.

## Örnekte ne görürsünüz?

| Kod | Ad | Sıra | Anlamı |
|---|---|---|---|
| kabul | Kabul | 1 | Risk olduğu gibi taşınır. Eşik aşılırsa onay gerekir. |
| azalt | Azalt | 2 | Kontrol veya aksiyonla skor düşürülür. |
| devret | Devret | 3 | Risk başka tarafa bırakılır. Sigorta veya sözleşme gibi. |
| kacin | Kaçın | 4 | İşi bırakmak veya yolu değiştirmek. |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Cevaplar** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Kabul seviyesi değildir. Seviye, eşiği tutar.
- Aksiyon değildir. Azalt cevabı aksiyon doğurabilir; cevap satırı işin kendisi değildir.
- Bulgu durumu değildir.

Sıradaki: [Kabul seviyeleri](./06-kabul-seviyeleri.md)
