using CasePassword;
using CasePassword.Desktop;
using CasePassword.Command;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Checks;
partial class Program
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateWindowStationW(string? name,uint flags,uint access,nint attr);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetProcessWindowStation(nint station);
    [DllImport("user32.dll")] static extern nint GetProcessWindowStation();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformationW(nint station,int index,System.Text.StringBuilder name,uint len,out uint need);
    [DllImport("user32.dll")] static extern int CountClipboardFormats();
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint hwnd);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    static string Station(nint h){
        var name=new System.Text.StringBuilder(512);
        if(!GetUserObjectInformationW(h,2,name,1024,out _))throw new Exception();
        return name.ToString().ToLowerInvariant();
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktopW(string name,nint device,nint mode,uint flags,uint access,nint attr);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetThreadDesktop(nint d);
    static int ClipboardTest(){
        nint original=GetProcessWindowStation();
        nint isolated=CreateWindowStationW(null,0,0x037F,0);
        if(isolated==0) return 1000+Marshal.GetLastWin32Error();
        if(original==isolated||Station(isolated)==Station(original)||Station(isolated)=="winsta0")return 13;
        if(!SetProcessWindowStation(isolated))return 2000+Marshal.GetLastWin32Error();
        nint desk=CreateDesktopW("test"+Guid.NewGuid().ToString("N"),0,0,0,0x000F01FF,0);
        if(desk==0)return 3000+Marshal.GetLastWin32Error();
        int rc=33;
        var worker=new Thread(()=> {
            try{rc=TestOnDesktop(desk,isolated);}
            catch(Exception e){Console.WriteLine(e.GetType().Name);Console.WriteLine(e.StackTrace);rc=34;}
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();worker.Join();
        return rc;
    }
    static int TestOnDesktop(nint desk,nint isolated){
        if(!SetThreadDesktop(desk))return 4000+Marshal.GetLastWin32Error();
        if(Station(GetProcessWindowStation())!=Station(isolated)||CountClipboardFormats()!=0)return 14;
        try{return RunCopyTest(isolated);}
        finally{if(Station(GetProcessWindowStation())==Station(isolated)&&OpenClipboard(0)){EmptyClipboard();CloseClipboard();}}
    }
    static int RunCopyTest(nint isolated){
        if(Station(GetProcessWindowStation())!=Station(isolated)) return 12;
        var path=Path.Combine(AppContext.BaseDirectory,"..","..","..","..","..","probe","clipboard-"+Guid.NewGuid().ToString("N"));
        var vault=new Vault(Path.GetFullPath(path));
        var value="Örnek 🗝️ "+Guid.NewGuid()+" +%";
        vault.Save(vault.Open(),[new Entry("test-key",value,"test")]);
        var output=new StringWriter();
        int result=Cli.Run(["test-key"],vault,output,output,Paste.Copy);
        Check(result==0 && output.ToString().Trim()=="Kopyalandı." && Clipboard.GetText()==value,"isolated clipboard receives exact CLI value");
        Check(Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing")&&Clipboard.ContainsData("CanIncludeInClipboardHistory")&&Clipboard.ContainsData("CanUploadToCloudClipboard"),"clipboard history and sync exclusions");
        var ui=WindowFor(vault);
        Render(ui,970,570,null);
        var row=(ListBoxItem)ui.Records.ItemContainerGenerator.ContainerFromIndex(0);
        var buttons=VisualChildren<Button>(row).ToList();
        Button Find(string n)=>buttons.Single(b=>AutomationProperties.GetName(b)==n);
        void Invoke(string label)=>Find(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Invoke("Komutu kopyala");
        Check(Clipboard.GetText()=="case-password test-key","GUI copies command");
        Invoke("Değeri kopyala");
        Check(Clipboard.GetText()==value,"GUI copies same value as CLI");
        return 0;
    }
    static IEnumerable<T> VisualChildren<T>(DependencyObject d) where T : DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++){
            var child=VisualTreeHelper.GetChild(d,i);
            if(child is T t)yield return t;
            foreach(var v in VisualChildren<T>(child))yield return v;
        }
    }
    static MainWindow WindowFor(Vault v){
        var app=new Application();
        app.Resources=new ResourceDictionary{Source=new Uri("/Case-Password.App;component/Theme.xaml",UriKind.Relative)};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var ui=new MainWindow(v);
        Wait(ui.LoadAsync());
        return ui;
    }
    static void Wait(Task task){
        while(!task.IsCompleted)Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.Background);
        task.GetAwaiter().GetResult();
    }
    static void Render(MainWindow w,int width,int height,string? filename){
        var panel=w.Body;
        panel.Measure(new Size(width,height));panel.Arrange(new Rect(0,0,width,height));panel.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.Background);
        panel.UpdateLayout();
        if(filename==null)return;
        var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen()){
            dc.DrawRectangle(w.Background,null,new Rect(0,0,width,height));
            dc.DrawRectangle(new VisualBrush(panel){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height)},null,new Rect(0,0,width,height));
        }
        b.Render(drawing);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(b));
        using var stream=File.Create(filename);encoder.Save(stream);
    }
    static partial void Extra(Vault a,Vault b,string root){
        var stdout=new StringWriter();var stderr=new StringWriter();string? copied=null;
        int Run(params string[] args){stdout.GetStringBuilder().Clear();stderr.GetStringBuilder().Clear();copied=null;return Cli.Run(args,a,stdout,stderr,s=>copied=s);}
        string first=a.Open().Items[0].Secret;
        Check(Run("liste")==0 && stdout.ToString().Contains("ssh-91") && !stdout.ToString().Contains(first),"CLI list hides values");
        Check(Run("ara","canlı")==0 && stdout.ToString().Contains("ssh-91") && !stdout.ToString().Contains("Örnek"),"CLI Turkish note search");
        Check(Run("ssh")==1 && copied==null,"no copy on partial match");
        Check(Run("ssh-91")==0 && copied==first && !stdout.ToString().Contains(first),"copy does not echo");
        Check(Run("dosyalar")==0 && stdout.ToString().Contains(a.DataPath)&&stdout.ToString().Contains(a.KeyPath),"CLI file paths");
        foreach(var file in new[]{a.DataPath,a.KeyPath}){
            var info=MainWindow.FolderInfo(file);
            Check(info.FileName.EndsWith("explorer.exe")&&info.Arguments=="/select,\""+file+"\"","Explorer selection path");
        }
        string parent=Directory.GetParent(root)!.FullName;
        var empty=new Vault(Path.Combine(root,"Boş kasa"));
        var w=WindowFor(empty);
        Render(w,1000,608,Path.Combine(parent,"empty.png"));
        Check(w.Empty.Visibility==Visibility.Visible && w.First.Content.ToString()=="İlk kaydı ekle","empty screen");
        w.First.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.NameBox.Text="ssh-91";w.Password.Password="example-"+Guid.NewGuid();w.Notes.Text="Deneme sunucusu · İzmir";
        Render(w,1000,608,Path.Combine(parent,"edit.png"));
        Check(w.Preview.Text=="case-password ssh-91","edit command preview");
        w.Reveal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.VisibleValue.Visibility==Visibility.Visible,"explicit reveal");
        w.HideValue();Check(w.VisibleValue.Text==""&&w.Password.Password.Length>4,"hide empties reveal field");
        Wait(w.SaveAsync());
        Check(empty.Open().Items.Count==1 && w.Records.Items.Count==1,"GUI create");
        w.BeginEdit(empty.Open().Items[0]);w.Notes.Text="Canlı sunucu · İzmir";
        string orig=w.Password.Password;
        w.Password.Clear(); Wait(w.SaveAsync());
        Check(empty.Open().Items[0].Secret==orig&&empty.Open().Items[0].Note.StartsWith("Canlı"),"GUI edit preserves value on blank");
        foreach(var (name,note) in new[]{("Posta iş hesabı","E-posta giriş parolası"),("yedek-sunucu","Test ağı"),("api-anahtarı",""),("Deneme projesi için çok uzun bir kayıt adı örneği","Üzerine geldiğinde uzun notun tamamı görünür. Tüm bilgiler örnektir.")}){
            w.BeginEdit(null);w.NameBox.Text=name;w.Notes.Text=note;w.Password.Password="example-"+Guid.NewGuid();Wait(w.SaveAsync());
        }
        Render(w,1000,608,Path.Combine(parent,"list.png"));
        Render(w,850,508,Path.Combine(parent,"small.png"));
        w.Search.Text="izmir";Check(w.Records.Items.Count==1,"GUI search");
        w.Search.Text="bulunmayan";Check(w.Records.Items.Count==0&&w.Empty.Visibility==Visibility.Visible,"no match state");
        w.Close();
        using var cp=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--test-clipboard"){UseShellExecute=false,CreateNoWindow=true})!;
        if(!cp.WaitForExit(15000)){cp.Kill(true);throw new Exception("Clipboard timeout");}
        Check(cp.ExitCode==0,"isolated Windows clipboard. Exit "+cp.ExitCode);
    }
}
