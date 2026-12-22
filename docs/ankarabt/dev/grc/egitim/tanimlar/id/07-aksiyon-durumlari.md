# İç denetim aksiyon durumları ne işe yarar

**Aksiyon durumu**, denetim düzeltmesinin nerede durduğunu söyler. Açık, kapanış talebi ve kapalı. Kapanışı **GRC İç Denetim** onaylar. `Yonetim` de onaylayabilir.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Aksiyon durumları**.

Sorumlu talep eder, durum kapanış talebi olur. Onaydan sonra kapalı olur. Demo görev ayrılığı aksiyonu talep durumundadır. Yedekleme aksiyonlarından biri gecikmiştir; durum yine açıktır. Gecikme, kapanınca veya gerekçeli denetimde düşer.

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
2. Soldan **İç denetim → Aksiyon durumları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- İç kontrol aksiyon durumu değildir. Onay grubu ayrıdır.
- Bulgu durumu değildir. Bulgu, aksiyon toplamından türer.
- Bildirim ayarı değildir.

Sıradaki: [Bildirim ayarları](./08-bildirim-ayarlari.md)
