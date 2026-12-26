using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.AccessControl;
using CasePassword;
namespace Checks;

partial class Program
{
    static int pass;
    static void Check(bool ok,string test){
        if(!ok)throw new InvalidOperationException("FAILED: "+test);
        pass++;
        Console.WriteLine("ok  "+test);
    }
    static void Reject(Action f,string name){
        try{ f(); }catch(CasePasswordError){Check(true,name);return;}
        throw new InvalidOperationException("Unexpected success: "+name);
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==1 && args[0]=="--test-clipboard") return ClipboardTest();
            string root=Path.GetFullPath(Path.Combine(args[0],"fixture-"+Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(root);
            var a=new Vault(Path.Combine(root,"Windows 1"));
            var b=new Vault(Path.Combine(root,"Windows 2"));
            var blank=a.Open();
            var other=b.Open();
            Check(blank.Items.Count==0&&File.Exists(a.DataPath)&&File.Exists(a.KeyPath),"fresh empty vault");
            Check(Path.GetDirectoryName(a.DataPath)!=Path.GetDirectoryName(a.KeyPath),"different folders");
            Check(new DirectoryInfo(Path.GetDirectoryName(a.KeyPath)!).GetAccessControl().AreAccessRulesProtected,"private key directory ACL");
            string privateText = Guid.NewGuid()+" Çğü💎 =+$' !\\ ";
            Entry one=new("ssh-91",privateText,"Canlı deneme sunucusu");
            Entry two=new("Örnek bağlantı","  🔒Σ\u0301' + $ #\"  ","");
            var state=a.Save(blank,[one,two]);
            Check(a.Open().Items.SequenceEqual([one,two]),"SOPS roundtrip Unicode, spaces, notes, empty note");
            Check(two.Command=="case-password 'Örnek bağlantı'" && one.Matches("canli") && two.Matches("ORNEK"),"search, command quoting");
            string raw=File.ReadAllText(a.DataPath);
            Check(!raw.Contains(one.Name)&&!raw.Contains(one.Note)&&!raw.Contains(privateText)&&!raw.Contains("AGE-SECRET-KEY-"),"no clear name, note, value or key in JSON");
            var obj=JsonNode.Parse(raw)!;
            var row=obj["kayitlar"]![0]!;
            Check(new[]{"ad","not","deger"}.All(field=>row[field]!.GetValue<string>().StartsWith("ENC[")),"all record fields encrypted");
            Check(File.ReadAllText(a.PreviousPath)==blank.Cipher,"previous file retained");
            Reject(()=>a.Save(blank,[]),"stale save blocked");
            Reject(()=>a.Save(state,[one,one with{Name="SSH-91"}]),"duplicate blocked");
            Reject(()=>a.Save(state,[one with{Name="liste"}]),"CLI conflict blocked");
            Check(File.ReadAllText(a.DataPath)==raw,"invalid edit does not touch previous file");
            string backup=Path.Combine(root,"ornek.sops.json");
            File.Copy(a.DataPath,backup);
            var changed=a.Save(state,[two]);
            Check(File.ReadAllText(a.PreviousPath)==raw,"encrypted rollback after delete");
            Reject(()=>b.Preview(backup,null),"wrong key blocked");
            string corrupted=Path.Combine(root,"invalid.json");
            row["deger"]=row["ad"]!.DeepClone();
            File.WriteAllText(corrupted,obj.ToJsonString());
            Reject(()=>a.Preview(corrupted,null),"tampering rejected");
            Check(a.IsCurrent(changed),"corrupt import leaves vault intact");
            var restore=b.Preview(backup,a.KeyPath);
            Check(restore.ChangesRecipient,"cross-machine backup recognized");
            var imported=b.Restore(restore);
            Check(b.Open().Items.SequenceEqual([one,two])&&Crypto.Envelope(imported.Cipher)==Crypto.Recipient(b.KeyPath),"restore on new machine, local key stays in use");
            var r=a.Restore(a.Preview(a.PreviousPath,null));
            Check(r.Items.SequenceEqual([one,two]),"undo by importing previous snapshot");
            var stash=Path.Combine(root,"old.agekey");
            File.Move(a.KeyPath,stash);
            Reject(()=>a.Open(),"never overwrite missing key");
            a.Restore(a.Preview(a.DataPath,stash));
            Check(a.Open().Items.SequenceEqual([one,two]),"replace missing key with matching backup");
            File.Move(a.DataPath,Path.Combine(root,"away.json"));
            Reject(()=>a.Open(),"never overwrite missing JSON");
            a.Restore(a.Preview(backup,null));
            Check(a.Open().Items.SequenceEqual([one,two]),"recover missing data from JSON");
            foreach(var file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
                if(File.ReadAllText(file).Contains(privateText))throw new Exception("clear test data on disk");
            Check(true,"no fixture secret on disk");
            Extra(a,b,root);
            Console.WriteLine($"PASS {pass}");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex is CasePasswordError?ex.Message:ex.GetType().Name+" "+(ex.Message.StartsWith("FAILED")?ex.Message:""));Console.Error.WriteLine(ex.StackTrace);return 1;}
    }
    static partial void Extra(Vault a,Vault b,string root);
}
