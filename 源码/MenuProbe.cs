using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;

sealed partial class Pet {
    ContextMenu probeMenu;
    string log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"results.txt");
    int changes, renders;
    List<double> gaps=new List<double>();
    double stamp;
    void Sample(object sender,EventArgs e){
        if(action==Act.Rest)return;
        if(stamp>0 && Seconds-stamp>.001)gaps.Add((Seconds-stamp)*1000);
        stamp=Seconds;renders++;
    }
    async void Probe(){
        try{
            TestServices();File.AppendAllText(log,"provider checks ok\n");
            await Task.Delay(350);Expand(false);
            SizeChanged+=delegate{changes++;};
            CompositionTarget.Rendering+=Sample;
            Popup();
            var sources=probeMenu.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="额度来源");
            if(sources.Items.Count!=3)throw new Exception("额度菜单缺失");
            probeMenu.IsOpen=false;
            PickSource(1);
            for(int i=0;i<250 && busy;i++)await Task.Delay(100);
            if(accounts!=null || info==null || !info.Fresh || amount[0].Text!=info.windows[0].Percent)
                throw new Exception("官方额度失败");
            File.AppendAllText(log,"official ok\n");
            PickSource(2);
            for(int i=0;i<40 && readingPlus;i++)await Task.Delay(50);
            if(Plus.Read()!=null && (accounts==null || duo.Visibility!=Visibility.Visible || info!=null))
                throw new Exception("Codex++ 额度失败");
            File.AppendAllText(log,"plus menu ok\n");
            PickSource(0);
            await Task.Delay(350);
            if(ValidPair(null)!=null || ValidPair(new Limit[0])!=null)throw new Exception("自动回退异常");
            Expand(false);
            opt.Toss=true;opt.Pin=false;
            CaptureArea();opt.X=work.Left+work.Width*.35;opt.Y=work.Top+work.Height*.54;Place();
            await Task.Delay(160);changes=0;
            holding=true;BeginDragSample();
            CompositionTarget.Rendering-=DragFrame;
            for(int i=1;i<=12;i++){
                await Task.Delay(15);
                UpdateDrag(grab+new Vector(i*22*dpi,-i*13*dpi),Seconds);
            }
            holding=false;moving=false;
            if(!TryThrow())throw new Exception("快速甩出未触发");
            double launch=Seconds,origin=opt.X;
            int count=0;
            while(action==Act.Throw && Seconds-launch<5){
                await Task.Delay(25);count++;
            }
            gaps.Sort();
            File.AppendAllText(log,string.Format("Throw elapsed={0:F2} frames={1} resizes={2} gap95={3:F1} end={4} dx={5:F0}\n",Seconds-launch,renders,changes,gaps.Count>0?gaps[(int)(gaps.Count*.95)]:0,action,opt.X-origin));
            if(count<2 || action!=Act.Sit || changes!=0 || Math.Abs(opt.Y-limits.Bottom)>1)throw new Exception("甩出回弹检查失败");
            StopAction();
            foreach(var kind in new[]{Act.Walk,Act.Fly,Act.Hop,Act.Sit}){
                Popup();
                var play=probeMenu.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="做个动作");
                play.IsSubmenuOpen=true;
                await Task.Delay(180);
                var item=(MenuItem)play.Items[(int)kind-1];
                var invoke=(IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke);
                double x0=opt.X,peak=0,start=Seconds;
                changes=renders=0;stamp=0;gaps.Clear();
                var proc=Process.GetCurrentProcess();
                double cpu=proc.TotalProcessorTime.TotalMilliseconds;
                invoke.Invoke();
                do{
                    await Task.Delay(40);
                    if(action==kind)peak=Math.Max(peak,age);
                }while((action!=Act.Rest || Seconds-start<.52) && Seconds-start<6);
                await Task.Delay(110);
                double elapsed=Seconds-start;
                proc.Refresh();gaps.Sort();
                File.AppendAllText(log,string.Format("{0} menu={1} elapsed={2:F2} played={3:F2} dt={4:F2} dx={5:F1} resizes={6} renders={7} gapMedian={8:F1} gap95={9:F1} CPUms={10:F0} WS={11:F0}MB\n",kind,inMenu,elapsed,peak,duration,opt.X-x0,changes,renders,gaps.Count>0?gaps[gaps.Count/2]:0,gaps.Count>0?gaps[(int)(gaps.Count*.95)]:0,proc.TotalProcessorTime.TotalMilliseconds-cpu,proc.WorkingSet64/1048576.0));
                if(peak<=0 || action!=Act.Rest || changes!=0)throw new Exception("动作未完整播放或中途调整窗口 "+kind);
                if(probeMenu.IsOpen)probeMenu.IsOpen=false;
            }
            Popup();
            var pick=probeMenu.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="点播表情包");
            ((IInvokeProvider)new MenuItemAutomationPeer(pick).GetPattern(PatternInterface.Invoke)).Invoke();
            await Task.Delay(550);
            if(gallery==null || !gallery.IsVisible || tiles.Any(x=>!x.IsVisible))throw new Exception("面板打开失败");
            int played=0;
            for(int n=0;n<26;n++){
                ((IInvokeProvider)new ButtonAutomationPeer(tiles[n]).GetPattern(PatternInterface.Invoke)).Invoke();
                double startAt=Seconds;
                while((reaction!=n || beat<(n<6?3:1)) && Seconds-startAt<2)await Task.Delay(35);
                if(!Speaking || reaction!=n || emoji.Source!=stickers[n] || gallery==null)
                    throw new Exception("点播失败 "+n);
                if(!propFrames.Skip(n*8).Take(8).Contains(dragon.Source))throw new Exception("道具失败 "+n);
                played++;
            }
            // Observe an entire two-character exit with the real dispatcher, then interrupt
            // another recovery as a user would by picking a different tile.
            opt.Face=5;
            double endBy=Seconds+9;
            bool sawTail=false;
            while(reaction>=0 && Seconds<endBy){
                if(recovery.Contains(dragon.Source))sawTail=true;
                await Task.Delay(32);
            }
            if(!sawTail || reaction>=0 || dragon.Source!=frames[5] || dragon.Width!=Sizes[opt.Size])
                throw new Exception("双人退场或固定表情恢复失败");
            Pick(3);
            endBy=Seconds+6;
            while(beat<=Gestures[3].Length && Seconds<endBy)await Task.Delay(25);
            if(!recovery.Contains(dragon.Source))throw new Exception("未进入收尾");
            Pick(0);
            endBy=Seconds+2;
            while(beat<=0 && Seconds<endBy)await Task.Delay(25);
            if(reaction!=0 || !propFrames.Take(8).Contains(dragon.Source))throw new Exception("收尾打断失败");
            Pick(25);
            await Task.Delay(95);
            if(reaction!=25 || beat>0 || !recovery.Contains(dragon.Source))throw new Exception("起手未播放");
            Dismiss();
            await Task.Delay(220);
            if(dragon.Width!=Sizes[opt.Size] || reactionTimer.IsEnabled || dragon.Source!=frames[5])throw new Exception("取消动作失败");
            File.AppendAllText(log,"return to fixed face, interruption and timer cleanup ok\n");
            File.AppendAllText(log,"after gallery WS="+(Process.GetCurrentProcess().WorkingSet64/1048576)+"MB private="+(Process.GetCurrentProcess().PrivateMemorySize64/1048576)+"MB\n");
            gallery.Close();
            File.AppendAllText(log,"gallery tested="+played+" closed="+(gallery==null)+"\n");
        }catch(Exception e){File.AppendAllText(log,e.ToString());}
        Application.Current.Shutdown();
    }
    [STAThread] public static void ProbeEntry(){
        var app=new Application();
        var win=new Pet(false);win.Loaded+=delegate{win.Probe();};app.Run(win);
    }
}
class Runner {
    [STAThread] public static void Main(){Pet.ProbeEntry();}
}
