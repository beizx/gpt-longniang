using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Web.Script.Serialization;

internal sealed class Limit {
    internal long observed;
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
    static string cached;
    static string Resolve(){
        if(File.Exists(cached))return cached;
        var env=Environment.GetEnvironmentVariable("CODEX_APP_RUNTIME_CLI_PATH");
        if(!string.IsNullOrEmpty(env) && Path.IsPathRooted(env) && Path.GetFileName(env).Equals("codex.exe",StringComparison.OrdinalIgnoreCase) && File.Exists(env))return cached=env;
        // Explorer and Startup shortcuts do not inherit the Codex developer shell's PATH.
        var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        if(File.Exists(ps)){
            var start=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -Command \"(Get-AppxPackage OpenAI.Codex | Select-Object -First 1).InstallLocation\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var p=Process.Start(start)){
                p.BeginErrorReadLine();
                if(!p.WaitForExit(7000))p.Kill();
                else{
                    string location=p.StandardOutput.ReadToEnd().Trim();
                    if(Path.IsPathRooted(location)){
                        string app=Path.Combine(location,@"app\resources\codex.exe");
                        if(File.Exists(app))return cached=app;
                    }
                }
            }
        }
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            string path=dir.Trim().Trim('"');
            if(!Path.IsPathRooted(path))continue;
            foreach(string suffix in new[]{@"codex.exe",@"node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\codex\codex.exe"}){
                string cli=Path.Combine(path,suffix);
                if(File.Exists(cli))return cached=cli;
            }
        }
        return null;
    }
    sealed class Window {
        public int windowDurationMins {get;set;}
        public double? usedPercent {get;set;}
        public long? resetsAt {get;set;}
    }
    sealed class Rates {
        public Window primary {get;set;}
        public Window secondary {get;set;}
        public string planType {get;set;}
    }
    sealed class Payload {public Rates rateLimits {get;set;}}
    sealed class Reply {public int? id {get;set;} public Payload result {get;set;}}
    static Snapshot FromRates(Rates limits){
        if(limits==null)return null;
        var windows=new[]{limits.primary,limits.secondary}.Where(w=>w!=null && w.usedPercent>=0 && w.windowDurationMins>0)
            .OrderBy(w=>w.windowDurationMins).Select(w=>new Limit{
                label=w.windowDurationMins==300?"5 小时":w.windowDurationMins==10080?"每周":
                    w.windowDurationMins%1440==0?w.windowDurationMins/1440+" 天":w.windowDurationMins+" 分钟",
                minutes=w.windowDurationMins,remaining=Math.Max(0,100-w.usedPercent.Value),resetsAt=w.resetsAt
            }).ToArray();
        return windows.Length==0?null:new Snapshot{ok=true,queryOk=true,windows=windows,
            planLabel=limits.planType,observedAt=(long)(DateTime.UtcNow-Snapshot.Epoch).TotalMilliseconds};
    }
    // Let the official client handle login, without reading or exporting credentials.
    public static Snapshot Query(){
        try{
            var cli=Resolve();
            if(cli==null)return null;
            var start=new ProcessStartInfo(cli,"app-server --listen stdio://"){
                WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true,
                StandardOutputEncoding=Encoding.UTF8,RedirectStandardError=true
            };
            using(var p=Process.Start(start)){
                try{
                    p.BeginErrorReadLine();
                    var json=new JavaScriptSerializer();
                    p.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"gpt_longniang\",\"title\":\"GPT Longniang\",\"version\":\"1.1.0\"}}}");
                    var clock=Stopwatch.StartNew();
                    while(clock.ElapsedMilliseconds<20000){
                        var read=p.StandardOutput.ReadLineAsync();
                        if(!read.Wait(Math.Max(1,20000-(int)clock.ElapsedMilliseconds)) || read.Result==null)break;
                        var reply=json.Deserialize<Reply>(read.Result);
                        if(reply==null || !reply.id.HasValue)continue;
                        if(reply.id==1){
                            p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
                            p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
                        }else if(reply.id==2)return reply.result==null?null:FromRates(reply.result.rateLimits);
                    }
                }finally{
                    if(!p.HasExited){
                        try{p.StandardInput.Close();}finally{if(!p.WaitForExit(1300))p.Kill();}
                    }
                }
            }
        }catch(Exception){return null;}
        return null;
    }
}
