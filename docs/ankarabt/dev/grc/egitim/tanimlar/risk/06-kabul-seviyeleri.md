# Kabul seviyeleri ne işe yarar

**Kabul seviyesi**, kalan riskin hangi eşiğe kadar onaysız taşınacağını söyler. Eşik sıra, matris seviyesinin sırası ile karşılaştırılır.

Menü: **GRC → Tanımlamalar**. Solda **Risk → Kabul seviyeleri**.

Cevap **Kabul** ise ve kalan skorun matris sırası, seçilen kabul satırının **Eşik sıra** değerinden büyükse kabul talebi açılır. Onay, risk sahibinin yöneticisine gider. Yönetici yoksa `GRC Risk` kuyruğuna düşer. `Yonetim` de onaylayabilir.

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
| Ad | Kartta görünen kabul adı. |
| Eşik sıra | Matris sırası ile karşılaştırılan sayı. |
| Sıra | Küçük sayı listede önce gelir. |
| Durum | Kapalı seviye yeni riskte seçilmez. |

## Örnekte ne görürsünüz?

| Kod | Ad | Eşik sıra | Sıra |
|---|---|---|---|
| kabul_edilebilir | Kabul edilebilir | 2 | 1 |
| izlenmeli | İzlenmeli | 3 | 2 |
| kabul_edilemez | Kabul edilemez | 1 | 3 |

Matris sırası şöyledir: Düşük 1, Orta 2, Yüksek 3, Kritik 4. Eşik 2, Orta ve altını onaysız kabul eder. Yüksek 3 olduğu için 2’yi aşar; kabul talebi açılır.

Demo geri yükleme riskinin cevabı Kabul, kabul seviyesi **Kabul edilebilir**, eşik 2’dir. Kalan skor bu eşiği aşıyorsa talep görünür.

## Adımlar

1. **GRC → Tanımlamalar** açın.
2. Soldan **Risk → Kabul seviyeleri** seçin.
3. Listedeki tohum satırları okuyun.
4. Gerekirse **Yeni Kayıt** deyin. Kodu bir kez yazın.
5. Adı, sırayı ve durumu doldurup kaydedin.
6. Kullanılmayan satırı silmek yerine **Kapalı** yapın.

## Ne değildir?

- Matris satırı değildir. Matris, puan aralığını tutar.
- Cevap listesi değildir. Cevap, kabul / azalt / devret / kaçın seçimidir.
- Onay kutusu değildir. Talep açılınca onay ayrı sayfadadır.

Sıradaki: [Matris](./07-matris.md)
