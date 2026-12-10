# Online imza — son durum

Zimmet teslim tutanağı telefonda imzalanır. İzin belgesi henüz imzalanmaz.

## Son Çalışılan Konu

İzin veya zimmet kaydından üretilen belgenin, masaüstündeki **İmzala** düğmesiyle açılan QR üzerinden telefonda imzalanması. Nitelikli elektronik imza gerekmez.

## Tamamlanan İşler

- Adobe Acrobat Sign lisans katmanları ve alternatifler konuşuldu. Bu ihtiyaç için dış ürün seçilmedi.
- İhtiyaç daraltıldı: kişi için belge üret, kendi telefonundan imzalasın.
- QR senaryosu netleşti.
- Hukuki düzlem konuşuldu: Adobe Sign’ın standart çiz-imzala akışı ile aynı yer, basit elektronik imza.

## Karar

Dış imza ürünü yok. Adobe Sign, DocuSign ve DocuSeal kullanılmayacak. İmza, uygulamanın kendi sayfasında.

Akış:

1. Kayıttan belge üretilir. Jeton o kayda, kayıttaki kişiye ve o anki belgenin özetine bağlanır.
2. Masaüstünde **İmzala** bir modal açar. Modalda QR, kısa süre ve dört haneli kod durur. Süre dolunca veya yeniden basılınca eski jeton ölür.
3. Telefon kamerası QR’ı açar. Adres tek kullanımlıktır. PDKS’teki `gecis?n=` ile aynı türdedir. Uygulama kurulmaz. Sayfa Keycloak sormaz. PDKS cihaz anahtarı aranmaz. Kamera çoğu telefonda ayrı bir tarayıcı açtığı için anahtarsız ilk açılış şarttır.
4. Telefonda kişi adını ve belge özetini görür, dört haneli kodu girer, parmağıyla imzalar, gönderir. Jeton bu istekte biter.
5. Masaüstü modalı kapı panosundaki damga yoklaması gibi “imzalandı”yı görür. İsim, saat, imza görseli ve belge özeti kayda yazılır. İmza PDF’ye basılır.

Dört haneli kod, linki gören ama ekranın başında olmayan kişiyi keser. Ekran fotoğrafına karşı durmaz. Zimmette asıl kontrol, görevlinin kişinin önünde imzalamasıdır.

İmzalayan, masaüstünde oturan kullanıcı değildir. Jeton kayıttaki personele yazılır. İK veya depo ekranından basılan QR, o personelin belgesini açar.

Giriş farkı:

- **Zimmet.** Ekran depoda, imza personelin telefonunda. QR burada asıl kapıdır.
- **İzin.** Kişi çoğu zaman kendi bilgisayarındadır. Kendi ekranındaki QR sakat kalır. Aynı jeton iki kapıdan açılır: telefondaysa imza alanı doğrudan sayfadadır, masadaysa QR durur.

Her seferinde yeniden çizilen imza yeter. Profile kayıtlı imza görseli ilk sürümde yoktur.

Hukuk:

- Bu akış, Adobe Sign’ın standart elektronik imzasıyla aynı düzlemdedir. İkisi de basit elektronik imzadır.
- 5070 sayılı kanundaki güvenli elektronik imza ayrı düzlemdir. Lisanslı sağlayıcının nitelikli sertifikası gerekir. Adobe’un normal imza ekranı da o düzlemde değildir.
- Ağırlık çizilen şekilden gelmez. Şunlar sonradan gösterilir: kişi bu metni imzalamak istedi, metin o anda buydu, imza bu kişiye yazıldı, saat ve adres duruyor, kayıt ile PDF sonradan değişmedi.
- İzin formu ve zimmet teslim tutanağı iç işlemdir. Bu iki form için güvenli elektronik imza aranmaz.

İzin tarafında belge üretiminin yarısı duruyor. Yönetici onaylayınca `IZN_FORM` şablonundan form üretilip işe bağlanıyor. Şablon Document Intelligence’tadır. Eksik olan, bu belgenin imzalanmasıdır.

## Devam Eden İşler

İzin belgesinin imzası yok. Zimmet iadesi de yok.

## Sonraki Adımlar

1. İzin formunu aynı telefon kapısından imzalamak.
2. İade tutanağını teslim ile aynı iki imzaya bağlamak.

## Önemli Notlar

- PDKS kişi kaydı ayrı iştir. Onun durumu `docs/ankarabt/current_status.md` içindedir. Bu dosya onun yerine geçmez.
- Zimmet dikeyinin önceki kapanışı `docs/odak/zimmet/current_status.md` içindedir. Online imza oraya eklenmedi.
- Canlı yol tarayıcıdır. Ayrı mobil uygulama yoktur.

## Son Güncelleme

10 Aralık 2026, akşam. Zimmet tesliminde iki ayrı telefon imzası, imzalı PDF ve doğrulama düğmesi duruyor. İzin imzası bekliyor.

## Nerede Kalmıştık

Zimmet teslim tutanağı telefonda imzalanıyor. Teslim eden ve teslim alan ayrı kod açar. İzin belgesi aynı kapıya henüz bağlanmadı.
