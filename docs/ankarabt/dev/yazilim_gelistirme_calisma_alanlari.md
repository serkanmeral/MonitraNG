# AnkaraBT yazılım geliştirme çalışma alanları

Kayıt tarihi: 11 Kasım 2026.

AbtAppServer üzerindeki `abt` alanında yazılım geliştirme paketi kurulu çalışma alanları. Tür `team`. Sprint kapalı, takvim ve Gantt açık. Pano adı boşsa veya `Pano` ise ad `Gorevler`.

`Yazılım geliştirme` çalışma alanı silindi. Paylaşılan durumlar duruyor.

## Kurulu

| Çalışma alanı | Klasör | Ön ek | Grup | Sprint | Takvim | Gantt | Panolar |
|---|---|---|---|---|---|---|---|
| HEY | Development / ÇŞB | HEY | Dev-ÇŞB | Kapalı | Açık | Açık | HEY-1, HEY-2 |
| CarbonIT | Products | CIT | Dev-CarbonIT | Kapalı | Açık | Açık | Gorevler, Colakoglu |
| TAS-DHMI | Development / DHMI | TDH | Dev-DHMI | Kapalı | Açık | Açık | Backend, Workspace, Mobil |
| TAS-TEI | Development / TEIAS | TTE | Dev-TEIAS | Kapalı | Açık | Açık | Backend, Workspace, Mobil |
| Caykur | Development / Caykur | CAY | Dev-Caykur | Kapalı | Açık | Açık | Gorevler |
| WebPortal | Development / PTT | PWP | Dev-PTT | Kapalı | Açık | Açık | Gorevler |
| ERP | Development / PTT | PTTERP | Dev-PTT | Kapalı | Açık | Açık | Gorevler |

İş numaraları `HEY-0001`, `CIT-0001`, `TDH-0001`, `TTE-0001`, `CAY-0001`, `PWP-0001`, `PTTERP-0001` biçimindedir. `TAS` ön eki Tasarım yardım masasında olduğu için DHMI `TDH`, TEIAS `TTE` oldu.

## 11 Kasım 2026 eklenenler

Kurulu. Yazılım geliştirme paketi 1.6.0, sprint kapalı, takvim ve Gantt açık. TEIAS ile başlayanlar Dev-TEIAS grubunu kullanır. Dev-TAKP, Dev-TAKP grubunu kullanır. Dev-ÇŞB bu alana yazılmaz.

| Çalışma alanı | Klasör | Ön ek | Anahtar | Grup | Sprint | Panolar |
|---|---|---|---|---|---|---|
| Dev-TAKP | Development / ÇŞB | TAKP | WS-0021 | Dev-TAKP | Kapalı | Gorevler |
| TEIAS-Yemekhane | Development / TEIAS | TYEM | WS-0023 | Dev-TEIAS | Kapalı | Gorevler |
| TEIAS-Turnike | Development / TEIAS | TTRN | WS-0024 | Dev-TEIAS | Kapalı | HikVision, MonitorNext |

İş numaraları `TAKP-0001`, `TYEM-0001`, `TTRN-0001` biçimindedir. `TTE` TAS-TEI’de durduğu için yemekhane ve turnike ayrı ön ek aldı. TEIAS-Taşınır (WS-0022, ön ek TASN) bu notta vardı; sunucuda karşılığı yok. Turnike panosundaki Turnike panosu kalkmış, HikVision ve MonitorNext duruyor.

## 12 Kasım 2026 sonrası

Yazılım geliştirme paketi 1.6.0. Sprint kapalı, takvim ve Gantt açık.

| Çalışma alanı | Klasör | Ön ek | Anahtar | Grup | Sprint | Panolar |
|---|---|---|---|---|---|---|
| Su Altı | GSB | SUAS | WS-0027 | Dev-SUALTI | Kapalı | Gorevler |
| TEDAS | Development / TEIAS | TEDAS | WS-0028 | Dev-TEIAS | Kapalı | Gorevler |

İş numaraları `SUAS-0001` ve `TEDAS-0001` biçimindedir. Su Altı önce klasörsüz açıldı, sonra GSB klasörüne alındı.

## Gruplar ve yetki

Gruplar yereldir. Yonetim dizin grubudur. Dev-TAKP grubu kullanıcı tarafından açıldı ve Dev-TAKP çalışma alanına yazıldı.

| Grup | Çalışma alanları |
|---|---|
| Dev-ÇŞB | HEY |
| Dev-TAKP | Dev-TAKP |
| Dev-CarbonIT | CarbonIT |
| Dev-DHMI | TAS-DHMI |
| Dev-TEIAS | TAS-TEI, TEIAS-Yemekhane, TEIAS-Turnike, TEDAS |
| Dev-SUALTI | Su Altı |
| Dev-Caykur | Caykur |
| Dev-PTT | WebPortal, ERP |

| Liste | Gruplar |
|---|---|
| Görme | İlgili Dev grubu, Yonetim |
| Düzenleme | İlgili Dev grubu, Yonetim |
| Yönetim | Yonetim |
| Sahip | Yonetim |

Pano listelerine ayrı grup yazılmaz. Abt Calisan bu alanlara yazılmaz.

CarbonIT çalışma alanının yetkisi Dev-CarbonIT ve Yonetim üzerindedir. Eski CarbonIT grubu bu listede değildir.

Bu listeye girmeyenler: Monitra Yardım, IT Help Desk, Tasarım, PM ASYS, Personel Zimmet, Zimmet Depo ve Personel izin.
