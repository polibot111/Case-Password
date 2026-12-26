using System.Diagnostics;
using System.Text;
using CasePassword;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Case-Password.Tests")]
namespace CasePassword.Command;

internal static class Cli
{
    [STAThread] static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        return Run(args,new Vault(), Console.Out,Console.Error,Paste.Copy);
    }

    internal static int Run(string[] args,Vault vault,TextWriter output,TextWriter error,Action<string> copy)
    {
        try{
            if(args.Length==0){
                Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Case-Password.App.exe")){
                    UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory
                });
                return 0;
            }
            string cmd=args[0].ToLowerInvariant();
            if(cmd is "-h" or "--help" or "yardim" or "yardım" or "help" or "/?"){
                output.WriteLine("Case-Password • Yerel şifre kasası");
                output.WriteLine("case-password                 Uygulamayı aç");
                output.WriteLine("case-password liste           Adları ve notları göster");
                output.WriteLine("case-password ara sunucu      Ad ve not içinde ara");
                output.WriteLine("case-password ssh-91          Tam adla değeri panoya kopyala");
                output.WriteLine("case-password dosyalar        Kasa ve age anahtarının konumlarını göster");
                return 0;
            }
            if(cmd=="dosyalar" && args.Length==1){
                output.WriteLine(vault.DataPath);output.WriteLine(vault.KeyPath);return 0;
            }
            if(cmd=="ara" && (args.Length==1||args.Skip(1).All(string.IsNullOrWhiteSpace)))throw new CasePasswordError("Bir arama sözcüğü yaz. Örnek: case-password ara sunucu");
            if(cmd=="liste" && args.Length!=1)throw new CasePasswordError("Aramak için case-password ara <sözcük> kullan.");
            var data=vault.Open().Items;
            if(cmd is "liste" or "ara"){
                string term=cmd=="ara"?string.Join(" ",args.Skip(1)).Trim():"";
                var rows=data.Where(x=>x.Matches(term)).OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
                if(rows.Length==0){output.WriteLine(data.Count==0?"Henüz kayıt yok.":"Eşleşen kayıt yok.");return 0;}
                foreach(var row in rows)output.WriteLine(row.Name+(row.Summary.Length>0?"  ·  "+row.Summary:""));
                return 0;
            }
            string name=string.Join(" ",args).Trim();
            var match=data.SingleOrDefault(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(match==null)throw new CasePasswordError("Tam eşleşme bulunamadı. Pano değişmedi. Kayıtları görmek için case-password liste kullan.");
            copy(match.Secret);
            output.WriteLine("Kopyalandı.");
            return 0;
        }catch(Exception ex){error.WriteLine(Vault.Message(ex));return 1;}
    }
}
