# İç kontrol konuları ne işe yarar

**Konu**, iç kontrol bulgusunun hangi iş ailesine girdiğini söyler. Erişim, süreç, uyum ve operasyon tohum olarak durur.

Menü: **GRC → Tanımlamalar**. Solda **İç kontrol → Konular**.

Bulgu kartında konu seçilir. Kapanmamış hesap **Erişim** konusundadır. Onaysız sipariş **Süreç** konusundadır. Konu, birim adı değildir. Satın alma birimi süreç konusunda da uyum konusunda da bulgu açabilir.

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
| erisim | Erişim | 1 |
| surec | Süreç | 2 |
| uyum | Uyum | 3 |
| operasyon | Operasyon | 4 |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç kontrol → Konular** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Süreç kaydı değildir. Süreç, Satın alma gibi iş kaydıdır.
- İç denetim bulgu grubu değildir. Denetimde Operasyon, BT, Uyum, Finans ayrı listedir.
- Risk tipi değildir. Tip, risk kütüğündedir.

Sıradaki: [Bulgu durumları](./03-bulgu-durumlari.md)
