using System.Runtime.InteropServices;
using System.Text.Json;

// Zed draws its dock in the editor surface. Read only the saved layout, never
// terminal contents or commands. Do not hold a transaction between checks.
sealed class DockLayout : IDisposable {
    const string Library="winsqlite3.dll";
    const int ReadOnly=1;
    delegate int Row(IntPtr context,int count,IntPtr values,IntPtr names);
    [DllImport(Library)] static extern int sqlite3_open_v2(
        [MarshalAs(UnmanagedType.LPUTF8Str)]string path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Library)] static extern int sqlite3_exec(IntPtr db,
        [MarshalAs(UnmanagedType.LPUTF8Str)]string sql,Row callback,IntPtr context,IntPtr error);
    [DllImport(Library)] static extern int sqlite3_close(IntPtr db);
    const string Query="""
        SELECT w.paths, w.bottom_dock_visible, w.bottom_dock_zoom, s.value
        FROM workspaces w LEFT JOIN scoped_kv_store s
          ON s.namespace='dock_panel_size'
         AND s.key=w.workspace_id || ':' || w.bottom_dock_active_panel
        WHERE w.paths IS NOT NULL AND w.remote_connection_id IS NULL
        ORDER BY w.timestamp DESC LIMIT 40
        """;
    static string Field(IntPtr values,int index)=>
        Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(values,index*IntPtr.Size))??"";
    static int SavedHeight(string json){
        if(json.Length>0){
            try{
                using var doc=JsonDocument.Parse(json);
                if(doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("size",out var s)
                    &&s.ValueKind==JsonValueKind.Number&&s.TryGetDouble(out double h)&&h is >0 and <20000)
                    return (int)Math.Round(h);
            }catch(JsonException){}
        }
        return 320;
    }
    IntPtr db;
    long nextCheck;
    string lastProject,lastVersion;
    public int Height {get;private set;}=320;
    public bool Zoomed {get;private set;}
    public string[] Folders {get;private set;}=[];
    public void Update(string title){
        long now=Environment.TickCount64;
        if(now<nextCheck)return;
        nextCheck=now+300;
        try{
            if(db==0){
                string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Zed","db","0-stable","db.sqlite");
                if(!File.Exists(file)||sqlite3_open_v2(file,out db,ReadOnly,0)!=0){
                    Dispose();nextCheck=now+5000;return;
                }
            }
            string project=title.Split(" — ")[0].Trim().TrimEnd('*').Trim();
            string version=null;
            if(sqlite3_exec(db,"PRAGMA data_version",(_,_,v,_)=>{version=Field(v,0);return 0;},0,0)!=0)return;
            if(project==lastProject&&version==lastVersion)return;
            var roots=project.Split(", ").Order(StringComparer.OrdinalIgnoreCase).ToArray();
            bool matched=false,zoomed=false;
            string[] folders=[];
            int height=320;
            int ReadRow(IntPtr ctx,int n,IntPtr v,IntPtr names){
                if(matched||n!=4)return 0;
                var paths=Field(v,0).Split('\n').Select(p=>Path.GetFileName(p.TrimEnd('\\','/')));
                if(!paths.Order(StringComparer.OrdinalIgnoreCase).SequenceEqual(roots,StringComparer.OrdinalIgnoreCase))return 0;
                matched=true;
                folders=Field(v,0).Split('\n',StringSplitOptions.RemoveEmptyEntries);
                height=Field(v,1)=="1"?SavedHeight(Field(v,3)):0;
                zoomed=height>0&&Field(v,2)=="1";
                return 0;
            }
            if(sqlite3_exec(db,Query,ReadRow,0,0)!=0){nextCheck=now+5000;return;}
            Height=height;Zoomed=zoomed;
            Folders=folders;
            lastProject=project;lastVersion=version;
        }catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){
            nextCheck=long.MaxValue;
        }
    }
    public void Dispose(){
        if(db!=0){sqlite3_close(db);db=0;}
    }
}
