# Tanımlamalar ne işe yarar

**Tanımlamalar**, GRC kayıtlarının ortak sözlüğüdür. Bulgu, risk, kontrol ve KVKK envanteri bu listelerden seçim yapar. Sözlük satırı iş kaydı değildir. Satın alma siparişi, yedek kontrolü veya özlük faaliyeti burada açılmaz.

Menü: **GRC → Tanımlamalar**.

Bu set boyunca tek örnek vardır. Kurulum üç süreçle açılır: **Satın alma**, **Erişim yönetimi**, **Yedekleme**. İç kontrolde onaysız sipariş bulgusu, iç denetimde 2026 planı, risk kütüğünde tedarikçi seçimi, KVKK’da personel özlük işlemi durur. Tanımlama sayfaları bu kayıtlara ad, sıra ve kural verir.

Soldaki sekmeler beş gruptur. Gördüğünüz grup, üyesi olduğunuz GRC grubuna göredir. `Yonetim` hepsini görür.

| Grup | Ne tutar |
|---|---|
| Çekirdek | Kontrol türü ve sıklığı. Süreç ve kontrol kartı bunları okur. |
| İç kontrol | Risk seviyesi, konu, durum adları, hatırlatma günleri. |
| İç denetim | Denetim dönemi, risk açıklaması, öneri, bulgu grubu, durum ve hatırlatma. |
| Risk | Tip, faaliyet, etki sınıfı, olasılık, cevap, kabul eşiği, matris. |
| KVKK | Kişi grubu, veri kategorisi, amaç, hukuki sebep, alıcı, tedbir, aktarım dayanağı, taraf. |

## Ortak kural

Çoğu sözlük aynı iskeleti taşır: **Kod**, **Ad**, **Sıra**, **Durum**.

- Kod kayıt açıldıktan sonra değişmez. Sistem kodu okur.
- Ad düzeltilebilir. Ekranda görünen budur.
- Kapalı satır eski kayıtlarda durabilir. Yeni kayıtta seçilmez.
- Silme dar yetkidedir. Kullanılmayan satırı kapatmak yeter.

Durum kodları ayrıca kilitlidir. İç kontrol, iç denetim ve risk aksiyonunda **Açık**, **Kapanış talebi**, **Kapalı** kodları iş akışını yürütür. Adı “Beklemede” yapmak işi değiştirmez; kod aynı kalmalıdır.

Bildirim ayarları tek satırdır. İkinci satır açılmaz. `varsayilan` değeri kalır.

## Yardım düğmesi

Her sekmenin sağ üstünde **Yardım** vardır. Düğme, o sekmenin eğitim sayfasını pencerede açar. Aynı metin kütüphanede de durur: **Dökümanlar → MonitraNG → Eğitim → GRC → Tanımlamalar**.

Sayfaları sırayla okumak zorunda değilsiniz. Açık olan sekmenin yardımına bakmanız yeter. İlk kez geliyorsanız çekirdekten başlayın.

## Ne değildir?

- Süreç listesi değildir. Süreç kaydı İç kontrol menüsündedir.
- Bulgu kartı değildir. Durum adı burada durur; bulgunun kendisi kendi listesindedir.
- KVKK envanteri değildir. Envanter, bu sözlüklerden seçim yaparak yazılır.
- Side menü yöneticisi değildir. Tanımlamalar tek sayfadır; sekmeler soldadır.

Sıradaki: [Kontrol türleri](./cekirdek/01-kontrol-turleri.md)
