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
            await Task.Delay(350);Expand(false);
            SizeChanged+=delegate{changes++;};
            CompositionTarget.Rendering+=Sample;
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
                if(n<6 && !propFrames.Skip(n*4).Take(4).Contains(dragon.Source))throw new Exception("道具失败 "+n);
                played++;
            }
            gallery.Close();
            File.AppendAllText(log,"gallery tested="+played+" closed="+(gallery==null)+"\\n");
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
