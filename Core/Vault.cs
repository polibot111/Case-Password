using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CasePassword;

public sealed record Entry(
    [property:JsonPropertyName("ad")] string Name,
    [property:JsonPropertyName("deger")] string Secret,
    [property:JsonPropertyName("not")] string Note)
{
    public override string ToString()=>Name;
    [JsonIgnore] public string Command => "case-password " + (Name.Contains(' ') ? "'"+Name+"'" : Name);
    [JsonIgnore] public string Summary => Note.Replace("\r"," ").Replace("\n"," ").Trim();
    public bool Matches(string term) => Searchable(Name+" "+Note).Contains(Searchable(term),StringComparison.Ordinal);
    static string Searchable(string input) => input.ToLowerInvariant().Replace('ı','i').Replace('İ','i')
        .Replace('ö','o').Replace('ü','u').Replace('ç','c').Replace('ş','s').Replace('ğ','g');
    public void Check()
    {
        if(Name==null || Name.Length is < 1 or > 90 || Name!=Name.Trim() ||
            !Regex.IsMatch(Name,@"\A[\p{L}\p{Nd}][\p{L}\p{Nd} _.\-@]*\z"))
            throw new CasePasswordError("Ad harf veya rakamla başlamalı. Boşluk, nokta, @, tire ve alt çizgi kullanabilirsin.");
        if(new[]{"ara","liste","dosyalar","yardim","yardım","help"}.Contains(Name,StringComparer.OrdinalIgnoreCase))
            throw new CasePasswordError("Bu ad bir case-password komutu. Farklı bir ad seç.");
        if(string.IsNullOrEmpty(Secret) || Secret.Length>32768 || Secret.Contains('\0'))
            throw new CasePasswordError("Değer 1–32.768 karakter arasında olmalı.");
        if(Note==null || Note.Length>2000 || Note.Any(c=>char.IsControl(c) && c!='\r' && c!='\n' && c!='\t'))
            throw new CasePasswordError("Not en fazla 2.000 karakter olabilir ve denetim karakteri içeremez.");
    }
}

internal sealed record Contents(
    [property:JsonPropertyName("surum")] string Schema,
    [property:JsonPropertyName("kimlik")] string Id,
    [property:JsonPropertyName("kayitlar")] Entry[] Items)
{
    internal void Check()
    {
        if(Schema!="Kasa/1" || !Guid.TryParse(Id,out _) || Items==null || Items.Length>Vault.MaxRows)
            throw new CasePasswordError("Dosya bu Case-Password sürümüyle uyumlu değil.");
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in Items){
            if(row==null) throw new CasePasswordError("Geçersiz kayıt.");
            row.Check();
            if(!keys.Add(row.Name)) throw new CasePasswordError("Aynı adda bir kayıt var. Başka bir ad seç.");
        }
    }
}

public sealed class Snapshot
{
    internal string Cipher { get; }
    public IReadOnlyList<Entry> Items { get; }
    internal Snapshot(string cipher, Entry[] items){Cipher=cipher;Items=Array.AsReadOnly(items);}
}
public sealed class RestorePlan
{
    internal string? Before {get;init;}
    internal string? UseKey {get;init;}
    internal string? ExistingKey {get;init;}
    internal string Incoming {get;init;}="";
    internal string Identity {get;init;}="";
    public bool ChangesRecipient => ExistingKey!=null && Identity!=ExistingKey;
    public int Count {get;internal init;}
    internal RestorePlan(){}
}

/// Both the desktop and CLI use exactly the same file pair.
public sealed class Vault
{
    internal const int Limit=16*1024*1024;
    internal const int MaxRows=10000;
    static readonly UTF8Encoding Utf8=new(false,true);
    public string DataPath {get;}
    public string KeyPath {get;}
    public string PreviousPath {get;}
    readonly string dataDir,keyDir;
    public Vault() : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)){}
    internal Vault(string root)
    {
        dataDir=Path.Combine(root,"Case-Password","Veri");
        keyDir=Path.Combine(root,"Case-Password-Anahtar");
        DataPath=Path.Combine(dataDir,"case-password.sops.json");
        KeyPath=Path.Combine(keyDir,"case-password.agekey");
        PreviousPath=Path.Combine(dataDir,"Önceki","case-password.sops.json");
    }

    static void PrivateDir(string dir)
    {
        var d=new DirectoryInfo(dir);
        if(!d.Exists){
            var acl=new DirectorySecurity();
            var sid=WindowsIdentity.GetCurrent().User!;
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                InheritanceFlags.ObjectInherit|InheritanceFlags.ContainerInherit,PropagationFlags.None,AccessControlType.Allow));
            d.Create(acl);
            d.Refresh();
        }
        if ((d.Attributes&FileAttributes.ReparsePoint)!=0) throw new CasePasswordError("Kasa klasörü bir yönlendirme olamaz.");
    }
    FileStream Lock()
    {
        PrivateDir(dataDir); PrivateDir(keyDir);
        for(int i=0;;i++) {
            try { return new FileStream(Path.Combine(dataDir,".kilit"),FileMode.OpenOrCreate,FileAccess.ReadWrite,
                        FileShare.None,1,FileOptions.DeleteOnClose); }
            catch(IOException) when(i<60) { Thread.Sleep(50); }
            catch(IOException) {throw new CasePasswordError("Kasa başka bir işlemde açık. Birazdan tekrar dene.");}
        }
    }
    public Snapshot Open()
    {
        using var gate=Lock();
        if(!File.Exists(DataPath)) {
            if (File.Exists(KeyPath) || File.Exists(PreviousPath) || File.Exists(Path.Combine(keyDir,".hazir")))
                throw new CasePasswordError("Kasa dosyası bulunamadı. Anahtarı sakla ve yedeğini geri yükle.");
            // Only initialize when neither side of a previously created vault exists.
            Crypto.NewKey(KeyPath);
            var empty=Write([],null,false);
            File.WriteAllText(Path.Combine(keyDir,".hazir"),"Kasa/1",Utf8);
            File.SetAttributes(Path.Combine(keyDir,".hazir"),FileAttributes.Hidden);
            return empty;
        }
        var cipher=Read(DataPath);
        var entries=Crypto.Decrypt(cipher,KeyPath).Items;
        return new Snapshot(cipher,entries);
    }
    public Snapshot Save(Snapshot before,IEnumerable<Entry> rows)
    {
        using var gate=Lock();
        if(!File.Exists(DataPath) || Read(DataPath)!=before.Cipher)
            throw new CasePasswordError("Dosya başka bir pencerede değişti. Yenileyip tekrar dene.");
        if(Crypto.Envelope(before.Cipher)!=Crypto.Recipient(KeyPath))
            throw new CasePasswordError("Kasa anahtarı değişmiş. Yazma durduruldu.");
        return Write(rows.ToArray(),before.Cipher,false);
    }
    public bool IsCurrent(Snapshot state) => File.Exists(DataPath) && Read(DataPath)==state.Cipher;
    public bool NeedsKey(string selected) => !File.Exists(KeyPath) || Crypto.Recipient(KeyPath)!=Crypto.Envelope(Read(selected));
    public RestorePlan Preview(string json,string? key)
    {
        using var gate=Lock();
        string incoming=Read(json);
        string used=key??KeyPath;
        var verified=Crypto.Decrypt(incoming,used);
        return new RestorePlan{Before=File.Exists(DataPath)?Read(DataPath):null, Incoming=incoming,
            UseKey=used,Identity=Crypto.Envelope(incoming), ExistingKey=File.Exists(KeyPath)?Crypto.Recipient(KeyPath):null,Count=verified.Items.Length};
    }
    public Snapshot Restore(RestorePlan plan)
    {
        using var gate=Lock();
        if ((File.Exists(DataPath)?Read(DataPath):null)!=plan.Before ||
            (File.Exists(KeyPath)?Crypto.Recipient(KeyPath):null)!=plan.ExistingKey)
            throw new CasePasswordError("Yükleme sırasında yerel dosyalar değişti. Yeniden dene.");
        var data=Crypto.Decrypt(plan.Incoming,plan.UseKey!);
        if(plan.ExistingKey==null){
            // Only repair a missing key for the original recipient, without replacing any key file.
            if(plan.Before!=null && Crypto.Envelope(plan.Before)!=plan.Identity)
                throw new CasePasswordError("Önce mevcut dosyaya ait age anahtarını geri getir.");
            CopyKey(plan.UseKey!,plan.Identity);
        }
        return Write(data.Items,plan.Before,true);
    }
    void CopyKey(string source,string expected)
    {
        string temp=Path.Combine(keyDir,Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using var original=File.OpenRead(source);
                original.CopyTo(stream); stream.Flush(true);
            }
            if(Crypto.Recipient(temp)!=expected) throw new CasePasswordError("Seçilen anahtar değişti. İşlem durduruldu.");
            File.Move(temp,KeyPath);
        }finally{if(File.Exists(temp)) File.Delete(temp);}
    }

    internal static string Read(string path)
    {
        using var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(f.Length>Limit) throw new CasePasswordError("Kasa dosyası 16 MB sınırını aşıyor.");
        using var reader=new StreamReader(f,Utf8,false);
        return reader.ReadToEnd().TrimStart('\uFEFF');
    }
    Snapshot Write(Entry[] items,string? expected,bool restoring)
    {
        var model=new Contents("Kasa/1",Guid.NewGuid().ToString(),items);
        model.Check();
        var encrypted=Crypto.Encrypt(model,Crypto.Recipient(KeyPath));
        var test=Crypto.Decrypt(encrypted,KeyPath);
        if(test.Id!=model.Id || !test.Items.SequenceEqual(items))
            throw new CasePasswordError("Kayıt doğrulanamadı. Eski dosya korundu.");
        string temp=Path.Combine(dataDir,"."+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var fs = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                fs.Write(Utf8.GetBytes(encrypted)); fs.Flush(true);
            }
            if(Read(temp)!=encrypted || (File.Exists(DataPath)?Read(DataPath):null)!=expected)
                throw new CasePasswordError("Dosya değişti veya yazılamadı. Pencereyi yenile.");
            if(expected==null) File.Move(temp,DataPath);
            else {
                PrivateDir(Path.GetDirectoryName(PreviousPath)!);
                var backup=restoring?Path.Combine(Path.GetDirectoryName(PreviousPath)!,
                    "yukleme-oncesi-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".sops.json"):PreviousPath;
                File.Replace(temp,DataPath,backup);
            }
        } finally { if(File.Exists(temp))File.Delete(temp); }
        return new Snapshot(encrypted,test.Items);
    }
    public static string Message(Exception ex)=>ex switch{
        CasePasswordError e=>e.Message,
        UnauthorizedAccessException=>"Dosyaya erişim engellendi. Klasör izinlerini kontrol et.",
        IOException=>"Dosya okunamadı veya yazılamadı. Açık dosya ve klasörleri kontrol et.",
        _=>"İşlem tamamlanamadı. Kasa dosyalarını ve kurulumunu kontrol et."
    };
}
