using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Web.Script.Serialization;

internal sealed class Limit {
    public string label { get; set; }
    public int minutes { get; set; }
    public double? remaining { get; set; }
    public long? resetsAt { get; set; }

    public DateTime Reset {
        get {
            if (!resetsAt.HasValue || resetsAt <= 0 || resetsAt > 253402214400L) return DateTime.MaxValue;
            return Snapshot.Epoch.AddSeconds(resetsAt.Value).ToLocalTime();
        }
    }
    public bool Expired { get { return Reset <= DateTime.Now; } }
    public string Percent { get { return Expired ? "—" : remaining.Value.ToString("0")+"%"; } }
    public string ShortName {
        get { return minutes == 300 ? "5h" : minutes == 10080 ? "周" : minutes == 43200 ? "30天" : label; }
    }
    public string When {
        get {
            var t=Reset;
            if(t==DateTime.MaxValue) return "重置时间未知";
            if(Expired) return "重置中";
            return (t.Date==DateTime.Today ? "今天 " : t.Date==DateTime.Today.AddDays(1) ? "明天 " : t.ToString("MM/dd "))+t.ToString("HH:mm")+" 重置";
        }
    }
}

internal sealed class Snapshot {
    internal static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    public bool ok {get;set;}
    public bool queryOk {get;set;}
    public bool? accountVerified {get;set;}
    public bool clearPrevious {get;set;}
    public string planLabel {get;set;}
    public long observedAt {get;set;}
    public Limit[] windows {get;set;}
    public DateTime Time {get {return Epoch.AddMilliseconds(observedAt).ToLocalTime();}}
    public bool Fresh {get {return Math.Abs((DateTime.UtcNow-Time.ToUniversalTime()).TotalSeconds)<=180;}}
    internal static Snapshot Parse(string json) {
        var q=new JavaScriptSerializer().Deserialize<Snapshot>(json);
        if(q==null || !q.ok || !q.queryOk || q.clearPrevious || q.accountVerified==false ||
           q.windows==null || q.observedAt<=0 || q.observedAt>253402214400000L) return null;
        q.windows=q.windows.Where(w=>w!=null && w.remaining>=0 && w.remaining<=100 &&
                          !string.IsNullOrWhiteSpace(w.label)).OrderBy(w=>w.minutes).Take(2).ToArray();
        return q.windows.Length==0 ? null : q;
    }
}

internal static class Feed {
    internal static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string FileName=Path.Combine(Local,@"GPTNiangUsage\state\status.json");
    static readonly string Plugin=Path.Combine(Local,@"Programs\GPT-Niang\GPT娘额度挂件\gpt-niang-usage");
    internal static bool Installed {get {return File.Exists(Path.Combine(Plugin,@"runtime\control.mjs"));}}
    public static Snapshot Read() {
        try {
            using(var f=File.Open(FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(f,Encoding.UTF8))
                return f.Length>65536 ? null : Snapshot.Parse(reader.ReadToEnd());
        } catch {return null;}
    }
    // Use the installed plugin's single worker, including when the original widget is closed.
    public static bool Query() {
        try {
            var config=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(Plugin,"installation.json"))) as System.Collections.Generic.Dictionary<string,object>;
            string node=(string)config["nodePath"];
            if(!Installed || !Path.IsPathRooted(node) || !File.Exists(node) ||
               !string.Equals(Path.GetFileName(node),"node.exe",StringComparison.OrdinalIgnoreCase)) return false;
            var start=new ProcessStartInfo(node,"\""+Path.Combine(Plugin,@"runtime\control.mjs")+"\" query"){
                CreateNoWindow=true, UseShellExecute=false,WorkingDirectory=Plugin,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var p=Process.Start(start)){
                p.BeginOutputReadLine();p.BeginErrorReadLine();
                if(!p.WaitForExit(55000)){p.Kill();return false;}
                return p.ExitCode==0;
            }
        } catch {return false;}
    }
}
