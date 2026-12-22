# Risk faaliyetleri ne işe yarar

**Faaliyet**, riskin bağlı olduğu iş koludur. Satın alma, yedekleme ve erişim yönetimi tohum olarak durur. **Ek değerlendirme** açıksa risk kartında ana puanın yanında ek satır durur.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Faaliyetler**.

Tedarikçi riski **Satın alma** faaliyetindedir. Ek değerlendirme kapalıdır. Geri yükleme riski **Yedekleme** faaliyetindedir. Bu satırda ek değerlendirme açıktır; kartta ek puan satırı görünür. Ek satır ana skora girmez. Ana skor yine en yüksek etki çarpı sıklıktır.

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
| Ad | Risk kartında görünen faaliyet adı. |
| Ek değerlendirme | Ek puan satırını açar veya kapatır. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı faaliyet yeni riskte seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Ek değerlendirme |
|---|---|---|
| satin_alma | Satın alma | Kapalı |
| yedekleme | Yedekleme | Açık |
| erisim | Erişim yönetimi | Kapalı |

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Faaliyetler** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Süreç kaydı değildir. Süreç, iç kontrol tarafındaki iş kaydıdır. Adlar benzeyebilir.
- Risk kaydı değildir. Faaliyet, risk kartındaki seçimdir.
- Kontrol sıklığı değildir.

Sıradaki: [Etki sınıfları](./03-etki-siniflari.md)
