using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;

partial class Preview {
    sealed class Page {
        public WebView2 View=new(){Visible=false};
        public Button Label=new(), Remove=new();
        public string Pending="",LastAddress="";
        public bool Ready,Initialized;
    }
    readonly List<Page> pages=new();
    readonly Stack<string> recent=new();
    readonly Panel strip=new(),home=new();
    readonly Button plus=new(),folderButton=new(),reopenButton=new(),openFileButton=new(),homeFolder=new();
    readonly Label headline=new(),subhead=new();
    readonly FlowLayoutPanel choices=new(){AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown};
    string[] shownFolders=[];
    long waitForFolder;
    void SyncFolders(){
        var dirs=bottomDock.Folders;
        if(Environment.TickCount64<waitForFolder&&!dirs.Contains(project,StringComparer.OrdinalIgnoreCase))return;
        if(dirs.SequenceEqual(shownFolders)&&shownFolders.Length>0)return;
        if(dirs.Length==0)dirs=[project];
        if(dirs.SequenceEqual(shownFolders))return;
        shownFolders=dirs;
        if(!dirs.Contains(project,StringComparer.OrdinalIgnoreCase))project=dirs[0];
        RenderFolders();
    }
    void RenderFolders(){
        while(choices.Controls.Count>0)choices.Controls[0].Dispose();
        foreach(var path in shownFolders){
            var b=new Button{TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(U(9),0,0,0)};
            bool selected=string.Equals(project,path,StringComparison.OrdinalIgnoreCase);
            MakeButton(b,(selected?"✓  ":"    ")+Path.GetFileName(path)+"\n    "+path,path,()=>{
                if(!Directory.Exists(path)){status.Text="Folder tidak ditemukan";return;}
                project=path;
                currentHtml=Path.Combine(project,"index.html");
                fileLink.Text=File.Exists(currentHtml)?"index.html":"Buka HTML…";
                RenderFolders();
                if(File.Exists(currentHtml))OpenEditorPage(currentHtml);
                else ChooseFile();
            });
            b.AccessibleName=path;
            b.BackColor=selected?Color.FromArgb(94,39,80):Color.FromArgb(60,13,45);
            b.ForeColor=selected?Color.FromArgb(255,198,160):ink;
            b.Margin=new Padding(0,0,0,U(5));
            b.Height=U(54);
            choices.Controls.Add(b);
        }
        hints.SetToolTip(folderButton,"Folder preview  ·  "+project);
        folderButton.Text="▾  "+Path.GetFileName(project);
        Arrange();
    }
    Page active;
    bool AtHome=>active==null||active.Pending.Length==0;
    void MakeButton(Button b,string text,string help,Action act){
        b.Text=text;b.AccessibleName=help;b.UseMnemonic=false;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        b.BackColor=Color.FromArgb(60,13,45);b.ForeColor=ink;b.AutoEllipsis=true;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(94,39,80);
        hints.SetToolTip(b,help);
        b.Click+=(_,_)=>act();
    }
    void SetupTabs(){
        Controls.AddRange(new Control[]{strip,plus,folderButton,home});
        MakeButton(plus,"+","Tab baru  ·  Ctrl+T",()=>NewTab(""));
        plus.BringToFront();
        plus.Font=new Font("Segoe UI",13);
        MakeButton(folderButton,"Proyek ▾","Daftar proyek",()=>{if(!AtHome)NewTab("");else choices.Focus();});
        folderButton.BackColor=Color.FromArgb(233,84,32);
        home.BackColor=Color.FromArgb(48,10,36);
        home.Controls.AddRange(new Control[]{headline,subhead,homeFolder,openFileButton,reopenButton});
        home.Controls.Add(choices);
        headline.Text="Folder di Zed";headline.Font=new Font("Segoe UI",16,FontStyle.Bold);
        subhead.Text="Klik folder untuk preview.  ✓  Folder preview aktif";
        subhead.ForeColor=Color.FromArgb(211,215,207);
        MakeButton(homeFolder,"Buka proyek lain…","Buka proyek terpisah di Zed",ChooseFolder);
        homeFolder.BackColor=blue;
        MakeButton(openFileButton,"Buka HTML…","Pilih file HTML",ChooseFile);
        MakeButton(reopenButton,"Buka kembali tab terakhir","Buka kembali tab terakhir  ·  Ctrl+Shift+T",ReopenTab);
        reopenButton.ForeColor=Color.FromArgb(129,212,250);
        strip.MouseWheel+=(_,e)=>{if(pages.Count>1)SelectPage(pages[(pages.IndexOf(active)+(e.Delta<0?1:-1)+pages.Count)%pages.Count]);};
        FormClosing+=(_,e)=>{
            if(e.CloseReason==CloseReason.UserClosing && IsWindow(zed) && !ShowInTaskbar){
                e.Cancel=true;Fold(true);
            }
        };
    }
    void LayoutTabs(int w,int h){
        strip.SetBounds(U(10),U(5),Math.Max(U(80),w-U(203)),U(31));
        var width=Math.Min(U(162),Math.Max(U(90),strip.Width/Math.Max(1,pages.Count)));
        int offset=Math.Max(0,(pages.IndexOf(active)+1)*width-strip.Width);
        int left=-offset;
        foreach(var t in pages){
            t.Label.SetBounds(left,0,width-U(27),U(31)); t.Remove.SetBounds(left+width-U(27),0,U(25),U(31));
            t.Label.BackColor=t.Remove.BackColor=t==active?Color.FromArgb(94,39,80):Color.FromArgb(60,13,45);
            t.Label.ForeColor=t==active?Color.White:Color.FromArgb(211,215,207);
            left+=width;
        }
        plus.SetBounds(strip.Left+Math.Min(strip.Width,left)+U(4),U(6),U(31),U(29));
        var bounds=new Rectangle(U(5),U(114),Math.Max(1,w-U(6)),Math.Max(1,h-U(146)));
        home.Bounds=bounds;
        if(web!=null)web.Bounds=bounds;
        int widthHome=Math.Max(1,Math.Min(U(490),home.Width-U(32))),x=(home.Width-widthHome)/2;
        int y=Math.Clamp((home.Height-U(360))/3,0,U(55));
        headline.SetBounds(x,y,widthHome,U(36));
        subhead.SetBounds(x,y+U(37),widthHome,U(28));
        int listHeight=Math.Max(U(59),Math.Min(Math.Max(1,choices.Controls.Count)*U(59),home.Height-y-U(165)));
        choices.SetBounds(x,y+U(72),widthHome,listHeight);
        foreach(Control b in choices.Controls)b.Width=Math.Max(1,widthHome-(choices.Controls.Count*U(59)>listHeight?U(22):0));
        int row=choices.Bottom+U(8);
        homeFolder.SetBounds(x,row,widthHome/2-U(4),U(37));
        openFileButton.SetBounds(x+widthHome/2+U(4),row,widthHome/2-U(4),U(37));
        reopenButton.SetBounds(x,row+U(44),widthHome,U(34));
    }
    void NewTab(string target){
        var t=new Page{Pending=target??""};
        t.View.KeyDown+=(_,e)=>{
            if(e.KeyData is (Keys.Control|Keys.T) or (Keys.Control|Keys.W) or (Keys.Control|Keys.L) or
               (Keys.Control|Keys.Tab) or (Keys.Control|Keys.Shift|Keys.T) or (Keys.Control|Keys.O) or (Keys.Control|Keys.Alt|Keys.P) or (Keys.Control|Keys.Alt|Keys.A)){
                e.Handled=true;
                var keys=e.KeyData;
                BeginInvoke(()=>{if(t==active){var msg=new Message();ProcessCmdKey(ref msg,keys);}});
            }
        };
        pages.Add(t);Controls.Add(t.View);
        strip.Controls.AddRange(new Control[]{t.Label,t.Remove});
        MakeButton(t.Label,"Tab baru","Tab baru",()=>SelectPage(t));
        MakeButton(t.Remove,"×","Tutup tab",()=>CloseTab(t));
        t.Remove.Font=new Font("Segoe UI",12);
        t.Label.MouseUp+=(_,e)=>{if(e.Button==MouseButtons.Middle)CloseTab(t);};
        SelectPage(t);
        _=LoadPage(t);
    }
    void SelectPage(Page t){
        if(!pages.Contains(t))return;
        if(active!=null&&active!=t&&!web.IsDisposed){
            if(picking&&ready)_=web.ExecuteScriptAsync("window.__zedPick?.(false)");
            web.Visible=false;
        }
        active=t;web=t.View;ready=t.Ready;reloadAt=DateTime.MaxValue;
        var linked=t.LastAddress.Length>0?t.LastAddress:t.Pending;
        if(File.Exists(linked)&&Html(linked)){
            currentHtml=linked;fileLink.Text=Path.GetFileName(linked);hints.SetToolTip(fileLink,linked);
        }
        picking=false;pick.Text="Pilih elemen";pick.BackColor=blue;
        home.Visible=!folded&&AtHome;web.Visible=!folded&&!AtHome;
        reopenButton.Visible=recent.Count>0;
        address.Text=t.LastAddress;
        back.Enabled=next.Enabled=false;
        pick.Enabled=ready&&IsLocal(web.CoreWebView2?.Source);refresh.Enabled=ready;
        status.Text=AtHome?"Ctrl+T   Tab baru      Ctrl+W   Tutup tab":pick.Enabled?"Alt + klik   ·   Tambahkan elemen ke chat Codex":"Preview web";
        Arrange();
        if(AtHome){if(!keepEditorFocus){address.Focus();address.SelectAll();}}
        else {if(!keepEditorFocus)web.Focus();UpdateAddress();}
    }
    void CloseTab(Page t){
        int index=pages.IndexOf(t);
        if(index<0)return;
        if(t.Pending.Length>0)recent.Push(t.LastAddress.Length>0?t.LastAddress:t.Pending);
        pages.RemoveAt(index);
        if(active==t){active=null;web=null;}
        t.Label.Dispose();t.Remove.Dispose();t.View.Dispose();
        if(pages.Count==0)NewTab("");
        else if(active==null)SelectPage(pages[Math.Min(index,pages.Count-1)]);
        else {reopenButton.Visible=recent.Count>0;Arrange();}
    }
    void ReopenTab(){
        if(!recent.TryPop(out var path))return;
        if(AtHome)NavigateTab(active,path);else NewTab(path);
    }
    void UpdateTab(Page t){
        if(t.View.IsDisposed||!pages.Contains(t))return;
        var core=t.View.CoreWebView2;
        if(core==null||string.IsNullOrWhiteSpace(core.Source)||core.Source=="about:blank")return;
        string file=LocalFile(core.Source);
        string label=file!=null?Path.GetFileName(file):string.IsNullOrWhiteSpace(core.DocumentTitle)?new Uri(core.Source).Host:core.DocumentTitle;
        t.Label.Text=t.Label.AccessibleName=label;
        t.Remove.AccessibleName="Tutup "+label;
        hints.SetToolTip(t.Label,file??core.Source);
        t.LastAddress=file??core.Source;
    }
    void OpenEditorPage(string file){
        var exists=pages.FirstOrDefault(t=>string.Equals(t.LastAddress.Length>0?t.LastAddress:t.Pending,file,StringComparison.OrdinalIgnoreCase));
        if(exists!=null)SelectPage(exists);
        else if(AtHome)OpenHtml(file);
        else NewTab(file);
    }
    void NavigateTab(Page t,string target){
        if(!pages.Contains(t))return;
        bool local=File.Exists(target)&&Html(target);
        if(local)target=Path.GetFullPath(target);
        if(!local&&!WebUrl(target)){status.Text="Alamat atau file tidak tersedia.";return;}
        t.Pending=target;
        if(t==active){
            home.Visible=false;web.Visible=!folded;address.Text=target;
            if(local){currentHtml=target;fileLink.Text=Path.GetFileName(target);hints.SetToolTip(fileLink,target);}
        }
        if(!t.Initialized)return;
        string url=target;
        if(local){
            string folder=Path.GetDirectoryName(target)!;
            string host=roots.FirstOrDefault(p=>p.Value==folder).Key;
            if(host==null){host="p"+Guid.NewGuid().ToString("N")+".example";roots.Add(host,folder);}
            t.View.CoreWebView2.SetVirtualHostNameToFolderMapping(host,folder,CoreWebView2HostResourceAccessKind.Deny);
            url="https://"+host+"/"+Uri.EscapeDataString(Path.GetFileName(target));
        }
        if(t==active)t.View.Focus();
        t.View.CoreWebView2.Navigate(url);
    }
    void ChooseFile(){
        using var dlg=new OpenFileDialog{InitialDirectory=project,Filter="Halaman web|*.html;*.htm"};
        if(dlg.ShowDialog(this)==DialogResult.OK)OpenEditorPage(dlg.FileName);
    }
    void ChooseFolder(){
        using var dialog=new FolderBrowserDialog{InitialDirectory=project,Description="Buka folder proyek di Zed",UseDescriptionForTitle=true};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        try{
            var cli=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Zed","bin","zed.exe");
            var cmd=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true};
            cmd.ArgumentList.Add("--existing");cmd.ArgumentList.Add(dialog.SelectedPath);
            Process.Start(cmd);
            project=dialog.SelectedPath;
            waitForFolder=Environment.TickCount64+5000;
            currentHtml="";
            fileLink.Text="Buka HTML…";
            shownFolders=[project];
            RenderFolders();
            File.WriteAllText(Path.Combine(StateDir,"last-folder.txt"),project);
            string index=Path.Combine(project,"index.html");
            if(File.Exists(index))OpenEditorPage(index);
            else {if(!AtHome)NewTab("");status.Text="Folder   /   "+Path.GetFileName(project);}
        }catch(Exception err){status.Text="Gagal membuka folder. "+err.Message;}
    }
}
