# Case-Password

Windows için yerel şifre kasası. Kayıtları masaüstünden yönetebilir, uygulama kapalıyken de PowerShell üzerinden bir değeri panoya kopyalayabilirsin. Kayıt adları, notlar ve değerler SOPS ve age ile şifrelenir.

## Kurulum

1. [Son sürümü aç](https://github.com/polibot111/Case-Password/releases/latest) ve `Case-Password-Kur.exe` dosyasını indir.
2. Kurulumu çalıştır. Windows x64 için gereken çalışma ortamı pakete dahildir.
3. Masaüstündeki **Case-Password** kısayolunu açıp **İlk kaydı ekle** düğmesine bas.

## PowerShell

Kurulumdan sonra yeni bir terminal aç. Aşağıdaki örneklerde kayıt adı `ssh-91`.

| Komut | İşlev |
| --- | --- |
| `case-password` | Masaüstü uygulamasını açar. |
| `case-password liste` | Kayıt adlarını ve notları listeler. |
| `case-password ara sunucu` | Ad ve notlarda arama yapar. |
| `case-password ssh-91` | Tam adı eşleşen değeri panoya kopyalar. |
| `case-password dosyalar` | Veri ve anahtar dosyalarının konumunu gösterir. |

## Yedekleme ve gizlilik

**Kasa dosyasını göster** ile `case-password.sops.json` dosyasını, **Anahtarı göster** ile `case-password.agekey` dosyasını bulabilirsin. İkisini ayrı ve güvenli yerlerde yedekle. Başka bir bilgisayarda **Yedekten geri yükle** ile önce JSON dosyasını, istendiğinde ona ait özel anahtarı seç.

Uygulama ana parola sormaz. Aynı Windows hesabında her iki dosyaya erişebilen bir program kayıtları açabilir. Panoyu okuyabilen uygulamalar kopyalanan değeri görebilir. Notlar aramada ve listede göründüğü için gizli bilgileri değer alanına yaz.

## Kaynaktan derleme

Windows x64 üzerinde PowerShell 7, .NET 10 SDK ve Windows'un .NET Framework derleyicisi gerekir. `sops.exe` (3.13.3) ve `age-keygen.exe` (1.3.1) komutlarının PATH üzerinden bulunabildiğinden emin ol.

```powershell
.\Build.ps1
```

Betik araçların dosya özetlerini doğrular, testleri çalıştırır ve kurulum paketini depo dizininin yanındaki yeni bir `build-…` klasörüne yazar.

[Kullanım kılavuzu](Kullanim.txt) · [SOPS](https://github.com/getsops/sops/tree/v3.13.3) · [age](https://github.com/FiloSottile/age/tree/v1.3.1)
