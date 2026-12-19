using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Preview {
    static string StateDir=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZedLocalPreview");
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int command);
    static void EnsureAgenticLayout(Process target){
        if(target==null||target.MainWindowHandle==IntPtr.Zero)return;
        ShowWindow(target.MainWindowHandle,9);
        SetForegroundWindow(target.MainWindowHandle);
        Thread.Sleep(900);
        SendKeys.SendWait("^+p");
        Thread.Sleep(250);
        SendKeys.SendWait("workspace: use agentic layout");
        Thread.Sleep(250);
        SendKeys.SendWait("{ENTER}");
        Thread.Sleep(350);
    }
    static void StartPanel(string[] args){
        Directory.CreateDirectory(StateDir);
        bool launch=args.Contains("--launch"),standalone=!args.Contains("--overlay");
        string root=Directory.GetCurrentDirectory();
        string last=Path.Combine(StateDir,"last-folder.txt");
        if(launch&&File.Exists(last)&&Directory.Exists(File.ReadAllText(last)))root=File.ReadAllText(last);
        string zedDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Zed");
        Process FindZed()=>Process.GetProcessesByName("Zed").Where(p=>p.MainWindowHandle!=0)
            .OrderByDescending(p=>p.MainWindowHandle==GetForegroundWindow()).FirstOrDefault();
        var target=FindZed();
        if(launch){
            var start=new ProcessStartInfo(Path.Combine(zedDir,"bin","zed.exe")){UseShellExecute=false,CreateNoWindow=true};
            start.ArgumentList.Add("--add");start.ArgumentList.Add(root);
            Process.Start(start);
            for(int i=0;i<100&&target==null;i++){System.Threading.Thread.Sleep(150);target=FindZed();}
            EnsureAgenticLayout(target);
        }
        if(target==null){MessageBox.Show("Buka Zed terlebih dahulu.");return;}
        var handle=target.MainWindowHandle;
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
        string tab=target.MainWindowTitle.Split(" — ").Last().Trim().TrimEnd('*').Trim();
        if(file==""&&Html(tab)&&tab==Path.GetFileName(tab)){
            var possible=new List<string>{Path.Combine(root,tab)};
            if(root==Directory.GetCurrentDirectory())possible.Add(Path.GetFullPath(Path.Combine(root,"..",tab)));
            file=possible.FirstOrDefault(File.Exists)??"";
        }
        using var preview=new Preview(handle,signal,done,request,root,file,standalone);
        if(standalone){preview.Show();preview.Activate();preview.BringToFront();}
        else preview.Show(new OwnerRef(handle));
        Application.Run(preview);
    }
}
