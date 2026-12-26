using System.Runtime.InteropServices;
using System.Text;

namespace CasePassword;

/// Keep the clipboard after the CLI exits, except for Windows history and cloud sync.
/// Never send keystrokes to a possibly unrelated foreground window.
public static class Paste
{
    const uint Text=13;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint CreateWindowExW(uint flags,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint hwnd);
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint format,nint handle);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string format);
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint flags,nuint size);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll")] static extern nint GlobalFree(nint handle);
    static CasePasswordError Fail()=>new("Pano kullanılamıyor. Birazdan tekrar dene.");
    static void Put(uint format,byte[] bytes){
        if(format==0)throw Fail();
        nint mem=GlobalAlloc(0x42,(nuint)bytes.Length);
        if(mem==0)throw Fail();
        try {
            nint target=GlobalLock(mem);
            if(target==0)throw Fail();
            try{Marshal.Copy(bytes,0,target,bytes.Length);}finally{ GlobalUnlock(mem); }
            if(SetClipboardData(format,mem)==0)throw Fail();
            mem=0;
        } finally { if(mem!=0)GlobalFree(mem); Array.Clear(bytes); }
    }
    public static void Copy(string text){
        nint window=CreateWindowExW(0,"STATIC","",0,0,0,0,0,-3,0,0,0);
        if(window==0)throw Fail();
        try{
            for(int attempt=0;!OpenClipboard(window);attempt++){
                if(attempt==20)throw Fail();
                Thread.Sleep(25);
            }
            try{
                if(!EmptyClipboard())throw Fail();
                Put(RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),new byte[4]);
                Put(RegisterClipboardFormatW("CanIncludeInClipboardHistory"),new byte[4]);
                Put(RegisterClipboardFormatW("CanUploadToCloudClipboard"),new byte[4]);
                Put(Text,Encoding.Unicode.GetBytes(text+"\0"));
            }finally{ CloseClipboard(); }
        }finally{ DestroyWindow(window); }
    }
}
