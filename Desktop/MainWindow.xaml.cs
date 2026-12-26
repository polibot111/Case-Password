using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CasePassword.Desktop;

public partial class MainWindow : Window
{
    readonly Vault vault;
    Snapshot? current;
    Entry? editing;
    bool busy;
    readonly DispatcherTimer hideTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    readonly DispatcherTimer toast=new(){Interval=TimeSpan.FromSeconds(4)};
    const Visibility Yes=Visibility.Visible, No=Visibility.Collapsed;
    public MainWindow():this(new Vault()){}
    internal MainWindow(Vault store)
    {
        vault=store;
        InitializeComponent();
        FolderData.ToolTip=vault.DataPath;
        FolderKey.ToolTip=vault.KeyPath+Environment.NewLine+"Anahtarını JSON dosyasından ayrı yedekle.";
        hideTimer.Tick+=(_,_)=>HideValue();
        toast.Tick+=(_,_)=>Idle();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-24);
    }
    async void LoadedWindow(object sender,RoutedEventArgs e) => await LoadAsync();
    void OnBlur(object? sender,EventArgs e) => HideValue();
    void OnClosing(object? sender,CancelEventArgs e)
    {
        if(busy || EditPane.Visibility==Yes && !CanLeave()){e.Cancel=true;return;}
        hideTimer.Stop();toast.Stop();ClearForm();
    }
    void Idle(){
        toast.Stop();Status.Foreground=(Brush)FindResource("Hint");
        Status.Text=current==null?"Kasa açılamadı":"Yerel kasa  ·  Şifreli";
    }
    void Notify(string text,bool error=false){
        toast.Stop();Status.Text=text;
        Status.Foreground=(Brush)FindResource(error?"Danger":"Action");
        if(!busy)toast.Start();
    }
    void Processing(bool on,string msg=""){
        busy=on;Body.IsEnabled=!busy;
        if(on)Notify(msg);else Idle();
    }
    internal async Task LoadAsync(){
        Processing(true,"Kasa açılıyor…");
        try{
            current=await Task.Run(vault.Open);
            Processing(false);ShowList();
        }catch(Exception ex){
            current=null;Processing(false);ShowList();EmptyNote.Text=Vault.Message(ex);
        }
    }
    void ShowList(){
        ClearForm();
        ListPane.Visibility=Yes;EditPane.Visibility=No;
        RestoreButton.IsEnabled=true;Reload.IsEnabled=true;ApplySearch();
    }
    void ApplySearch(){
        if(!IsInitialized)return;
        string term=Search.Text.Trim();
        bool any=current?.Items.Count>0;
        var rows=current?.Items.Where(x=>x.Matches(term)).OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList()??[];
        Records.ItemsSource=rows;Count.Text=rows.Count.ToString();
        CountBox.Visibility=SearchBorder.Visibility=AddButton.Visibility=any?Yes:No;
        ClearSearch.Visibility=Search.Text.Length>0?Yes:No;
        Shortcut.Visibility=Hint.Visibility=Search.Text.Length>0?No:Yes;
        Records.Visibility=rows.Count>0?Yes:No;
        Empty.Visibility=rows.Count>0?No:Yes;
        if(current==null){
            EmptyTitle.Text="Kasa açılamadı"; First.Content="Tekrar dene";
        }else if(!any){
            EmptyTitle.Text="Henüz kayıt yok";
            EmptyNote.Text="Şifreni veya API anahtarını bir adla kaydet.\nDaha sonra tek tıkla kopyalayabilirsin.";
            First.Content="İlk kaydı ekle";
        }else if(rows.Count==0){
            EmptyTitle.Text="Eşleşen kayıt yok";EmptyNote.Text="Kayıt adından veya nottan başka bir sözcük dene.";
            First.Content="Aramayı temizle";
        }
    }
    void Find(object sender,TextChangedEventArgs e)=>ApplySearch();
    void ClearFind(object sender,RoutedEventArgs e){Search.Clear();Search.Focus();}
    async void EmptyAction(object sender,RoutedEventArgs e){
        if(current==null)await LoadAsync();
        else if(current.Items.Count==0)BeginEdit(null);
        else ClearFind(sender,e);
    }
    async void Refresh(object sender,RoutedEventArgs e)=>await LoadAsync();
    void CopyValue(object sender,RoutedEventArgs e)=>Copy((Entry)((Button)sender).DataContext,false);
    void CopyCommand(object sender,RoutedEventArgs e)=>Copy((Entry)((Button)sender).DataContext,true);
    void Copy(Entry item,bool command){
        try{
            if(current==null || !vault.IsCurrent(current))throw new CasePasswordError("Dosya değişti. F5 ile yenile ve tekrar dene.");
            Paste.Copy(command?item.Command:item.Secret);
            Notify(command?"Komut kopyalandı.":"Değer panoya kopyalandı.");
        }catch(Exception ex){Warn(Vault.Message(ex));}
    }
    void Warn(string problem)=>MessageBox.Show(this,problem,"Case-Password",MessageBoxButton.OK,MessageBoxImage.Warning);
    bool Confirm(string text,string title)=>MessageBox.Show(this,text,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    void ShowData(object sender,RoutedEventArgs e)=>SelectFile(vault.DataPath);
    void ShowKey(object sender,RoutedEventArgs e)=>SelectFile(vault.KeyPath);
    internal static ProcessStartInfo FolderInfo(string file)=>new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){
        UseShellExecute=true,Arguments=File.Exists(file)?"/select,\""+file+"\"":"\""+Path.GetDirectoryName(file)+"\""
    };
    void SelectFile(string file){
        try{
            if(!Directory.Exists(Path.GetDirectoryName(file))){Warn("Klasör bulunamadı.\n"+Path.GetDirectoryName(file));return;}
            Process.Start(FolderInfo(file));
            if(!File.Exists(file))Notify("Dosya eksik. Yedeğini geri yükleyebilirsin.",true);
        }catch{Warn("Dosya Gezgini açılamadı.\n"+file);}
    }
    void Add(object sender,RoutedEventArgs e)=>BeginEdit(null);
    void Edit(object sender,RoutedEventArgs e)=>BeginEdit((Entry)((Button)sender).DataContext);
    internal void BeginEdit(Entry? row){
        if(current==null||busy)return;
        editing=row;RestoreButton.IsEnabled=Reload.IsEnabled=false;
        FormTitle.Text=row==null?"Yeni kayıt":"Kaydı düzenle";
        NameBox.Text=row?.Name??"";Password.Password=row?.Secret??"";Notes.Text=row?.Note??"";
        Validation.Visibility=No;ListPane.Visibility=No;EditPane.Visibility=Yes;
        EditPane.ScrollToTop();UpdatePreview();NameBox.Focus();NameBox.SelectAll();
    }
    void ClearForm(){
        hideTimer.Stop();Password.Clear();VisibleValue.Clear();HideValue();
        NameBox.Clear();Notes.Clear();editing=null;
    }
    void NameChanged(object sender,TextChangedEventArgs e){ if(IsInitialized)UpdatePreview(); }
    void UpdatePreview(){
        var text=NameBox.Text.Trim();
        Preview.Text=text.Length==0?"case-password <ad>":new Entry(text,"","").Command;
    }
    void RevealClick(object sender,RoutedEventArgs e){
        if(VisibleValue.Visibility==Yes){ HideValue();Password.Focus();return; }
        VisibleValue.Text=Password.Password;Password.Clear();
        Password.Visibility=No;VisibleValue.Visibility=Yes;
        Eye.Text="\uED1A";Reveal.ToolTip="Değeri gizle";
        VisibleValue.Focus();VisibleValue.CaretIndex=VisibleValue.Text.Length;
        hideTimer.Start();
    }
    internal void HideValue(){
        hideTimer.Stop();
        if(VisibleValue.Visibility!=Yes)return;
        Password.Password=VisibleValue.Text;VisibleValue.Clear();VisibleValue.Visibility=No;Password.Visibility=Yes;
        Eye.Text="\uE7B3";Reveal.ToolTip="Değeri göster";
    }
    bool CanLeave(){
        HideValue();
        if(NameBox.Text==(editing?.Name??"")&&Password.Password==(editing?.Secret??"")&&Notes.Text==(editing?.Note??""))return true;
        return Confirm("Kaydedilmemiş değişikliklerden vazgeçilsin mi?","Değişiklikleri sil");
    }
    void Cancel(object sender,RoutedEventArgs e){if(CanLeave())ShowList();}
    async void SaveClick(object sender,RoutedEventArgs e)=>await SaveAsync();
    internal async Task SaveAsync(){
        if(current==null||busy)return;
        HideValue();
        var value=Password.Password;
        if(value.Length==0 && editing!=null)value=editing.Secret;
        var item=new Entry(NameBox.Text.Trim(),value,Notes.Text.Trim());
        var list=current.Items.ToList();
        if(editing==null)list.Add(item);else list[list.IndexOf(editing)]=item;
        Processing(true,"Şifreleniyor…");
        try{
            current=await Task.Run(()=>vault.Save(current,list));Processing(false);
            Search.Clear();ShowList();
            Records.SelectedItem=item;Records.ScrollIntoView(item);Notify("Kayıt kaydedildi.");
        }catch(Exception ex){
            Processing(false);Validation.Text=Vault.Message(ex);
            Validation.Visibility=Yes;Validation.BringIntoView();
        }
    }
    async void Remove(object sender,RoutedEventArgs e){
        if(current==null||busy)return;
        var entry=(Entry)((Button)sender).DataContext;
        if(!Confirm("“"+entry.Name+"” kaydı silinsin mi?","Kaydı sil"))return;
        Processing(true,"Siliniyor…");
        try{
            current=await Task.Run(()=>vault.Save(current,current.Items.Where(x=>x!=entry)));Processing(false);
            if(current.Items.Count==0)Search.Clear();
            ShowList();Notify("Kayıt silindi.");
        }catch(Exception ex){Processing(false);Warn(Vault.Message(ex));}
    }
    async void RestoreClick(object sender,RoutedEventArgs e){
        if(busy)return;
        var choose=new OpenFileDialog{Title="Şifreli kasa dosyasını seç",Filter="Kasa yedeği (*.json)|*.json",CheckFileExists=true,Multiselect=false};
        if(choose.ShowDialog(this)!=true)return;
        try{
            string json=choose.FileName;
            Processing(true,"Yedek kontrol ediliyor…");
            bool needs=await Task.Run(()=>vault.NeedsKey(json));
            Processing(false);
            string? key=null;
            if(needs){
                var pick=new OpenFileDialog{Title="Bu yedeğe ait age anahtarını seç",Filter="Kasa anahtarı (*.agekey, *.txt)|*.agekey;*.txt|Tüm dosyalar|*.*",CheckFileExists=true,Multiselect=false};
                if(pick.ShowDialog(this)!=true)return;
                key=pick.FileName;
            }
            Processing(true,"Anahtar doğrulanıyor…");
            var preview=await Task.Run(()=>vault.Preview(json,key));Processing(false);
            string msg="Yedekte "+preview.Count+" kayıt var. Bu kayıtlar mevcut listenin yerini alacak. Önceki JSON dosyası varsa Önceki klasöründe kalacak.";
            if(preview.ChangesRecipient)msg+="\n\nYeni dosya bu bilgisayardaki kasa anahtarıyla şifrelenecek. Geri yükledikten sonra buradaki iki dosyayı ayrı ayrı yedekle.";
            if(!Confirm(msg+"\n\nGeri yüklensin mi?","Yedeği geri yükle"))return;
            Processing(true,"Geri yükleniyor…");
            current=await Task.Run(()=>vault.Restore(preview));
            Processing(false);Search.Clear();ShowList();Notify("Yedek geri yüklendi.");
        }catch(Exception ex){Processing(false);Warn(Vault.Message(ex));}
    }
    async void Keys(object sender,KeyEventArgs e){
        if(busy)return;
        bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
        if(EditPane.Visibility==Yes){
            if(e.Key==Key.Escape){e.Handled=true;Cancel(sender,e);}
            if(ctrl && e.Key==Key.S){e.Handled=true;await SaveAsync();}
            return;
        }
        if(ctrl&&e.Key==Key.N){e.Handled=true;BeginEdit(null);}
        else if(ctrl&&e.Key==Key.F){e.Handled=true;Search.Focus();Search.SelectAll();}
        else if(e.Key==Key.Escape){Search.Clear();}
        else if(e.Key==Key.F5){e.Handled=true;await LoadAsync();}
        else if(e.Key==Key.Down && Search.IsKeyboardFocused && Records.Items.Count>0){
            e.Handled=true;Records.SelectedIndex=0;(Records.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
        }else if(ctrl&&e.Key==Key.C && Records.IsKeyboardFocusWithin && Records.SelectedItem is Entry row){e.Handled=true;Copy(row,false);}
    }
}
