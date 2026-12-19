using System.Runtime.InteropServices;

partial class Preview {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr hwnd,uint msg,nint vk,nint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint code,uint map);
    static string CleanLabel(string value)=>new string((value??"").Where(c=>!char.IsControl(c)&&c!='\u2028'&&c!='\u2029').Take(80).ToArray()).Trim();
    int selectionVersion;
    async void FocusChat(){
        SetForegroundWindow(zed);
        await Task.Delay(90);
        if(!IsDisposed&&!ZedAction(Keys.F16))status.Text="Tekan Ctrl+Alt+A di Zed";
    }
    bool ZedAction(Keys key)=>PostZedAction(zed,key);
    static bool PostZedAction(IntPtr zed,Keys key) {
        if(GetForegroundWindow()!=zed||!IsWindow(zed))return false;
        int scan=(int)MapVirtualKeyW((uint)key,0)<<16;
        // Only the target Zed window receives these dedicated keymap actions.
        return PostMessageW(zed,0x100,(int)key,scan|1) &&
               PostMessageW(zed,0x101,(int)key,scan|unchecked((int)0xc0000001));
    }
    async Task AddToChat(string file,string selector,string label){
        var version=++selectionVersion;
        string note=" [Elemen "+selector+(label.Length>0?" · “"+label+"”":"")+" · "+file.Replace('\\','/')+"] ";
        status.Text="Pilihan tersimpan   ·   "+selector;
        if(GetForegroundWindow()!=Handle&&GetForegroundWindow()!=zed)return;
        Clipboard.SetText(note);
        uint clipboard=GetClipboardSequenceNumber();
        status.Text="Konteks tersalin   ·   Ctrl+V di chat jika diperlukan";
        // Let Alt go before requesting focus. Never submit a message.
        for(int i=0;i<60&&GetAsyncKeyState(0x12)<0;i++)await Task.Delay(35);
        if(IsDisposed||selectionVersion!=version||GetAsyncKeyState(0x12)<0||
            (GetForegroundWindow()!=Handle&&GetForegroundWindow()!=zed))return;
        SetForegroundWindow(zed);
        await Task.Delay(80);
        if(IsDisposed||selectionVersion!=version||!ZedAction(Keys.F16))return;
        await Task.Delay(210);
        if(IsDisposed||selectionVersion!=version||!ZedAction(Keys.F17))return;
        await Task.Delay(50);
        if(IsDisposed||selectionVersion!=version||clipboard!=GetClipboardSequenceNumber()||!ZedAction(Keys.F18))return;
        status.Text="Draf Codex   ·   "+selector+"    |    Ctrl+V jika belum muncul";
    }
}
