# İç kontrol bildirim ayarları ne işe yarar

**Bildirim ayarları**, iç kontrol aksiyonunun hatırlatma takvimidir. Tek satırdır. İkinci satır açılmaz. `tekil` değeri `varsayilan` kalır.

Menü: **GRC → Tanımlamalar**. Solda **İç kontrol → Bildirim ayarları**.

Hatırlatma, hedef tarihe göre gider. Demo tohum şöyledir: ilk uyarı 7 gün kala, ikinci uyarı 1 gün kala, hedef günü ayrıca, gecikmenin ertesi günü ve sonra her hafta.

## Liste

Listede tek satır durur. Arama kapalıdır. Satırı açınca asıl alanlar gelir. **Yeni Kayıt** ikinci satır üretmeye çalışırsa tekil kuralı kaydı durdurur. Günleri değiştirmek için duran satırı açın.

## Alanlar

| Alan | Ne işe yarar |
|---|---|
| Tekil | Satırın anahtarı. `varsayilan` kalır. Kayıttan sonra değişmez. |
| İlk yaklaşan gün | Hedefe kaç gün kala ilk uyarı. Tohum 7. |
| İkinci yaklaşan gün | İkinci uyarı. Tohum 1. İlk günden küçük olmalıdır. |
| Hedef günü bildir | Açıksa hedef günün kendisinde de uyarı gider. |
| Gecikmede ertesi gün | Açıksa hedef geçince ertesi gün uyarı gider. |
| Gecikmede haftalık | Açıksa gecikme sürdükçe haftada bir uyarı gider. |
| Yönetici grupları | Manager kullanıcılarına ek olarak gecikme günü ve kapanış yedeğinde yönetici sayılacak Keeper grupları. |

Kapalı anahtar o uyarıyı keser. Gün sayısı durur; iş o günü okumaz.

## Örnekte ne görürsünüz?

| Alan | Tohum |
|---|---|
| Tekil | varsayilan |
| İlk yaklaşan gün | 7 |
| İkinci yaklaşan gün | 1 |
| Hedef günü | Açık |
| Gecikmede ertesi gün | Açık |
| Gecikmede haftalık | Açık |

Sipariş bulgusundaki geciken aksiyon, hedefi üç gün geçmiş demoda durur. Haftalık anahtar açıksa gecikme uyarısı sürer.

## Adımlar

1. **İç kontrol → Bildirim ayarları** sekmesini açın.
2. Duran satırı açın.
3. Günleri kurum ritmine göre düzeltin. 7 ve 1 çoğu ekip için yeter.
4. Kullanılmayan uyarıyı anahtardan kapatın.
5. Gecikme ve kapanış yedeği için yönetici gruplarını seçin.
6. Kaydedin. Yeni satır açmayın.

## Ne değildir?

- İç denetim hatırlatması değildir. Denetimin kendi tek satırı vardır.
- Risk hatırlatması değildir. Risk de ayrı satır tutar.
- Bildirim şablonu değildir. Metin bu formda yazılmaz.
- Aksiyon kartı değildir. Tarih, aksiyonun hedef günüdür.

Sıradaki: [Denetimler](../id/01-denetimler.md)
