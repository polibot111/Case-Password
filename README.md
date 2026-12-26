# Case-Password

[Türkçe](#tr) · [English](#en) · [Español](#es) · [简体中文](#zh-cn) · [Kurulum](#kurulum)

<a name="tr"></a>

## Hangi sorunu çözüyor?

Bir yapay zekâ ajanı SSH bağlantısı açarken sunucu parola istediğinde, parolayı bulup girmek için klavye başına dönmen gerekebilir. Case-Password ile parolayı bir kez Windows bilgisayarına kaydedersin. Sonraki sefer parolayı sohbete yazmadan ajana kayıt adını verebilirsin.

Örneğin parolayı `ssh-91` adıyla kaydet. Masaüstü uygulaması kapalıyken bile sen veya yetkili bir ajan PowerShell'de `case-password ssh-91` komutunu çalıştırabilir. Komut parolayı terminalde göstermeden Windows panosuna kopyalar. Ardından parolayı ilgili alana sen yapıştırabilirsin. Ajanın yapıştırma izni varsa bu adımı da o üstlenebilir.

Kayıt adları, notlar ve değerler diskte SOPS ve age ile şifrelenir. Kopyalanan değeri panoya erişebilen uygulamalar okuyabilir.

<a name="en"></a>

## What problem does it solve?

When an AI agent starts an SSH connection and the server asks for a password, you may have to return to your keyboard to find and enter it. With Case-Password, you save the password once on your Windows PC. Next time, you can give the agent the entry name without typing the password into chat.

For example, save the password as `ssh-91`. Even with the desktop app closed, you or an authorized agent can run `case-password ssh-91` in PowerShell. The command copies the password to the Windows clipboard without printing it in the terminal. You can then paste it into the password field, or let the agent do so if it has permission.

SOPS and age encrypt entry names, notes, and values on disk. Apps with clipboard access can read the copied value.

<a name="es"></a>

## ¿Qué problema resuelve?

Si un agente de IA inicia una conexión SSH y el servidor pide una contraseña, es posible que tengas que volver al teclado para buscarla e introducirla. Con Case-Password, la guardas una sola vez en tu equipo Windows. La próxima vez puedes indicarle al agente el nombre de la entrada sin escribir la contraseña en el chat.

Por ejemplo, guarda la contraseña con el nombre `ssh-91`. Puedes ejecutar `case-password ssh-91` en PowerShell o pedirle a un agente autorizado que lo haga, incluso con la aplicación de escritorio cerrada. El comando copia la contraseña al portapapeles de Windows sin mostrarla en la terminal. Después, puedes pegarla en el campo de contraseña o dejar que el agente lo haga si tiene permiso.

SOPS y age cifran los nombres, las notas y los valores de las entradas en el disco. Las aplicaciones con acceso al portapapeles pueden leer el valor copiado.

<a name="zh-cn"></a>

## 它解决了什么问题？

AI 智能体发起 SSH 连接时，如果服务器要求输入密码，你可能得回到电脑前查找并输入密码。使用 Case-Password，你只需在 Windows 电脑上保存一次密码。下次只要告诉智能体对应的条目名称，就不用在聊天中输入密码了。

例如，将密码保存为 `ssh-91`。即使桌面应用已关闭，你或获得授权的智能体也可以在 PowerShell 中运行 `case-password ssh-91`。该命令会将密码复制到 Windows 剪贴板，终端不会显示密码。接下来，需要由你或有粘贴权限的智能体将密码粘贴到密码输入框中。

Case-Password 使用 SOPS 和 age 对磁盘上的条目名称、备注和值进行加密。有权访问剪贴板的应用可以读取已复制的内容。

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
