# Taraflar ne işe yarar

**Taraf**, veri sorumlusu veya veri işleyendir. Faaliyet ve aktarım bu kayda bağlanır. Sözlük satırından geniştir: ülke ve iletişim de durur.

Menü: **GRC → Tanımlamalar**. Solda **KVKK → Taraflar**.

Kod sistem üretir. Biçim `KVKT-0001` gibidir. Siz kod yazmazsınız. Ad, tür, ülke, iletişim ve durum yazılır. `GRC KVKK` yazar. `GRC Uyum` görür. Süreç sahibi envanterde taraf seçer.

## Liste

Listenin üstünde **Yeni Kayıt**, yenile ve dışa aktarma durur. Arama kod, ad, tür ve ülkede arar.

| Kolon | Ne işe yarar |
|---|---|
| Kod | Sistem numarası. |
| Ad | Kurumun görünen adı. |
| Tür | Sorumlu veya işleyen. |
| Ülke | Tarafın ülkesi. Yurt dışı aktarımda bakılır. |
| Durum | Aktif veya pasif. Pasif taraf yeni kayıtta seçilmez. |

## Alanlar

| Alan | Ne işe yarar |
|---|---|
| Kod | Kayıt açılınca kendiliğinden gelir. Sonra değişmez. |
| Ad | Örnek: `Demo bordro işleyen`. |
| Tür | **Sorumlu** verinin sahibidir. **İşleyen** sorumlu adına işler. |
| Ülke | Örnek: `Türkiye` veya `Almanya`. |
| İletişim | E-posta veya kısa ulaşım notu. |
| Durum | **Aktif** seçilir. **Pasif** yeni bağa kapanır. |

## Örnekte ne görürsünüz?

| Ad | Tür | Ülke | Durum |
|---|---|---|---|
| Ankara Bilgi Teknolojileri | Sorumlu | Türkiye | Aktif |
| Demo bordro işleyen | İşleyen | Türkiye | Aktif |
| Demo bulut işleyen | İşleyen | Almanya | Aktif |

Özlük faaliyetinde sorumlu Ankara Bilgi Teknolojileri, işleyen Demo bordro işleyendir. Tedarikçi taslağında bulut işleyen Almanya’dadır; envanterde yurt dışı aktarım açıktır.

## Adımlar

1. **KVKK → Taraflar** sekmesini açın.
2. Üç demo satırı okuyun.
3. Yeni işleyen için **Yeni Kayıt** deyin. Ad, tür, ülke ve iletişim yazın.
4. Artık kullanılmayan tarafı silmek yerine **Pasif** yapın.

## Ne değildir?

- Kişi grubu değildir.
- Alıcı grubu değildir. Alıcı, iş birimi veya tedarikçi gibi kümedir.
- Faaliyet kaydı değildir. Faaliyet, KVKK menüsündedir.
- Keeper kullanıcısı değildir. Taraf, kurum kaydıdır.

Bu set burada biter. Bütün sekmelerin haritası [Tanımlamalar ne işe yarar](../00-tanimlamalar.md) sayfasındadır.
