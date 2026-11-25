# Masraf — yol haritası

**Tarih:** 24 Kasım 2026  
**Durum:** MSF-1’den MSF-7’ye kadar AbtAppServer abt alanında kuruldu. Onay gelen kutusu, ödeme penceresi, red nedeni ve masraf raporu 23 Kasım’da yerel arayüze eklendi. Ofisteki arayüz imajı bu ekranları taşımaz. Veri, form ve menü abt alanındadır.  
**Hedef:** Kişinin masraf talebi ve kalem kalem onayı. Tutarlar kalemlerden gelir. Belge kaleme yüklenir.

Masraf, Operasyon Çekirdeği iş kaydı değildir. İş kaydı tek durum taşır. Burada masrafın kendi kaydı ve kalem kayıtları vardır. Masrafın kendisi ya da kalemlerden bir kısmı onaylanır veya reddedilir. Yeni motor yazılmaz. Dataset, ilişki, dosya alanı, kişi, adlandırılmış sorgu ve form yerinde kullanılır.

Bir dilim bitmeden sonrakine geçilmez. Kurulum betiği ancak o dilimin şeması yazıldıktan ve kullanıcı çalıştırmayı istedikten sonra AbtAppServer’a gider.

## Kilitli kararlar

1. İki kayıt vardır. Masraf, kişinin bir seferde verdiği taleptir. Kalem, tek harcamadır.
2. Karar kalemdedir. Onay, red ve tutar düşürme kalemde durur. Tutar düşürülmüş kalem onaylıdır. Onaylanan tutarı, talep tutarının altındadır. Reddedilen kalemin onaylanan tutarı sıfırdır.
3. Masrafın durumu kalemlerden türer. Bekleyen kalem varken masraf onayda kalır. Karışık sonuç kısmen onaylandı olur. Hepsi onaysa onaylandı, hepsi redse reddedilir.
4. Masrafı reddetmek, bekleyen bütün kalemleri reddeder. Açık masrafın bekleyen kalemleri, kutulardaki tutarla sırayla onaylanır. Masraflar arası toplu onay yoktur.
5. Talep tutarı, kalemlerin KDV dahil brütüdür. Onaylanan tutar, onaylı kalemlerin onaylanan brütüdür. Kişi matrah yazmaz.
6. KDV oranı listededir: yüzde 0, 1, 10 ve 20. Oran kaleme gömülmez. KDV’siz kalemde oran boştur. Matrah brüte eşittir.
7. Tutar düşürülünce KDV, fişteki tutarda kalmaz. Onaylanan brüt, aynı oranla yeniden hesaplanır.
8. İndirilecek KDV, masraf türünün bayrağıdır. Kanunen kabul edilmeyen gider aynı bayrağı kapalı tutar. Tevkifat, istisna kodu ve iade bu yol haritasında yoktur.
9. Masraf merkezi, giderin yükleneceği yerdir. Kişinin merkezi masrafın varsayılanıdır. Kalem bu varsayılanı ezer. Bir fiş iki merkeze bölünmez. İki kalem açılır.
10. Gider hesabı masraf türündedir. Merkez hesabı belirlemez. Hesap planı ayrı bir dataset değildir. Türde hesap kodu durur.
11. İlk onay tektir. Kalemi kişinin yöneticisi onaylar. Yönetici boşsa karar `Yonetim` grubuna düşer. Merkez sahibinin ikinci onayı bu sürümde yoktur. Sahip alanı merkez kaydında durur, akış onu okumaz.
12. Belge kaleme yüklenir. Bir kalemde birden fazla dosya durur. JPEG, PNG, WEBP ve PDF kabul edilir. HEIC kabul edilmez. Aynı dosya birkaç kaleme bağlanmaz.
13. Belge zorunluluğu türdedir. Tür belge isterse kalem belgesiz onaya gitmez. Eşik doluysa yalnız o brütün üstü belge ister. İkisi de boşsa belge serbesttir.
14. Taslakta dosya eklenir ve silinir. Onaya gidince dosya kalır. Kalem reddedilse de dosya durur.
15. Onaydayken kişi kalemi değiştirmez. Red o kalem için kesindir. Düzeltme yeni masrafta yeni kalemdir. Düzeltmeye gönderme bu sürümde yoktur.
16. Para birimi TRY’dir. Ödeme biçimi masraftadır: cepten, şirket kartı, avans mahsubu. Geri ödeme ve kart ekstresi onayın parçası değildir.
17. Fiş okuma, kilometre hesabı, gündelik tarifesi ve muhasebe fişi bu yol haritasında yoktur.

## Durumlar

| Kayıt | Durum | Anlamı |
|---|---|---|
| Masraf | Taslak | Kişi dolduruyor |
| Masraf | Onayda | Gönderildi, en az bir kalem karar bekliyor |
| Masraf | Kısmen onaylandı | Onaylı ve reddedilmiş kalem bir arada. Bekleyen kalem yok |
| Masraf | Onaylandı | Bütün kalemler onaylı |
| Masraf | Reddedildi | Bütün kalemler reddedildi, ya da masraf bekleyenleriyle birlikte reddedildi |
| Kalem | Taslak | Masraf henüz gönderilmedi |
| Kalem | Bekliyor | Onay kararı yok |
| Kalem | Onaylandı | Onaylanan tutar yazıldı. Talep tutarına eşit olabilir, altında olabilir |
| Kalem | Reddedildi | Onaylanan tutar sıfır |

## Tutarlar

Kalemde kişi talep brütünü ve oranı yazar. Sistem matrahı ve KDV’yi üretir. Onaylanan brüt, karar anında yazılır. Onaylanan matrah ve KDV aynı orandan gelir.

| Masraf alanı | Kaynak |
|---|---|
| Talep tutarı | Kalemlerin talep brütleri |
| Onaylanan tutar | Onaylı kalemlerin onaylanan brütleri |
| Reddedilen tutar | Reddedilen kalemlerin talep brütleri |

Bu üç alan elle düzeltilmez. Kalem yazılınca, değişince veya silinince masraf satırı yeniden hesaplanır.

## Dilimler

### MSF-1 — Sözlükler

KDV oranları, masraf türleri ve masraf merkezleri. KDV’nin dört satırı tohumdur. Tür ve merkez boş açılır. Şirket onları kendi koduyla doldurur.

Şema ve kurulum betiği bu dilimdedir. 23 Kasım 2026’da abt alanına kuruldu. Kategori `Masraf`. Dört KDV satırı yazıldı.

### MSF-2 — Masraf ve kalem

Masraf: numara, kişi, yönetici, tarih aralığı, açıklama, ödeme biçimi, varsayılan masraf merkezi, durum, üç tutar alanı. Kalem: masraf bağı, tarih, satıcı, açıklama, tür, merkez, talep brütü, KDV oranı, matrah, KDV, onaylanan tutarlar, durum, red nedeni, belgeler.

Üç tutar alanı ve kalemdeki matrah ile KDV şemada durur. Değerleri MSF-3 yazar. Kişi bu alanları doldurmaz.

Belge alanı çokludur. Bir kalemde en çok on dosya, dosya başına 5 MB. Uzantı JPEG, PNG, WEBP ve PDF’dir. Numara `MSF-0001` biçimindedir. 23 Kasım 2026’da abt alanına kuruldu.

### MSF-3 — Tutar hesabı

Kalem yazılınca, değişince veya silinince iki aksiyon çalışır. İkisi de kalem dataset’indedir. Kişi matrah, KDV ve üç toplamı yazmaz.

Matrah, brütün `(1 + oran / 100)` değerine bölünmesi ve iki kuruşa yuvarlanmasıdır. KDV, brüt ile matrahın farkıdır. Oran boşsa matrah brüte eşittir ve KDV sıfırdır. Onaylanan brüt doluysa aynı oran onaylanan matrah ve KDV’yi üretir. Onaylanan brüt boşsa bu iki alan yazılmaz.

Talep tutarı bütün kalemlerin brütüdür. Onaylanan tutar, durumu onaylı olan kalemlerin onaylanan brütüdür. Reddedilen tutar, durumu reddedilmiş kalemlerin talep brütüdür. Kalemi kalmayan masrafın üç tutarı sıfırlanır.

23 Kasım 2026’da abt alanına kuruldu. Deneme kaydı silindi. 118 TL ve yüzde 20 için matrah 98,33 ve KDV 19,67 oldu. Onaylanan 60 TL için matrah 50 ve KDV 10 oldu.

### MSF-4 — Belge kuralı

Taslak kayıt belge sormaz. Onaya gönderme `gonder` aksiyonudur. Aksiyon, masrafın taslak kalemlerine bakar.

Tür belge istiyorsa dosyasız kalem bekliyor olmaz. Eşik doluysa ve talep brütü eşiğe eşit ya da büyükse dosyasız kalem bekliyor olmaz. Eşiğin altı belgesiz gidebilir. Dosyası olan kalem gider. Kurala takılan kalem taslakta kalır. Aksiyon o satırı başarısız sayar. Geçen kalem bekliyor olur.

Masrafın durumu kalemler değiştikçe yeniden yazılır. Bekleyen kalem oluşunca masraf onayda olur. Bu yazım MSF-5 ile gelmiştir.

23 Kasım 2026’da abt alanına kuruldu. Zorunlu tür ve eşiğin üstü belgesiz durdu. Eşiğin altı bekliyor oldu. Deneme kayıtları silindi.

### MSF-5 — Onay

Karar üç aksiyondur. `onayla` bekleyen kalemi onaylar. Tutar boşsa talep brütü yazılır. Doluysa sıfırdan büyük ve talep brütünün altında ya da ona eşit olur. Altındaki tutar onaydır, red değildir. `reddet` bekleyen kalemi reddeder ve onaylanan tutarı sıfıra yazar. `masrafiReddet` bekleyen kalemlerin hepsini reddeder. Taslak kaleme dokunmaz. Bekleyen kalemleri tek yazımda onaylayan bir aksiyon yoktur. Onay ekranı, açık masrafın kutularındaki tutarla `onayla` çağrısını sırayla yapar.

Kararı masraftaki yönetici verir. Yönetici boşsa `Yonetim` grubu verir. Gruplar virgülle ayrılmış metindir. Başkası kalemi değiştiremez. Merkez sahibi bu kararda yoktur.

Masrafın durumu her kalem yazımında yeniden kurulur. Bekleyen kalem varsa onayda. Taslak kalem duruyorsa ve bekleyen yoksa taslak. Hepsi onaylıysa onaylandı. Hepsi reddedildiyse reddedildi. Onaylı ile reddedilmiş bir arada ve bekleyen yoksa kısmen onaylandı.

23 Kasım 2026’da abt alanına kuruldu. Yanlış kişi, sıfır tutar ve talep brütünün üstü kaleme yazılmadı. 118 TL ve yüzde 20, 60 TL’ye düşürüldü. Matrah 50, KDV 10 oldu. Bekleyen kalem dururken masraf onayda kaldı. Son bekleyen de reddedilince kısmen onaylandı. Yönetici boşken yalnız `Yonetim` grubu onayladı. Masrafın reddi bekleyenleri reddetti, taslak kalemi bıraktı ve masraf taslağa döndü. Deneme kayıtları silindi.

### MSF-6 — Form ve menü

Kişi kendi taslağını ve kalemlerini açar. Yönetici bekleyen kalemleri görür. Sözlük formları tür, merkez ve KDV içindir. Yan menü bu listeleri taşır.

Masraflarım oturumdaki kişiye kapanır. Kalemin kişisi, masraf yazılınca kaleme kopyalanır. Taslak olmayan kalem bu formdan değişmez. Tanımlamalar çalışan menüsünde yoktur. Kalemlerim menüden kalktı. Form durur. Adresi bilen açar. Bekleyen onaylar ve Ödenecekler ayrı gelen kutularıdır.

23 Kasım 2026’da abt alanına kuruldu. Menü AnkaraBT altında `Masraf` başlığıdır.

### MSF-7 — Geri ödeme

Ödeme, onay bittikten sonra ayrıca işlenir. Karar açıkken ödeme bekler. Cepten ve onaylı tutar ödenecek olur. Şirket kartı ödenmez. Avans mahsup edilir ve kasadan çıkmaz. Ayrı bir avans bakiyesi yoktur. Ödeyen `Yonetim`, `idari isler` veya `admins` grubundadır. Kişi kendi masrafını ödenmiş yapamaz.

Ödenmiş kayıt, hâlâ cepten ve ödenecek kaldığı sürece ödendi kalır. Yeni taslak kalem kararı açarsa ödeme durumu yeniden bekler.

23 Kasım 2026’da abt alanına kuruldu. 118 TL cepten, onaydan sonra ödenecek oldu. Grupsuz kişi ödeyemedi. İdari işler ödedi. Kalem yeniden yazılınca ödendi durdu. 80 TL şirket kartı gerekmez kaldı. 40 TL avans mahsup oldu ve ödenmedi. Deneme kayıtları silindi. Menüde `Ödenecekler` vardır.

### Form ve liste

MSF-6’daki formlar aynı gün genişledi. Şema ve menü abt alanındadır. Sekme, kalem penceresi, önizleme, chip ve tek satır seçimi Mng.Ui kodundadır. Ofis arayüzü 23 Kasım öğleden sonra kuruldu. Onay penceresi, ödeme penceresi, red nedeni ve rapor o imajda yoktur. Menü maddesi durduğu için ofiste Rapor 404 verir. Bu ekranlar yerel arayüzde açılır.

Masraf penceresi üç sekmedir. Masraf, kişinin doldurduğu taleptir. Kalemler, o masrafın satırlarıdır. Sonuç, durum, tutarlar ve ödemeyi salt okunur gösterir. Yeni masraf ilk kayıtta kapanır. Kalemler, kayıt açıldıktan sonra Kalemler sekmesinde eklenir.

Kalem penceresi üç gruptur: Harcama, Belge, Hesap. Açıklama düz metindir, zengin metin değildir. Talep tutarı, matrah ve KDV’nin yanında kısa açıklama durur. Kişi matrah ve KDV yazmaz. Oran seçilince ikisi önizlenir. 118 TL ve yüzde 20, kayıt edilmeden 98,33 ve 19,67 gösterir. Kayıt yine sunucunun hesabını yazar.

Kalem tablosunda dosya chip olarak durur. En çok iki ad görünür, fazlası `+N` olur ve kalemi açar. Chip düzenleyiciyi açmaz. Resim ve PDF aynı önizlemede açılır. Dosya yoksa çizgi durur.

Masraflarım listesinde durum ve ödeme durumu chip’tir. Satırın kendisi boyanmaz. Tutarlar düz metin kalır. Numara salt okunur açar. Düzenle yalnız taslak satırda vardır. Kalem ikonu da yalnız taslaktadır. Tek kutu bir satır seçer. Satır seçilmeden Onaya gönder ve Masrafı reddet kapalıdır. Gönder yalnız taslakta, reddet yalnız onayda açılır. Toplu gönderim yoktur. Denemede iki düğmeye de basılmadı, kayıt yazılmadı.

Tohum MSF-0015, MSF-0016 ve MSF-0017 idi. Yönetici `smeral` idi. Sonraki kullanım bu satırların durumunu değiştirdi. Güncel tutar rapordan okunur.

## Bekleyen onaylar

Liste masraf listesidir. Satır kişi, numara, açıklama, bekleyen kalem sayısı ve talep tutarını gösterir. Yalnız durumu onayda olan masraflar gelir. Kutu ve kalem ikonu yoktur. Numara onay penceresini açar.

Pencere, masrafın başlığını ve bekleyen kalemleri gösterir. Belge chip’tir. Tıklanınca önizleme açılır. Her kalemde Onayla ve Reddet vardır. Reddet gerekçe ister. Tümünü onayla, kutulardaki tutarların toplamını sorar ve kalemleri sırayla onaylar. Boş, sıfır veya talebin üstü kabul edilmez. Varsayılan tutar talep brütüdür. Tümünü reddet tek gerekçe ister ve `masrafiReddet` çağırır. Kararı bitmiş kalemler kapalı bölümde durur. Son kalemden sonra pencere kapanır. Masraflar arası toplu karar yoktur.

Liste, yöneticisi oturumdaki kişi olan masrafları gösterir. Yönetici boşsa ve oturum `Yonetim` grubundaysa satır yine gelir. `bekleyenAdet` masrafın alanıdır. Toplam hesabı onu yazar.

## Ödenecekler

Liste yalnız `odemeDurumu` ödenecek olan masrafları gösterir. Bunlar cepten ve onaylı tutarı olan kayıtlardır. Şirket kartı ve avans bu listede durmaz. Kutu ve kalem ikonu yoktur. Öde düğmesi listede yoktur. Numara ödeme penceresini açar.

Pencere salt okunurdur. Yalnız onaylı kalemler görünür. Belge chip’tir ve önizleme ödeme penceresinin üstünde açılır. Ödeme tarihi bugüne yazılır. Öde, tutarı sorar. Kişi kendi masrafında Öde görmez. Ödeyen `Yonetim`, `idari isler` veya `admins` grubundadır. Ödeme bitince satır listeden düşer.

## Red nedeni

Gerekçe kalemdedir. Masrafın ayrı bir red metni yoktur. Tümü aynı cümleyle reddedilince cümle bekleyen her kaleme yazılır. Kalemler ayrı ayrı reddedilirse cümleler ayrışır.

Kişi bunu Masraflarım’da, numaraya tıklayınca okur. Kalemler tablosunda Red nedeni sütunu vardır. Yalnız reddedilen satırda metin görünür. Kalem kilitli açılır ve Hesap grubunda cümle tam durur. Reddedilen kalemlerin gerekçesi aynıysa Sonuç sekmesinde bir kez daha durur. Gerekçeler farklıysa Sonuç’ta tek satır yoktur.

## Rapor

Adres `/apps/masraf/rapor`. Menüde Rapor, Ödenecekler ile Tanımlamalar arasındadır. Sayfayı `Yonetim`, `idari isler` ve `admins` görür. Kişi kendi masrafını Masraflarım’dan okur.

Satır kalemdir. İki okuma vardır. Harcama, fiş tarihine bakar ve varsayılan bu aydır. Onaylı ve reddedilen kalemler tabloda durur. Kart ve avans buradadır. Kasa, ödeme tarihine bakar. Yalnız cepten ödenmiş masrafların kalemleri gelir. Kart kasadan çıkmaz. Avans mahsuptur.

Üstte tarih, kişi, merkez, tür ve ödeme filtresi vardır. Merkez, kalemde doluysa odur. Boşsa masrafın merkezidir. Grup tektir: kişi, merkez, tür veya ay. Numara masrafı kilitli açar.

Özet beş sayıdır: onaylanan, matrah, KDV, indirilecek KDV, reddedilen. İndirilecek KDV, türde KDV indirilir ise onaylı KDV’dir. Onaylanan yeşil, indirilecek KDV mavi, reddedilen kırmızı yazılır.

Listede ödeme tipi ve ödeme durumu chip’tir. Cepten mavi, şirket kartı açık mavi, avans mordur. Ödendi yeşil, ödenecek sarı, mahsup mavi, gerekmez gri çerçevedir. Durum sütunu numaranın yanındadır. Onaylandı yeşil, reddedildi kırmızı, kısmen onaylandı sarıdır. Reddedilen kalem de listede durur. Onaylanan tutarı sıfırdır. Satırın kendisi boyanmaz. Excel bu sürümde yoktur.

## Bu sürümde olmayanlar

- Operasyon Çekirdeği çalışma alanı ve tek durumlu iş kaydı
- Masraflar arası toplu onay ve toplu ödeme
- Düzeltmeye gönderme
- Masraf merkezi sahibinin onayı
- Bir belgenin birkaç kaleme bağlanması
- HEIC
- Tevkifat, istisna, KDV iadesi
- Döviz
- Fişten tutar okuma
- Muhasebe fişi ve kart ekstresi
- Ayrı avans bakiyesi
