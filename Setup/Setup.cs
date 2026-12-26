using System;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Runtime.InteropServices;
using System.IO;
using System.IO.Compression;
using Microsoft.Win32;
using System.Windows.Forms;
[assembly: AssemblyProduct("Case-Password")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyTitle("Case-Password Kurulumu")]
class Setup {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr wparam,string lparam,uint flags,uint timeout,out IntPtr result);
 static void OnPath(string app){
  using(var env=Registry.CurrentUser.CreateSubKey("Environment")){
   var prev=(string)env.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames);
   if(prev.Split(';').Any(s=>string.Equals(Environment.ExpandEnvironmentVariables(s.Trim().Trim('"')).TrimEnd('\\'),app,StringComparison.OrdinalIgnoreCase)))return;
   var kind=prev=="" ? RegistryValueKind.ExpandString : env.GetValueKind("Path");
   env.SetValue("Path",prev+(prev.Length==0||prev.EndsWith(";")?"":";")+app,kind);
  }
  IntPtr response;
  SendMessageTimeout(new IntPtr(0xffff),0x001A,IntPtr.Zero,"Environment",2,1500,out response);
 }
 static void Shortcut(string directory,string app){
  Directory.CreateDirectory(directory);
  var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  var file=Path.Combine(directory,"Case-Password.lnk");
  dynamic link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{file});
  string exe=Path.Combine(app,"Case-Password.App.exe");
  if(File.Exists(file)&&!String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))
   throw new IOException("Case-Password.lnk zaten başka bir uygulamayı açıyor. Mevcut kısayol değiştirilmedi.");
  link.TargetPath=exe;link.WorkingDirectory=app;link.Description="Yerel şifre kasası";link.IconLocation=exe+",0";link.Save();
 }
 static void Extract(string dir){
  Directory.CreateDirectory(dir);
  string marker=Path.Combine(dir,"case-password.program");
  if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Kurulum dizini geçersiz.");
  if(Directory.EnumerateFileSystemEntries(dir).Any() && (!File.Exists(marker)||File.ReadAllText(marker)!="case-password-desktop-v1"))
   throw new IOException("Kurulum dizini başka dosyalar içeriyor. Var olan dosyalar korunuyor.");
  File.WriteAllText(marker,"case-password-desktop-v1");
  using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("case-password.zip"))
  using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
   foreach(var entry in zip.Entries){
    string path=Path.GetFullPath(Path.Combine(dir,entry.FullName));
    if(!path.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
    if(String.IsNullOrEmpty(entry.Name))continue;
    string sub=Path.GetDirectoryName(path);
    Directory.CreateDirectory(sub);
    if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
    if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
    using(var from=entry.Open())
    using(var to=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None))from.CopyTo(to);
   }
  }
 }
 [STAThread] static int Main(string[] args){
  bool silent=args.Length==1 && args[0]=="--install";
  string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Case-Password");
  try{
   Application.EnableVisualStyles();
   if(!Environment.Is64BitOperatingSystem)throw new NotSupportedException("Case-Password 64 bit Windows gerektirir.");
   if(!silent && MessageBox.Show("Case-Password bu Windows kullanıcısına kurulacak. Masaüstü kısayolu ve case-password komutu eklenecek.\n\nVeri ve anahtar dosyaların korunacak.\n\nKuruluma devam edilsin mi?","Case-Password",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return 0;
   foreach(string name in new[]{"Case-Password.App","case-password"}){
    foreach(var process in Process.GetProcessesByName(name)){
     try{if(process.MainModule.FileName.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))
         throw new IOException("Açık Case-Password pencerelerini kapatıp yeniden dene.");}catch(System.ComponentModel.Win32Exception){}
    }
   }
   Extract(folder);
   Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),folder);
   Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.Programs),folder);
   OnPath(folder);
   if(!silent)Process.Start(Path.Combine(folder,"Case-Password.App.exe"));
   return 0;
  }catch(Exception e){
   if(!silent)MessageBox.Show("Kurulum tamamlanamadı.\n"+e.Message,"Case-Password",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   return (e is IOException)?2:3;
  }
 }
}
