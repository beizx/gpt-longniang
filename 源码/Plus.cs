using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

// Codex++ stores anonymous scopes. Do not open gateway.json or read login material.
internal static class Plus {
    const string Sqlite="winsqlite3.dll";
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr tail);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt,int column);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern double sqlite3_column_double(IntPtr stmt,int column);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    // Each MAX selects the corresponding row in SQLite. Weekly-only providers are excluded.
    const string Query=@"WITH recent AS (
      SELECT scope,minutes,max(observed) AS seen,reset,coalesce(used,-1) AS used FROM history_points
      WHERE minutes IN (300,10080) GROUP BY scope,minutes
    ), pair AS (
      SELECT scope FROM recent GROUP BY scope HAVING count(*)=2
      ORDER BY max(seen) DESC LIMIT 2
    )
    SELECT minutes,seen,reset,used FROM recent JOIN pair USING(scope)
    ORDER BY scope DESC,minutes";
    internal static Limit[] Read(){
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @".codex-session-delete\gateway-quota-history.sqlite3");
        if(!File.Exists(path))return null;
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try{
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0)return null;
            if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(Query+"\0"),-1,out stmt,IntPtr.Zero)!=0)return null;
            var rows=new Limit[4];
            for(int i=0;i<4;i++){
                if(sqlite3_step(stmt)!=100)return null;
                long seen=sqlite3_column_int64(stmt,1),reset=sqlite3_column_int64(stmt,2);
                double used=sqlite3_column_double(stmt,3);
                if(seen<=0 || seen>253402214400000L || !(used>=0 && used<=100))return null;
                rows[i]=new Limit{minutes=(int)sqlite3_column_int64(stmt,0),observed=seen,
                    remaining=100-used,resetsAt=reset/1000};
            }
            return rows;
        }catch(DllNotFoundException){return null;}catch(EntryPointNotFoundException){return null;}
        finally{
            if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }
}

sealed partial class Pet {
    Limit[] accounts;
    readonly Canvas duo=new Canvas();
    readonly Canvas single=new Canvas();
    bool readingPlus;
    DateTime nextPlus;
    Limit[] ValidPair(Limit[] pair){
        if(opt.QuotaSource==1 || pair==null || pair.Length!=4)return null;
        if(opt.QuotaSource==0 && pair.All(w=>w.observed<(DateTime.UtcNow-Snapshot.Epoch).TotalMilliseconds-900000 || w.Expired))return null;
        return pair;
    }
    void RefreshPlus(){
        if(readingPlus || preview || opt.QuotaSource==1)return;
        int version=sourceVersion;
        readingPlus=true;nextPlus=DateTime.Now.AddSeconds(10);
        Task.Run(new Func<Limit[]>(Plus.Read)).ContinueWith(result=>{
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate{
                if(version!=sourceVersion)return;
                readingPlus=false;
                accounts=ValidPair(result.IsFaulted?null:result.Result);
                Draw();
            }));
        });
    }
    static int ActiveAccount(Limit[] rows,Snapshot live){
        if(live==null || !live.Fresh)return -1;
        var week=live.windows.FirstOrDefault(w=>w.minutes==10080 && !w.Expired && w.resetsAt>0);
        if(week==null)return -1;
        bool a=rows[1].resetsAt==week.resetsAt,b=rows[3].resetsAt==week.resetsAt;
        return a==b?-1:a?0:1;
    }
    Limit[] CurrentLimits(int current){
        var values=(Limit[])accounts.Clone();
        if(current>=0){
            foreach(var w in info.windows){
                int n=2*current+(w.minutes==300?0:1);
                if(w.minutes==values[n].minutes && !w.Expired && info.observedAt>values[n].observed)
                    values[n]=new Limit{minutes=w.minutes,remaining=w.remaining,resetsAt=w.resetsAt,observed=info.observedAt};
            }
        }
        return values;
    }
    void ShowPair(){
        int current=ActiveAccount(accounts,info);
        var values=CurrentLimits(current);
        var now=DateTime.Now;
        string key="pair"+current+busy+now.ToString("yyyyMMddHHmm")+string.Join("|",values.Select(w=>w.Percent+w.observed+w.resetsAt));
        if(key==lastRender)return;
        lastRender=key;
        single.Visibility=Visibility.Collapsed;duo.Visibility=Visibility.Visible;
        duo.Children.Clear();
        heading.Text="Codex++  ·  剩余额度";
        var compact=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        var tips=new string[2];
        bool old=false;
        for(int i=0;i<2;i++){
            int y=i*54;
            string id=i==0?"A":"B";
            var marker=Box(i==0?"#EBE2FF":"#D7F5F0",10);
            var tag=Label(id,13,ColorsByLimit[i],true);tag.HorizontalAlignment=HorizontalAlignment.Center;
            marker.Child=tag;At(duo,marker,0,y+2,30,25);
            At(duo,Label(current==i?"当前":"账号",10,Muted),4,y+29,30);
            var mini=new StackPanel{Orientation=Orientation.Horizontal,Height=15};
            mini.Children.Add(Label(id+(current==i?"•":" "),11,ColorsByLimit[i],true));
            tips[i]=id+(current==i?" 当前":"");
            for(int j=0;j<2;j++){
                var w=values[2*i+j];
                var seen=Snapshot.Epoch.AddMilliseconds(w.observed).ToLocalTime();
                var age=(now-seen).TotalMinutes;
                bool stale=age>15 || age< -1;
                old|=stale;
                bool ok=!w.Expired && w.resetsAt>0 && age<1440 && age>=-1;
                string pct=ok?w.Percent:"—";
                string color=(!ok || stale)?Muted:w.remaining<=15?"#CC4564":ColorsByLimit[i];
                int x=40+102*j;
                At(duo,Label(j==0?"5 小时":"每周",11,Muted),x,y+3,42);
                var val=Label(pct,14,color,true);val.TextAlignment=TextAlignment.Right;
                At(duo,val,x+43,y,49);
                At(duo,Box("#EAE6F5",3),x,y+22,92,5);
                if(ok && w.remaining>0)At(duo,Box(color,3),x,y+22,92*w.remaining.Value/100,5);
                string reset=ok?w.Reset.ToString(j==0?"HH:mm":"MM/dd HH:mm")+" 重置":"待更新";
                var caption=Label(reset,10,Muted);caption.ToolTip="记录于 "+seen.ToString("MM/dd HH:mm:ss");
                At(duo,caption,x,y+29,99);
                var cell=Label((j==0?"  5h ":" 周 ")+pct,11,color,true);
                cell.Width=57;mini.Children.Add(cell);
                tips[i]+="  "+w.ShortName+" "+pct+" ("+seen.ToString("HH:mm")+")";
            }
            compact.Children.Add(mini);
        }
        badge.Child=compact;badge.ToolTip=string.Join("\n",tips)+"\n括号内为记录时间，灰色表示缓存";
        tray.Text="GPT龙娘 · "+string.Join("  ",tips.Select(t=>System.Text.RegularExpressions.Regex.Replace(t,@" \([0-9:]+\)","")));
        status.Text=busy?"正在刷新…":(old?"灰色为缓存  ":"更新  ")+string.Join("   ",new[]{"A","B"}.Select((s,i)=>s+" "+
            Snapshot.Epoch.AddMilliseconds(Math.Min(values[i*2].observed,values[i*2+1].observed)).ToLocalTime().ToString("HH:mm")));
    }
}
