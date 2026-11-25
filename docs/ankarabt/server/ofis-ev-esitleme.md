# Ofis verisini eve alma

AbtAppServer (`192.168.1.249`) üzerindeki AnkaraBT verisi, bu bilgisayardaki Docker Desktop kopyasına alınır. Evde ofis ağı ve Active Directory yoktur. Script ofisten yerel makineye kopyalar; ofisteki veriyi değiştirmez.

Tekrarlamak için ofis ağındayken proje kökünden:

```powershell
.\scripts\ankarabt\sync-office-to-local.ps1
```

`ank-mongo`, `ank-keycloak` ve Anket yığını bu işe dahil değildir. Yerel `mng_proline` ve `mng_odak` veritabanları ile `proline` realm'i de korunur.

## Ne kopyalanır

| Kaynak | Yerel hedef | Not |
|---|---|---|
| Mongo `mng_abt` | `mongo` konteyneri, aynı veritabanı | Önce yerel `mng_abt` silinir, ofis kopyası yazılır |
| `mngkeeper.domains` içindeki `abt` kaydı | Aynı koleksiyon | `proline` kaydı durur |
| MinIO bucket `mng-abt` | Yerel MinIO `mng-abt` | Ofiste olmayan dosyalar yerelden silinir |
| Keycloak realm `abt` kullanıcıları ve grupları | Yerel Keycloak `http://127.0.0.1:8080` | Kullanıcı kimlikleri ofisle aynı kalır |

## Evde giriş

Ofisteki AD kullanıcıları Keycloak'ta LDAP kullanıcısıdır. Evde `192.168.1.254` üzerindeki DC'ye ulaşılamaz, bu yüzden script bu kullanıcıları yerel hesaba çevirir. AD şifresi kopyalanmaz ve ofiste değiştirilmez.

Yerel Keycloak'ta realm `abt` için kullanıcı adı ofisteki gibidir (`abt_admin`, `smeral`, …). Şifre hepsi için `Admin123!` olur. Bu şifre yalnızca bu bilgisayardaki Keycloak'a yazılır.

Geliştirme arayüzü şu an ofis gateway'ine bakıyor (`Mng.Ui/.env`):

```text
ODAK_HOST=192.168.1.249
GATEWAY_URL=http://192.168.1.249:5040
```

Evde bu iki satır yerel yığına çevrilir ve `npm run dev` yeniden başlatılır:

```text
ODAK_HOST=127.0.0.1
GATEWAY_URL=https://localhost:5040
```

Giriş: `http://localhost:3000`, domain `abt`. Ofise dönünce `.env` tekrar `192.168.1.249` yapılır. Script `.env` dosyasını değiştirmez.

## Evde çalışmayanlar

- AD şifresiyle giriş. Yerel şifre kullanılır.
- Domain sayfasındaki dizin eşitlemesi ve zamanlanmış Directory Sync. İkisi de DC'ye gider, hata loglar ve yerel kaydı AD'den güncellemez.
- `https://app.ankarabt.com` ve `192.168.1.249`. Bunlar ofis sunucusudur.

Kişi, izin, belge ve dosya verisi Mongo ve MinIO kopyasındadır. Girişten sonra liste ve formlar yerel gateway üzerinden okunur.

Ofisten gelen lisans dosyası bu bilgisayarın lisans anahtarıyla açılamaz. Script, kopyadan sonra `abt` için yerel bir gerçek lisans üretir. Bu dosya ofise yazılmaz.

## Sınır

Bu kopya ofisin yerine geçmez. Evde yapılan veri değişiklikleri bir sonraki eşitlemede ofis kopyasıyla değişir. Evden ofise geri yazma yoktur.
