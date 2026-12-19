using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Preview : Form {
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Rectangle rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Point pt);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    record OwnerRef(IntPtr Handle) : IWin32Window;
    readonly IntPtr zed;
    readonly DockLayout bottomDock=new();
    bool keepEditorFocus;
    protected override bool ShowWithoutActivation=>keepEditorFocus;
    WebView2 web;
    readonly Button pick = new(), fold = new(), refresh = new(), close = new(), chat = new();
    readonly Label status = new(), title = new();
    readonly Panel grip = new();
    readonly System.Windows.Forms.Timer timer = new(){Interval=90};
    readonly EventWaitHandle reopen;
    readonly EventWaitHandle finished;
    readonly string sessionFile;
    string project;
    readonly string entry;
    readonly string data;
    
    bool folded, picking, ready, dragging;
    double ratio = 0.305;
    FileSystemWatcher watcher;
    DateTime reloadAt = DateTime.MaxValue;
    static Color ink = Color.FromArgb(238,238,236), surface = Color.FromArgb(48,10,36);
    static Color blue = Color.FromArgb(233,84,32);
    [STAThread]
    static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        StartPanel(args);
    }
    Preview(IntPtr owner, EventWaitHandle signal, EventWaitHandle done,string request,string root,string page) {
        zed=owner; reopen=signal; finished=done; sessionFile=request; project=root; entry=page;
        data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZedLocalPreview","Profile");
        Text="Zed · Preview"; FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual; BackColor=surface; ForeColor=ink; Font=new Font("Segoe UI",9);
        Controls.AddRange(new Control[]{grip,pick,refresh,fold,status,chat});
        SetupBrowser(); SetupTabs();
        MakeButton(chat,"✦ Codex","Buka panel Agent di Zed  ·  Ctrl+Alt+A",FocusChat);
        chat.BackColor=Color.FromArgb(94,39,80);
        grip.BackColor=Color.FromArgb(94,39,80); grip.Cursor=Cursors.SizeWE;
        grip.MouseDown+=(_,e)=>dragging=e.Button==MouseButtons.Left;
        grip.MouseUp+=(_,_)=>dragging=false;
        grip.MouseMove+=(_,_)=>{
            if(dragging && !folded && GetClientRect(zed,out var rect)){
                ratio=Math.Clamp((Right-Cursor.Position.X)/(double)Math.Max(1,rect.Width),.26,.77); AlignPanel();
            }
        };
        foreach(var b in new[]{pick,refresh,fold,close}){
            b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0; b.Cursor=Cursors.Hand;
            b.ForeColor=ink; b.BackColor=Color.FromArgb(60,13,45);
        }
        title.Text="Preview   /   "+Path.GetFileName(page); title.AutoEllipsis=true;
        title.TextAlign=status.TextAlign=ContentAlignment.MiddleLeft; status.AutoEllipsis=true;
        status.ForeColor=Color.FromArgb(211,215,207); status.Text="Memuat halaman lokal…";
        pick.Enabled=refresh.Enabled=false;
        pick.Text="Pilih elemen"; refresh.Text="↻"; fold.Text="—"; close.Text="×";
        pick.BackColor=blue;
        refresh.Font=fold.Font=close.Font=new Font("Segoe UI Symbol",12);
        pick.Click+=async(_,_)=>{await SetPick(!picking);web.Focus();};
        refresh.Click+=(_,_)=>web.Reload();
        fold.Click+=(_,_)=>Fold(!folded); 
        Resize+=(_,_)=>Arrange();
        Shown+=(_,_)=>{NewTab(entry);keepEditorFocus=false;};
        timer.Tick+=(_,_)=>{
            if(!IsWindow(zed)){Close();return;}
            if(reopen.WaitOne(0)){
                try {
                    string requestText=File.ReadAllText(sessionFile);
                    var lines=requestText.Split('\n');
                    bool show=lines[0]=="show";
                    string file=lines.Length>1?lines[1]:"";
                    if(File.Exists(file) && Html(file) && !string.Equals(LocalFile(web.CoreWebView2?.Source),file,StringComparison.OrdinalIgnoreCase)){
                        Fold(false);OpenEditorPage(file);
                    }else if(show||folded){Fold(false);if(!show){Activate();if(AtHome)address.Focus();}}
                    else Fold(true);
                }catch(IOException){}
                finished.Set();return;
            }
            if(!IsIconic(zed)){AlignPanel();FollowEditor();}
            if(ready && DateTime.UtcNow>reloadAt){reloadAt=DateTime.MaxValue; web.Reload();}
        };
        watcher=new FileSystemWatcher(File.Exists(entry)?Path.GetDirectoryName(entry)!:project){IncludeSubdirectories=false,SynchronizingObject=this};
        void Saved(object sender,FileSystemEventArgs e){
            if(web?.CoreWebView2!=null && LocalFile(web.CoreWebView2.Source) is string opened &&
                (e.FullPath==opened||new[]{".js",".css",".svg",".mjs"}.Contains(Path.GetExtension(e.Name)?.ToLowerInvariant()))
                && Path.GetFileName(e.Name)!="selected-element.json")reloadAt=DateTime.UtcNow.AddMilliseconds(320);
        }
        watcher.Changed+=Saved; watcher.Created+=Saved; watcher.Renamed+=Saved;
        FormClosed+=(_,_)=>{timer.Dispose();watcher.Dispose();bottomDock.Dispose();};
        AlignPanel();timer.Start();
    }
    int U(int units)=>(int)Math.Round(units*DeviceDpi/96.0);
    void AlignPanel(){
        Point p=new();
        if(!GetClientRect(zed,out var r)||!ClientToScreen(zed,ref p)||r.Width<260||r.Height<170)return;
        bottomDock.Update(WindowTitle(zed));
        SyncFolders();
        int inset=r.Width>=U(1040)?U(240):U(6);
        int available=Math.Max(U(370),r.Width-inset-U(675));
        int w=folded?U(116):Math.Min(Math.Min(available,r.Width-inset-8),Math.Max(U(370),(int)(ratio*r.Width)));
        // The 14px Zed UI has a 26px status bar below the dock.
        int bottom=bottomDock.Height>0?U(26+bottomDock.Height):U(r.Height>U(610)?142:42);
        int room=r.Height-U(66)-bottom;
        if(bottomDock.Zoomed||room<U(36)){
            if(Visible)Hide();
            return;
        }
        if(!Visible&&IsHandleCreated&&timer.Enabled){keepEditorFocus=true;Show();keepEditorFocus=false;}
        int h=folded?U(36):room;
        var next=new Rectangle(p.X+r.Width-w-inset,p.Y+U(66),w,h);
        if(Bounds!=next) Bounds=next;
    }
    void Fold(bool hide){
        folded=hide; fold.Text=hide?"◀ Preview":"—";
        foreach(var c in new Control[]{grip,pick,refresh,status,strip,plus,folderButton,chat})c.Visible=!hide;
        if(web!=null)web.Visible=!hide&&!AtHome;
        home.Visible=!hide&&AtHome;
        foreach(var c in browserControls)c.Visible=!hide;
        AlignPanel();Arrange();
    }
    void Arrange(){
        if(folded){fold.Bounds=ClientRectangle;return;}
        int w=ClientSize.Width,h=ClientSize.Height;
        grip.SetBounds(0,0,U(5),h);
        pick.SetBounds(w-U(146),U(6),U(98),U(29));
        refresh.SetBounds(U(75),U(43),U(30),U(28));
        fold.SetBounds(w-U(40),U(6),U(30),U(29));
        LayoutTabs(w,h);
        LayoutBrowser(w);
        chat.SetBounds(U(10),h-U(29),U(80),U(26));
        status.SetBounds(U(98),h-U(32),Math.Max(1,w-U(104)),U(32));
    }
    async Task SetPick(bool value){
        picking=value;
        pick.BackColor=value?Color.FromArgb(233,84,32):blue;
        pick.Text=value?"Batal":"Pilih elemen";
        status.Text=value?"Klik elemen untuk menambahkannya ke draf Codex":"Alt + klik   ·   Tambahkan elemen ke chat Codex";
        if(ready)await web.ExecuteScriptAsync("window.__zedPick?.("+(value?"true":"false")+")");
    }
    async Task LoadPage(Page tab){
        var view=tab.View;
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,data);
            if(view.IsDisposed)return;
            await view.EnsureCoreWebView2Async(env);
            if(view.IsDisposed)return;
            var core=view.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(e.IsUserInitiated&&WebUrl(e.Uri))BeginInvoke(()=>NewTab(e.Uri));};
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting+=(_,e)=>e.Cancel=true;
            core.NavigationStarting+=(_,e)=>{
                if(!WebUrl(e.Uri)){e.Cancel=true;return;}
                tab.Ready=false;
                if(web!=view)return;
                ready=pick.Enabled=false;
                status.Text="Memuat…";
            };
            core.NavigationCompleted+=async(_,e)=>{
                if(e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
                tab.Ready=e.IsSuccess;
                UpdateTab(tab);
                if(web!=view)return;
                ready=e.IsSuccess;
                refresh.Enabled=true;
                pick.Enabled=ready&&IsLocal(core.Source);
                UpdateAddress();
                if(pick.Enabled)await SetPick(false);
                else status.Text=ready?"Selector tersedia di file HTML dan localhost":"Gagal terhubung. Periksa alamat dan server lokal.";
            };
            void Changed(){UpdateTab(tab);if(web==view)UpdateAddress();}
            core.HistoryChanged+=(_,_)=>Changed();
            core.SourceChanged+=(_,_)=>Changed();
            core.DocumentTitleChanged+=(_,_)=>Changed();
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(_,e)=>{
                var u=new Uri(e.Request.Uri);
                if(!roots.ContainsKey(u.Host))return;
                string local=Uri.UnescapeDataString(u.AbsolutePath);
                if(local.Split('/','\\').Any(s=>s.StartsWith(".")) ||
                   !new[]{".html",".htm",".js",".mjs",".css",".png",".webp",".ico",".svg",".jpg",".jpeg",".avif",".gif",".woff",".woff2",".ttf",".mp4",".webm",".glb",".wasm"}.Contains(Path.GetExtension(local).ToLowerInvariant()))
                    e.Response=env.CreateWebResourceResponse(null,403,"Forbidden","");
            };
            using var js=new StreamReader(typeof(Preview).Assembly.GetManifestResourceStream("ZedLocalPreview.Picker.js")!);
            var pickerKey=Guid.NewGuid().ToString("N");
            await core.AddScriptToExecuteOnDocumentCreatedAsync(js.ReadToEnd().Replace("__PICKER_KEY__",pickerKey));
            core.WebMessageReceived+=async(_,e)=>{
                if(web!=view||e.Source!=core.Source||!IsLocal(e.Source)||e.WebMessageAsJson.Length>8192)return;
                try{
                    using var msg=JsonDocument.Parse(e.WebMessageAsJson);
                    var obj=msg.RootElement;
                    if(!obj.TryGetProperty("pickerKey",out var key)||key.GetString()!=pickerKey)return;
                    var source=core.Source;
                    await SetPick(false);
                    if(web!=view||view.IsDisposed||core.Source!=source)return;
                    if(obj.TryGetProperty("cancel",out var cancel))return;
                    var selector=obj.GetProperty("selector").GetString();
                    if(string.IsNullOrWhiteSpace(selector)||selector.Length>2048||selector.Any(char.IsControl))return;
                    var dir=Path.Combine(project,".zed");
                    Directory.CreateDirectory(dir);
                    var file=LocalFile(source)??new Uri(source).GetLeftPart(UriPartial.Path);
                    var text=CleanLabel(obj.GetProperty("text").GetString());
                    var selection=new {selector, tag=obj.GetProperty("tag"),id=obj.GetProperty("id"),classes=obj.GetProperty("classes"),
                        file,text,capturedAt=DateTime.UtcNow};
                    File.WriteAllText(Path.Combine(dir,"selected-element.json"),JsonSerializer.Serialize(selection,new JsonSerializerOptions{WriteIndented=true}));
                    await AddToChat(file,selector,text);
                }catch(Exception){status.Text="Gagal menyimpan selector";}
            };
            watcher.EnableRaisingEvents=true;
            if(view.IsDisposed)return;
            tab.Initialized=true;
            if(tab.Pending.Length>0) NavigateTab(tab,tab.Pending);
        }catch(Exception ex){if(!view.IsDisposed&&web==view)status.Text="Preview gagal   ·   "+ex.Message;}
    }
}
