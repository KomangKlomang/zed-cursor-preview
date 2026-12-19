using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using System.Text;

partial class Preview {
    readonly Button back=new(), next=new(), go=new(), fileLink=new(), serverLink=new(), browse=new();
    readonly TextBox address=new();
    readonly ToolTip hints=new();
    readonly Dictionary<string,string> roots=new(StringComparer.OrdinalIgnoreCase);
    Control[] browserControls;
    string currentHtml, lastTab;
    int checks;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd,StringBuilder buffer,int count);
    string ActiveTab(){
        var buf=new StringBuilder(1024);
        GetWindowText(zed,buf,buf.Capacity);
        return buf.ToString().Split(" — ").Last().Trim().TrimEnd('*').Trim();
    }
    static bool Html(string name)=>name.EndsWith(".html",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".htm",StringComparison.OrdinalIgnoreCase);
    static bool WebUrl(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&
        (u.Scheme=="http"||u.Scheme=="https")&&string.IsNullOrEmpty(u.UserInfo);
    bool IsLocal(string url)=>WebUrl(url)&&Uri.TryCreate(url,UriKind.Absolute,out var u)&&
        (u.IsLoopback||roots.ContainsKey(u.Host));
    string LocalFile(string url){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||!roots.TryGetValue(u.Host,out var root))return null;
        var p=Path.GetFullPath(Path.Combine(root,Uri.UnescapeDataString(u.AbsolutePath.TrimStart('/'))));
        return p.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)?p:null;
    }
    void SetupBrowser(){
        lastTab=ActiveTab();
        currentHtml=entry;
        browserControls=new Control[]{back,next,go,address,fileLink,serverLink,browse};
        Controls.AddRange(browserControls);
        void Style(Button b,string caption,string hint,Action click){
            b.Text=caption;b.AccessibleName=hint;b.Cursor=Cursors.Hand;
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=Color.FromArgb(60,13,45);
            b.AutoEllipsis=true;b.UseMnemonic=false;
            hints.SetToolTip(b,hint);b.Click+=(_,_)=>click();
        }
        Style(back,"←","Kembali",()=>{if(web.CanGoBack)web.GoBack();});
        Style(next,"→","Maju",()=>{if(web.CanGoForward)web.GoForward();});
        back.Font=next.Font=new Font("Segoe UI Symbol",12);
        back.Enabled=next.Enabled=false;
        Style(go,"Buka","Buka alamat",()=>Go(address.Text));
        Style(fileLink,File.Exists(entry)?Path.GetFileName(entry):"Buka HTML…","Preview HTML aktif",()=>{if(File.Exists(currentHtml))OpenHtml(currentHtml);else ChooseFile();});
        Style(serverLink,"localhost:4173","Buka server lokal",()=>Go(serverLink.Text));
        Style(browse,"Lainnya ▾","File dan server lokal",MenuPages);
        fileLink.ForeColor=Color.FromArgb(129,212,250);
        serverLink.ForeColor=Color.FromArgb(138,226,52);
        address.AccessibleName="Alamat web atau file HTML";
        address.PlaceholderText="localhost:5173 atau https://…";
        address.BackColor=Color.FromArgb(27,6,21);address.ForeColor=ink;
        address.BorderStyle=BorderStyle.FixedSingle;address.Font=new Font("Segoe UI",10);
        address.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Go(address.Text);}
            if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;web.Focus();UpdateAddress();}
        };
        address.Enter+=(_,_)=>BeginInvoke(()=>address.SelectAll());
        hints.SetToolTip(refresh,"Muat ulang");hints.SetToolTip(fold,"Lipat preview");hints.SetToolTip(close,"Tutup preview");
        hints.SetToolTip(pick,"Pilih elemen atau Alt + klik");
        title.Font=new Font("Segoe UI",9,FontStyle.Bold);
        FindServer();
    }
    void LayoutBrowser(int w){
        back.SetBounds(U(10),U(43),U(30),U(28));next.SetBounds(U(42),U(43),U(30),U(28));
        address.SetBounds(U(112),U(44),Math.Max(40,w-U(181)),U(27));
        go.SetBounds(w-U(63),U(43),U(53),U(28));
        int width=Math.Max(U(55),Math.Min(U(154),w-U(335)));
        folderButton.SetBounds(U(10),U(78),U(100),U(28));
        fileLink.SetBounds(U(115),U(78),width,U(28));
        serverLink.SetBounds(U(120)+width,U(78),Math.Min(U(134),w-U(214)-width),U(28));
        browse.SetBounds(w-U(90),U(78),U(80),U(28));
    }
    int[] Ports(){
        try{
            var active=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(e=>e.Port).ToHashSet();
            return new[]{4173,5173,3000,3001,4321,4200,5500,8000,8080,8081,8888,5174,5175,4000,5000,5001,9000}.Where(active.Contains).ToArray();
        }catch{return Array.Empty<int>();}
    }
    void FindServer(){
        var p=Ports().FirstOrDefault();
        serverLink.Text=p>0?"localhost:"+p:"Alamat lokal…";
        hints.SetToolTip(serverLink,p>0?"Buka http://localhost:"+p:"Masukkan alamat server di kolom URL");
    }
    void MenuPages(){
        var popup=new ContextMenuStrip{ShowImageMargin=false};
        popup.Items.Add("Buka file HTML…",null,(_,_)=>{
            using var dlg=new OpenFileDialog{InitialDirectory=project,Filter="Halaman web|*.html;*.htm"};
            if(dlg.ShowDialog(this)==DialogResult.OK)OpenHtml(dlg.FileName);
        });
        foreach(var port in Ports())popup.Items.Add("http://localhost:"+port,null,(_,_)=>Go("localhost:"+port));
        popup.Items.Add(new ToolStripSeparator());
        foreach(var path in Pages().Take(25)){
            popup.Items.Add(Path.GetRelativePath(project,path).Replace("&","&&"),null,(_,_)=>OpenHtml(path));
        }
        popup.Closed+=(_,_)=>BeginInvoke(()=>popup.Dispose());
        popup.Show(browse,0,browse.Height);
    }
    IEnumerable<string> Pages(){
        var pages=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(File.Exists(entry))pages.Add(entry);
        var parent=Path.GetFullPath(Path.Combine(project,"..","index.html"));
        if(project==Directory.GetCurrentDirectory()){
            if(File.Exists(parent))pages.Add(parent);
            if(Html(lastTab)&&lastTab==Path.GetFileName(lastTab)){
                string candidate=Path.Combine(Path.GetDirectoryName(parent)!,lastTab);
                if(File.Exists(candidate))pages.Add(candidate);
            }
        }
        var queue=new Queue<(string dir,int depth)>();queue.Enqueue((project,0));
        int budget=160;
        while(queue.Count>0 && budget-->0){
            var (dir,depth)=queue.Dequeue();
            try{
                foreach(var f in Directory.EnumerateFiles(dir,"*.htm*").Where(Html))pages.Add(f);
                if(depth>=4)continue;
                foreach(var d in Directory.EnumerateDirectories(dir)){
                    var name=Path.GetFileName(d);
                    if(name.StartsWith(".")||name is "node_modules" or "target" or "venv" or "obj" or "bin" or "vendor" or "dist" or "build" ||File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint))continue;
                    queue.Enqueue((d,depth+1));
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return pages;
    }
    void FollowEditor(){
        if(++checks%65==0)FindServer();
        if(checks%3!=0||web.CoreWebView2==null)return;
        var tab=ActiveTab();
        if(tab==lastTab)return;
        lastTab=tab;
        if(!Html(tab))return;
        var found=Pages().Where(f=>Path.GetFileName(f).Equals(tab,StringComparison.OrdinalIgnoreCase)).ToList();
        if(found.Count==0)return;
        var page=found.FirstOrDefault(f=>f==entry)
            ??found.FirstOrDefault(f=>Path.GetDirectoryName(f)==project)
            ??found.FirstOrDefault(f=>Path.GetDirectoryName(f)==Path.GetDirectoryName(currentHtml))
            ??found.FirstOrDefault(f=>Path.GetDirectoryName(f)==Path.GetDirectoryName(entry));
        if(found.Count>1 && page==null){status.Text="Nama file sama. Pilih dari Lainnya atau tekan Ctrl+Alt+P.";return;}
        page??=found[0];
        Fold(false);OpenEditorPage(page);
    }
    void OpenHtml(string file){
        if(!File.Exists(file)||!Html(file)){status.Text="File HTML tidak ditemukan.";return;}
        NavigateTab(active,file);
    }
    void Go(string input){
        try{
            var value=input.Trim().Trim('"');
            if(string.IsNullOrEmpty(value)||value=="Alamat lokal…"){address.Focus();address.SelectAll();return;}

            if(!value.Contains("://") && Html(value)){
                string path=Path.GetFullPath(value,project);
                if(File.Exists(path)){OpenHtml(path);return;}
                if(value==Path.GetFileName(currentHtml)){OpenHtml(currentHtml);return;}
            }
            if(!value.Contains("://"))value=(System.Text.RegularExpressions.Regex.IsMatch(value,@"^(localhost|127\.0\.0\.1|\[::1\])([:/?#]|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)?"http://":"https://")+value;
            if(!WebUrl(value)){status.Text="Gunakan alamat HTTP atau HTTPS.";return;}
            NavigateTab(active,new Uri(value).AbsoluteUri);
        }catch(Exception){status.Text="Alamat tidak valid.";}
    }
    void UpdateAddress(){
        var core=web.CoreWebView2;
        if(core==null||AtHome)return;
        back.Enabled=core.CanGoBack;next.Enabled=core.CanGoForward;
        var file=LocalFile(core.Source);
        if(!address.Focused||address.Text==active.LastAddress)address.Text=file??core.Source;
        active.LastAddress=file??core.Source;
        title.Text="Preview   /   "+(file==null?(Uri.TryCreate(core.Source,UriKind.Absolute,out var uri)?uri.Host:"Web"):Path.GetFileName(file));
        if(file!=null&&Html(file)&&File.Exists(file)&&watcher!=null){
            watcher.Path=Path.GetDirectoryName(file)!;
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==(Keys.Control|Keys.Alt|Keys.A)){FocusChat();return true;}
        if(key==(Keys.Control|Keys.T)){NewTab("");return true;}
        if(key==(Keys.Control|Keys.W)){CloseTab(active);return true;}
        if(key==(Keys.Control|Keys.Tab)){SelectPage(pages[(pages.IndexOf(active)+1)%pages.Count]);return true;}
        if(key==(Keys.Control|Keys.Shift|Keys.T)){ReopenTab();return true;}
        if(key==(Keys.Control|Keys.O)){ChooseFolder();return true;}
        if(key==(Keys.Control|Keys.L)){address.Focus();address.SelectAll();return true;}
        if(key==Keys.F5&&!AtHome&&active.Initialized){web.Reload();return true;}
        if(key==(Keys.Control|Keys.Alt|Keys.P)){Fold(!folded);return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
