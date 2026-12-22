# Öneriler ne işe yarar

**Öneri**, denetim bulgusuna hazır düzeltme cümlesi verir. Aksiyon metninin yerine geçmez. Kartta öneri seçilir; asıl iş aksiyon satırında yürür.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Öneriler**.

Demo yedekleme bulgusu **Kural yaz** önerisini kullanır. Görev ayrılığı bulgusu **Eğitim ver** kullanır. Aksiyon satırı daha somuttur: “Geri yükleme denemesini takvime bağla.”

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
| Metin | Hazır öneri. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı öneri yeni bulguda seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Metin |
|---|---|---|
| kural | Kural yaz | Kontrol kuralını sisteme yazın ve izleyin. |
| egitim | Eğitim ver | İlgili birime kısa uygulama eğitimi verin. |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **İç denetim → Öneriler** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Aksiyon kaydı değildir. Aksiyonun sorumlusu, hedef tarihi ve kanıtı vardır.
- Risk cevabı değildir. Kabul, azalt, devret, kaçın risk kütüğündedir.
- Eğitim kaydı değildir. Bu satır, öneri sözlüğüdür.

Sıradaki: [Bulgu grupları](./05-bulgu-gruplari.md)
