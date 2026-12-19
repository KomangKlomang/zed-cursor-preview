using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Drawing.Imaging;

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
    Image axolotlWatermark;
    Page active;
    bool AtHome=>active==null||active.Pending.Length==0;
    void MakeButton(Button b,string text,string help,Action act){
        b.Text=text;b.AccessibleName=help;b.UseMnemonic=false;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        b.BackColor=Color.FromArgb(238,232,213);b.ForeColor=ink;b.AutoEllipsis=true;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(225,216,191);
        hints.SetToolTip(b,help);
        b.Click+=(_,_)=>act();
    }
    void SetupTabs(){
        Controls.AddRange(new Control[]{strip,plus,folderButton,home});
        MakeButton(plus,"+","Tab baru  ·  Ctrl+T",()=>NewTab(""));
        plus.BringToFront();
        plus.Font=new Font("Segoe UI",13);
        MakeButton(folderButton,"Buka Folder","Buka folder di Zed",ChooseFolder);
        folderButton.BackColor=Color.FromArgb(38,139,210);
        home.BackColor=Color.FromArgb(253,246,227);
        home.Controls.AddRange(new Control[]{headline,subhead,homeFolder,openFileButton,reopenButton});
        headline.Text="Tab baru";headline.Font=new Font("Segoe UI",17,FontStyle.Bold);
        subhead.Text="Ketik alamat di atas atau pilih file dari proyek.";
        subhead.ForeColor=Color.FromArgb(101,123,131);
        MakeButton(homeFolder,"Buka Folder…","Buka folder proyek",ChooseFolder);
        homeFolder.BackColor=blue;
        MakeButton(openFileButton,"Buka HTML…","Pilih file HTML",ChooseFile);
        MakeButton(reopenButton,"Buka kembali tab terakhir","Buka kembali tab terakhir  ·  Ctrl+Shift+T",ReopenTab);
        reopenButton.ForeColor=Color.FromArgb(38,139,210);
        try {
            using var stream=typeof(Preview).Assembly.GetManifestResourceStream("ZedLocalPreview.Axolotl.png");
            if(stream!=null){using var source=Image.FromStream(stream);axolotlWatermark=new Bitmap(source);}
            home.Paint+=(_,e)=>{
                if(axolotlWatermark==null||home.Width<1||home.Height<1)return;
                int size=Math.Min(Math.Min(home.Width/2,home.Height-40),420);
                if(size<80)return;
                var target=new Rectangle(home.Width-size-28,Math.Max(20,(home.Height-size)/2),size,size);
                using var attributes=new ImageAttributes();
                var matrix=new ColorMatrix{Matrix33=.16f};
                attributes.SetColorMatrix(matrix);
                e.Graphics.DrawImage(axolotlWatermark,target,0,0,axolotlWatermark.Width,axolotlWatermark.Height,GraphicsUnit.Pixel,attributes);
            };
            home.Resize+=(_,_)=>home.Invalidate();
        } catch { }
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
            t.Label.BackColor=t.Remove.BackColor=t==active?Color.FromArgb(238,232,213):Color.FromArgb(245,239,220);
            t.Label.ForeColor=t==active?Color.FromArgb(7,54,66):Color.FromArgb(101,123,131);
            left+=width;
        }
        plus.SetBounds(strip.Left+Math.Min(strip.Width,left)+U(4),U(6),U(31),U(29));
        var bounds=new Rectangle(U(5),U(114),Math.Max(1,w-U(6)),Math.Max(1,h-U(146)));
        home.Bounds=bounds;
        if(web!=null)web.Bounds=bounds;
        int x=Math.Max(U(10),(home.Width-U(316))/2),y=Math.Max(0,Math.Min(U(125),(home.Height-U(205))/2));
        headline.SetBounds(x,y,U(315),U(41));
        subhead.SetBounds(x,y+U(44),U(315),U(39));
        homeFolder.SetBounds(x,y+U(92),U(152),U(38));
        openFileButton.SetBounds(x+U(162),y+U(92),U(152),U(38));
        reopenButton.SetBounds(x,y+U(143),U(314),U(34));
    }
    void NewTab(string target){
        var t=new Page{Pending=target??""};
        t.View.KeyDown+=(_,e)=>{
            if(e.KeyData is (Keys.Control|Keys.T) or (Keys.Control|Keys.W) or (Keys.Control|Keys.L) or
               (Keys.Control|Keys.Tab) or (Keys.Control|Keys.Shift|Keys.T) or (Keys.Control|Keys.O) or (Keys.Control|Keys.Alt|Keys.P)){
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
        if(AtHome){address.Focus();address.SelectAll();}
        else {web.Focus();UpdateAddress();}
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
            cmd.ArgumentList.Add("--add");cmd.ArgumentList.Add(dialog.SelectedPath);
            Process.Start(cmd);
            project=dialog.SelectedPath;
            File.WriteAllText(Path.Combine(StateDir,"last-folder.txt"),project);
            string index=Path.Combine(project,"index.html");
            if(File.Exists(index))OpenEditorPage(index);
            else {if(!AtHome)NewTab("");status.Text="Folder   /   "+Path.GetFileName(project);}
        }catch(Exception err){status.Text="Gagal membuka folder. "+err.Message;}
    }
}
