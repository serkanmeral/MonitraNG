# Kontrol sıklıkları ne işe yarar

**Kontrol sıklığı**, kontrolün ne kadar arayla uygulandığını söyler. İşlem anında ayrıdır. Günlük, haftalık, aylık, çeyreklik ve yıllık takvim aralığıdır.

Menü: **GRC → Tanımlamalar**. Solda **Çekirdek → Kontrol sıklıkları**.

Kontrol kartı sıklığı buradan seçer. **Hesap açılışı** işlem anındadır: her yeni hesapta bakılır. **Yedek kontrolü** günlüktür. **Geri yükleme denemesi** çeyrekliktir. Sıklık, takvimde kendiliğinden iş açmaz. Ne zaman bakılacağını söyler.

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

Kurulum altı satırla açılır.

| Kod | Ad | Sıra |
|---|---|---|
| islem_aninda | İşlem anında | 1 |
| gunluk | Günlük | 2 |
| haftalik | Haftalık | 3 |
| aylik | Aylık | 4 |
| ceyreklik | Çeyreklik | 5 |
| yillik | Yıllık | 6 |

Hepsi açıktır. Yeni bir aralık, örneğin “İki yılda bir”, ancak gerçekten ayrı izlenecekse eklenir.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Çekirdek → Kontrol sıklıkları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Zamanlayıcı işi değildir. Hatırlatma günleri bildirim ayarlarındadır.
- Kontrolün kendisi değildir. Sıklık, kontrol kartındaki bir alandır.
- Risk olasılığı değildir. Olasılık, risk puanının çarpanıdır.

Sıradaki: [İç kontrol risk seviyeleri](../ic/01-risk-seviyeleri.md)
