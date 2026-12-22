# Risk açıklamaları ne işe yarar

**Risk açıklaması**, denetim bulgusuna hazır gerekçe verir. Denetçi her seferinde aynı cümleyi yeniden yazmaz. Kartta açıklama seçilir; gerekirse metin sonra genişler.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Risk açıklamaları**.

Demo yedekleme bulgusu **Kayıt eksik** açıklamasını kullanır: işlem izi veya kanıt tutulmuyordur. Görev ayrılığı bulgusu **Yetki boşluğu** kullanır: görev ayrılığı veya yetki tanımı eksiktir.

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
| Ad | Seçim kutusunda görünen kısa ad. |
| Metin | Hazır gerekçe. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı açıklama yeni bulguda seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Metin |
|---|---|---|
| yetki | Yetki boşluğu | Görev ayrılığı veya yetki tanımı eksik. |
| kayit | Kayıt eksik | İşlem izi veya kanıt tutulmuyor. |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç denetim → Risk açıklamaları** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Bulgu açıklaması değildir. Bulgunun kendi anlatısı karttadır.
- Öneri değildir. Öneri, ne yapılacağını söyler.
- Risk seviyesi değildir. Seviye, ağırlığı söyler.

Sıradaki: [Öneriler](./04-oneriler.md)
