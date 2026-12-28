# İç denetim bildirim ayarları ne işe yarar

**Bildirim ayarları**, iç denetim aksiyonunun hatırlatma takvimidir. Tek satırdır. İç kontrol satırından ayrıdır. Birindeki günü değiştirmek diğerini değiştirmez.

Menü: **GRC → Tanımlamalar**. Solda **İç denetim → Bildirim ayarları**.

Tohum, iç kontrol ile aynıdır: 7 gün, 1 gün, hedef günü, gecikmenin ertesi günü, sonra haftalık.

## Liste

Tek satır durur. Satırı açıp günleri düzeltin. İkinci satır açılmaz.

## Alanlar

| Alan | Ne işe yarar |
|---|---|
| Tekil | `varsayilan` kalır. |
| İlk yaklaşan gün | Hedefe kaç gün kala ilk uyarı. Tohum 7. |
| İkinci yaklaşan gün | İkinci uyarı. Tohum 1. |
| Hedef günü bildir | Hedef günün kendisinde uyarı. |
| Gecikmede ertesi gün | Hedef geçince ertesi gün uyarı. |
| Gecikmede haftalık | Gecikme sürdükçe haftada bir uyarı. |
| Yönetici grupları | Manager kullanıcılarına ek olarak gecikme günü ve kapanış yedeğinde yönetici sayılacak Keeper grupları. İç kontrol satırından ayrıdır. |

## Örnekte ne görürsünüz?

Yedekleme bulgusundaki “Son yedek kaydını denetçiye ilet” aksiyonu hedefi dört gün geçmiştir. Haftalık anahtar açıksa gecikme uyarısı sürer.

## Adımlar

1. **İç denetim → Bildirim ayarları** sekmesini açın.
2. Duran satırı açın.
3. Günleri, anahtarları ve yönetici gruplarını düzeltip kaydedin.

## Ne değildir?

- İç kontrol hatırlatması değildir.
- Aylık denetim raporu değildir.
- Aksiyon kartı değildir.

Sıradaki: [Risk tipleri](../risk/01-tipler.md)
