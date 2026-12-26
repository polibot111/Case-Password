using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasePassword;

public sealed class CasePasswordError(string msg) : Exception(msg);

/// Keep SOPS private to this vault. Never pass record values on the command line,
/// load project settings, persist clear JSON or forward arbitrary tool diagnostics.
internal static class Crypto
{
    static readonly UTF8Encoding Utf8 = new(false, true);
    static readonly string Bin = Path.Combine(AppContext.BaseDirectory, "Araclar");
    static readonly Regex PublicKey = new(@"\Aage1[a-z0-9]{58}\z", RegexOptions.CultureInvariant);
    const string NoRead = "Kasa açılamadı. JSON dosyasını ve eşleşen age anahtarını kontrol et.";
    internal static void NewKey(string file) =>
        Run("age-keygen.exe", ["-o",file], null, "", "Case-Password için yeni anahtar oluşturulamadı.");

    internal static string Recipient(string file)
    {
        if(!File.Exists(file)) throw new CasePasswordError("Kasa anahtarı bulunamadı. Yedekten geri yükleyebilirsin.");
        if(new FileInfo(file).Length is < 70 or > 4096)
            throw new CasePasswordError("Geçersiz age anahtar dosyası.");
        var recipient = Run("age-keygen.exe", ["-y",file], null, "", "Anahtar okunamadı. Doğru age anahtarını seç.").Trim();
        if(!PublicKey.IsMatch(recipient))
            throw new CasePasswordError("Tek bir age anahtarı içeren kasa anahtar dosyasını seç.");
        return recipient;
    }

    internal static string Encrypt(Contents data, string recipient)
    {
        string cipher=Run("sops.exe", ["encrypt","--input-type","json","--output-type","json",
                "--filename-override","case-password.sops.json","--age",recipient], null, JsonSerializer.Serialize(data),
                "Kayıt şifrelenemedi. Mevcut dosya korundu.");
        if(Envelope(cipher)!=recipient) throw new CasePasswordError("Şifreleme anahtarı doğrulanamadı.");
        return cipher;
    }

    // Only accept the single-recipient, native age format created by Case-Password.
    // Imported JSON must never choose a cloud key provider, command or plugin.
    internal static string Envelope(string cipher)
    {
        if (Utf8.GetByteCount(cipher)>Vault.Limit) throw new CasePasswordError("Kasa dosyası boyut sınırını aşıyor.");
        try {
            using var doc=JsonDocument.Parse(cipher,new JsonDocumentOptions{MaxDepth=12,AllowDuplicateProperties=false});
            var root=doc.RootElement;
            void Check(bool pass) { if(!pass) throw new CasePasswordError("Bu dosya geçerli bir Case-Password yedeği değil."); }
            bool Enc(JsonElement obj,string name) => obj.GetProperty(name).GetString()?.StartsWith("ENC[AES256_GCM,",StringComparison.Ordinal)==true;
            Check(root.EnumerateObject().Count()==4 && Enc(root,"surum") && Enc(root,"kimlik"));
            var rows=root.GetProperty("kayitlar");
            Check(rows.GetArrayLength()<=Vault.MaxRows);
            foreach (var row in rows.EnumerateArray())
                Check(row.EnumerateObject().Count()==3 && Enc(row,"ad") && Enc(row,"deger") &&
                      (row.GetProperty("not").GetString()=="" || Enc(row,"not")));
            var s=root.GetProperty("sops");
            foreach (var f in s.EnumerateObject()) Check(f.Name is "age" or "mac" or "lastmodified" or "version" or "unencrypted_suffix");
            Check(Enc(s,"mac") && s.GetProperty("unencrypted_suffix").GetString()=="_unencrypted");
            var ages=s.GetProperty("age");
            Check(ages.GetArrayLength()==1 && ages[0].EnumerateObject().Count()==2);
            string pub=ages[0].GetProperty("recipient").GetString()??"";
            Check(PublicKey.IsMatch(pub) && ages[0].GetProperty("enc").GetString()?.StartsWith("-----BEGIN AGE ENCRYPTED FILE-----",StringComparison.Ordinal)==true);
            return pub;
        } catch(Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException) {
            throw new CasePasswordError("Eksik veya bozuk yedek. Case-Password uygulamasının oluşturduğu JSON dosyasını seç.");
        }
    }

    internal static Contents Decrypt(string cipher, string identity)
    {
        if (Envelope(cipher)!=Recipient(identity)) throw new CasePasswordError("Bu anahtar seçilen kasa dosyasıyla eşleşmiyor.");
        string clear=Run("sops.exe",["decrypt","--input-type","json","--output-type","json",
            "--filename-override","case-password.sops.json"],identity,cipher,NoRead);
        try {
            var c=JsonSerializer.Deserialize<Contents>(clear) ?? throw new CasePasswordError(NoRead);
            c.Check();
            return c;
        } catch(JsonException) {throw new CasePasswordError(NoRead);}
    }

    static string Run(string exe, string[] args, string? identity, string input, string failure)
    {
        string program=Path.Combine(Bin,exe);
        if (!File.Exists(program) || !File.Exists(Path.Combine(Bin,"case-password.yaml")))
            throw new CasePasswordError("Uygulama dosyaları eksik. Case-Password kurulumunu yeniden çalıştır.");
        var opts=new ProcessStartInfo(program) {
            WorkingDirectory=Bin, UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardInput=true, RedirectStandardError=true, RedirectStandardOutput=true,
            StandardInputEncoding=Utf8, StandardOutputEncoding=Utf8, StandardErrorEncoding=Encoding.UTF8
        };
        foreach(var arg in args) opts.ArgumentList.Add(arg);
        opts.Environment.Clear();
        foreach(string name in new[]{"SystemRoot","WINDIR","TEMP","TMP","SystemDrive","LOCALAPPDATA","APPDATA","USERPROFILE"})
            if(Environment.GetEnvironmentVariable(name) is string v) opts.Environment[name]=v;
        opts.Environment["PATH"]=Environment.SystemDirectory;
        opts.Environment["SOPS_CONFIG"]=Path.Combine(Bin,"case-password.yaml");
        opts.Environment["SOPS_DISABLE_VERSION_CHECK"]="true";
        if(identity!=null) opts.Environment["SOPS_AGE_KEY_FILE"]=identity;
        using var p=new Process {StartInfo=opts};
        try {
            p.Start();
            using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var ct=timer.Token;
            var output=p.StandardOutput.ReadToEndAsync(ct);
            var err=p.StandardError.BaseStream.CopyToAsync(Stream.Null,ct);
            p.StandardInput.WriteAsync(input.AsMemory(),ct).GetAwaiter().GetResult();
            p.StandardInput.Close();
            p.WaitForExitAsync(ct).GetAwaiter().GetResult();
            err.GetAwaiter().GetResult();
            if(p.ExitCode!=0) throw new CasePasswordError(failure);
            return output.GetAwaiter().GetResult();
        } catch(CasePasswordError) { throw; }
          catch { throw new CasePasswordError(failure); }
        finally {try {if(!p.HasExited) p.Kill(true);}catch{}}
    }
}
