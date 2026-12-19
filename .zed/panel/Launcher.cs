using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

partial class Preview {
    static string StateDir=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZedLocalPreview");
    delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visit,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    static string WindowTitle(IntPtr hwnd){
        var title=new StringBuilder(1024);
        GetWindowText(hwnd,title,title.Capacity);
        return title.ToString();
    }
    // Zed can host several workspaces in one process. Walk top-level windows in Z order.
    static IntPtr FindZed(){
        var ids=new HashSet<uint>();
        foreach(var process in Process.GetProcessesByName("Zed")){
            using(process)ids.Add((uint)process.Id);
        }
        IntPtr visible=0,minimized=0;
        EnumWindows((hwnd,_)=>{
            GetWindowThreadProcessId(hwnd,out uint pid);
            if(!ids.Contains(pid)||!IsWindowVisible(hwnd)||GetWindow(hwnd,4)!=0||WindowTitle(hwnd).Length==0)return true;
            if(IsIconic(hwnd)){if(minimized==0)minimized=hwnd;return true;}
            visible=hwnd;return false;
        },0);
        return visible!=0?visible:minimized;
    }
    static void RestoreLayout(IntPtr handle,bool cold){
        if(IsIconic(handle))ShowWindowAsync(handle,9);
        SetForegroundWindow(handle);
        // Wait for a restored workspace. Never type commands into the active editor.
        for(int i=0;i<40&&(GetForegroundWindow()!=handle||IsIconic(handle));i++)Thread.Sleep(50);
        if(cold)Thread.Sleep(1100);
        if(!PostZedAction(handle,Keys.F19))return;
        Thread.Sleep(120);
        if(!PostZedAction(handle,Keys.F16))return;
        Thread.Sleep(160);
        PostZedAction(handle,Keys.F20);
    }
    static void StartPanel(string[] args){
        Directory.CreateDirectory(StateDir);
        bool launch=args.Contains("--launch")||args.Length==0,standalone=args.Contains("--standalone");
        string root=Directory.GetCurrentDirectory();
        string last=Path.Combine(StateDir,"last-folder.txt");
        string zedDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Zed");
        var handle=FindZed();
        bool cold=handle==0;
        if(launch&&cold){
            var start=new ProcessStartInfo(Path.Combine(zedDir,"bin","zed.exe")){UseShellExecute=false,CreateNoWindow=true};
            using var cli=Process.Start(start);
            for(int i=0;i<160&&handle==0;i++){Thread.Sleep(125);handle=FindZed();}
        }
        if(handle==0){MessageBox.Show("Buka Zed terlebih dahulu.");return;}
        if(launch){
            RestoreLayout(handle,cold);
            // A restored window can appear before its workspace actions are registered.
            if(cold&&GetForegroundWindow()==handle){
                Thread.Sleep(750);
                if(GetForegroundWindow()==handle)RestoreLayout(handle,false);
            }
        }
        var title=WindowTitle(handle);
        var projectName=title.Split(" — ")[0].Split(", ")[0];
        var remembered=File.Exists(last)?File.ReadAllText(last).Trim():"";
        if(launch&&Directory.Exists(remembered)&&Path.GetFileName(remembered).Equals(projectName,StringComparison.OrdinalIgnoreCase))root=remembered;
        if(Directory.Exists(Environment.GetEnvironmentVariable("ZED_WORKTREE_ROOT")))root=Environment.GetEnvironmentVariable("ZED_WORKTREE_ROOT");
        string file=args.FirstOrDefault(a=>!a.StartsWith("--"))??Environment.GetEnvironmentVariable("ZED_FILE")??"";
        if(!File.Exists(file)||!Html(file))file="";
        else file=Path.GetFullPath(file);
        string key=@"Local\ZedLocalPreviewTabs_"+handle+(standalone?"_test":"");
        string request=Path.Combine(StateDir,"request-"+handle+(standalone?"-test":"")+".txt");
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,key,out bool first);
        using var done=new EventWaitHandle(false,EventResetMode.AutoReset,key+"_done");
        if(!first){
            File.WriteAllText(request,(launch?"show":"toggle")+"\n"+file);
            signal.Set();done.WaitOne(1500);return;
        }
        string tab=title.Split(" — ").Last().Trim().TrimEnd('*').Trim();
        if(file==""&&Html(tab)&&tab==Path.GetFileName(tab)){
            var possible=new List<string>{Path.Combine(root,tab)};
            if(root==Directory.GetCurrentDirectory())possible.Add(Path.GetFullPath(Path.Combine(root,"..",tab)));
            file=possible.FirstOrDefault(File.Exists)??"";
        }
        using var preview=new Preview(handle,signal,done,request,root,file);
        preview.keepEditorFocus=launch;
        if(standalone){preview.ShowInTaskbar=true;preview.Show();}
        else preview.Show(new OwnerRef(handle));
        Application.Run(preview);
    }
}
