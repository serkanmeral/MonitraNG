# Kontrol türleri ne işe yarar

**Kontrol türü**, bir kontrolün işe ne zaman değdiğini söyler. Önleyici iş olmadan durdurur. Tespit edici olduktan sonra yakalar. Düzeltici bozulanı geri getirir.

Menü: **GRC → Tanımlamalar**. Solda **Çekirdek → Kontrol türleri**.

Kontrol kartında tür zorunlu seçimdir. Satın alma sürecindeki **Tedarikçi seçimi** önleyicidir. **Sipariş onayı** tespit edicidir. Yedeklemedeki **Geri yükleme denemesi** düzelticidir. Tür, kontrolün adını değiştirmez; rapor ve süzgeç bu ada bakar.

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

Kapalı tür yeni kontrolde görünmez. Eski kontrol kartında durmaya devam eder.

## Örnekte ne görürsünüz?

Kurulum üç satırla açılır.

| Kod | Ad | Sıra | Durum |
|---|---|---|---|
| onleyici | Önleyici | 1 | Açık |
| tespit | Tespit edici | 2 | Açık |
| duzeltici | Düzeltici | 3 | Açık |

Yeni bir tür, örneğin “Telafi edici”, ancak kurum gerçekten ayrı bir sınıf kullanıyorsa eklenir. Üç satır çoğu kontrol için yeter.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Çekirdek → Kontrol türleri** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Kontrol kaydı değildir. Kontrol, süreç kartına bağlı iş kuralıdır.
- Risk seviyesi değildir. Seviye, iç kontrol ve iç denetim bulgusundadır.
- Sıklık değildir. Sıklık, kontrolün ne kadar arayla işlediğini söyler.

Sıradaki: [Kontrol sıklıkları](./02-kontrol-sikliklari.md)
