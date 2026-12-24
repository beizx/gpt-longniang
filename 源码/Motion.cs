using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

sealed partial class Pet {
    enum Act { Rest, Walk, Fly, Hop, Sit, Throw }
    Act action;
    readonly BitmapSource[] turn=new BitmapSource[12];
    readonly DispatcherTimer holdTimer=new DispatcherTimer();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    IntPtr native;
    double anchorX,anchorY; int lastX,lastY;
    readonly BitmapSource[] cycles=new BitmapSource[32];
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly BitmapSource[] poses=new BitmapSource[12];
    readonly ScaleTransform headingScale=new ScaleTransform();
    DateTime nextWalk=DateTime.Now.AddSeconds(10);
    Rect work,limits;
    bool inMenu, manual;
    int turns;
    double ox,oy,dx,dy,age,duration,previous,velX,velY;
    double sampleTime,prevX,prevY;
    int strides;
    // Nonuniform key times keep the weight on the supporting boot through toe-off.
    static readonly double[] FootTimes={0,.105,.235,.355,.465,.55,.665,.835};
    void WalkFrame(double t){
        const double ramp=.115;
        double tail=Math.Min(t,1-t);
        double d=tail<ramp?.5*(tail-ramp/Math.PI*Math.Sin(tail*Math.PI/ramp)):tail-ramp*.5;
        double progress=t<.5?d/(1-ramp):1-d/(1-ramp);
        double phase=progress*strides*2;
        int step=(int)phase;
        double u=phase-step;
        int index=0;
        while(index<7 && u>=FootTimes[index+1])index++;
        var sprite=cycles[(step%2)*8+index];
        if(dragon.Source!=sprite)dragon.Source=sprite;
        double size=Sizes[opt.Size];
        double lift=Math.Sin(Math.PI*u);
        double sway=Math.Sin(Math.PI*phase);
        opt.X=ox+dx*progress;
        opt.Y=oy-size*.021*lift*lift;
        // The step's weight shifts over the planted leg before the free foot swings.
        tilt.Angle=headingScale.ScaleX*(1.25*sway+.55*Math.Sin(2*Math.PI*u));
    }
    double Seconds { get{return clock.Elapsed.TotalSeconds;} }

    void LoadActions(){
        ((TransformGroup)dragon.RenderTransform).Children.Add(headingScale);
        var landing=Atlas("moves");
        for(int i=8;i<12;i++)poses[i]=Cell(landing,362*(i%4)+6,722,350);
        for(int set=0;set<2;set++){
            var atlas=Atlas(set==0?"walk16":"fly16");
            for(int i=0;i<16;i++){
                int col=i%4,row=i/4;
                int x=new[]{0,313,627,940}[col]+(set==0?4:3);
                int y=(set==0?new[]{3,317,631,942}:new[]{12,324,639,951})[row];
                // Only fly16 has a diffuse backdrop. Filter once when caching frames.
                cycles[set*16+i]=set==0?Cell(atlas,x,y,304):Cell(atlas,x,y,298,matte:80);
            }
        }
        var transitions=Atlas("transitions");
        for(int i=0;i<12;i++){
            int x=new[]{35,394,734,1086}[i%4];
            if(i==5)x=375;
            turn[i]=Cell(transitions,x,new[]{9,372,727}[i/4],350);
        }
        holdTimer.Tick+=delegate{holdTimer.Stop();previous=Seconds;age=duration-.32;CompositionTarget.Rendering+=RenderMotion;};
        SourceInitialized+=delegate{native=new System.Windows.Interop.WindowInteropHelper(this).Handle;};
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=delegate{
            if(!preview && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(delegate{StopAction();Place();}));
        };
    }
    void RenderMotion(object sender,EventArgs e){
        if(!IsVisible || holding || inMenu || (!manual && NearPointer())){StopAction();return;}
        double now=Seconds;
        if(now-previous<.001)return;
        double dt=Fit(now-previous,0,.065);previous=now;
        StepAction(dt);
    }
    // Move the existing layered window atomically without allocating a new backing surface.
    void MoveSprite(){
        opt.X=Fit(opt.X,limits.Left,limits.Right);
        opt.Y=Fit(opt.Y,limits.Top,limits.Bottom);
        if(preview || native==IntPtr.Zero)return;
        int x=(int)Math.Round((opt.X-anchorX)*dpi),y=(int)Math.Round((opt.Y-anchorY)*dpi);
        if(x==lastX && y==lastY)return;
        if(SetWindowPos(native,IntPtr.Zero,x,y,0,0,0x0015)){lastX=x;lastY=y;}
    }
    void Transition(int n){if(dragon.Source!=turn[n])dragon.Source=turn[n];}
    bool NearPointer(){
        var m=Forms.Cursor.Position;
        double r=Sizes[opt.Size]*.5+32;
        return Math.Abs(m.X/dpi-opt.X)<r && Math.Abs(m.Y/dpi-opt.Y)<r+18;
    }
    void RoamTick(DateTime now){
        if(gallery!=null || !opt.Roam || !IsVisible || action!=Act.Rest || now<nextWalk || inMenu || holding ||
           card.Visibility==Visibility.Visible || now<faceUntil || NearPointer())return;
        int roll=Dice.Next(100);
        StartAction(turns==0?Act.Walk:turns==1?Act.Fly:roll<42?Act.Walk:roll<74?Act.Fly:roll<92?Act.Hop:Act.Sit,false);
        turns++;
    }
    void Frame(int n){
        if(dragon.Source!=poses[n])dragon.Source=poses[n];
    }
    void StartAction(Act kind,bool requested){
        StopAction();
        Dismiss();
        manual=requested;
        CaptureArea();
        if(limits.IsEmpty)return;
        Expand(false);
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        action=kind;age=0;
        ox=opt.X;oy=opt.Y;
        int sign=Dice.Next(2)*2-1;
        double range=kind==Act.Fly?Dice.Next(205,420):Dice.Next(112,252);
        if(ox+range*sign<limits.Left || ox+range*sign>limits.Right)
            sign=ox>limits.Left+limits.Width/2?-1:1;
        dx=Fit(ox+sign*range,limits.Left,limits.Right)-ox;
        dy=0;
        if(kind==Act.Fly){
            double vertical=Dice.Next(48,130)*(Dice.Next(2)*2-1);
            if(oy+vertical<limits.Top+50 || oy+vertical>limits.Bottom)vertical=-vertical;
            dy=Fit(oy+vertical,limits.Top,limits.Bottom)-oy;
        }
        strides=Math.Max(1,(int)Math.Round(Math.Abs(dx)/(Sizes[opt.Size]*.59)));
        duration=kind==Act.Walk?Math.Max(1.05,Math.Max(strides*.72,Math.Abs(dx)/Fit(Sizes[opt.Size]*.64,74,125))):
                 kind==Act.Fly?Math.Max(1.8,Math.Abs(dx)/145):kind==Act.Hop?1.3:kind==Act.Sit?3.2:5;
        if(kind==Act.Walk || kind==Act.Fly)headingScale.ScaleX=sign;
        if(kind==Act.Walk || kind==Act.Fly)duration+=.48;
        CaptureAnchor();
        previous=Seconds;
        StepAction(0);
        if(!preview)CompositionTarget.Rendering+=RenderMotion;
    }
    void StepAction(double dt){
        if(action==Act.Rest)return;
        age+=dt;
        double edge=Math.Min(age,duration-age);
        if(action==Act.Walk || action==Act.Fly){
            bool fly=action==Act.Fly;
            double t=Fit((age-.24)/(duration-.48),0,1);
            if(fly){
                const double ramp=.10;
                double p=(t<ramp?t*t/(2*ramp):t>1-ramp?1-ramp-(1-t)*(1-t)/(2*ramp):t-ramp/2)/(1-ramp);
                opt.X=ox+dx*p;opt.Y=oy+dy*p;
            }else if(edge<.24){
                opt.X=ox+(t>=1?dx:0);opt.Y=oy;
            }
            if(edge<.24){
                int step=(int)Fit(edge/.06,0,3);
                Transition(fly?4+step:step);
                if(!fly)tilt.Angle=0;
            }else if(!fly){
                WalkFrame(t);
            }else{
                double wingPhase=t*Math.Max(2,Math.Round((duration-.48)*1.75));
                int index=16+(int)(wingPhase*16)%16;
                if(dragon.Source!=cycles[index])dragon.Source=cycles[index];
                double arc=Math.Min(66,Math.Min(oy,oy+dy)-limits.Top);
                opt.Y-=Math.Pow(Math.Sin(Math.PI*t),2)*(arc+3*Math.Sin(wingPhase*Math.PI*2));
            }
        }else if(action==Act.Hop){
            double phase=Fit((age-.24)/.82,0,1);
            if(edge<.07)Transition(8);
            else if(edge<.17)Transition(9);
            else if(edge<.24)Frame(8);
            else if(edge<.35)Transition(10);
            else Frame(phase<.56?9:10);
            opt.Y=oy-4*phase*(1-phase)*Math.Min(95,oy-limits.Top);
        }else if(action==Act.Sit){
            if(edge<.09)Transition(8);
            else if(edge<.21)Transition(9);
            else if(edge<.31)Frame(8);
            else if(manual)Transition(11);
            else Frame(11);
            if(!preview && age>=.32 && duration-age>.36){
                CompositionTarget.Rendering-=RenderMotion;
                holdTimer.Interval=TimeSpan.FromSeconds(duration-age-.32);
                holdTimer.Start();
            }
        }else{
            // Integrate gravity in small steps. Each impact loses energy.
            while(dt>0){
                double h=Math.Min(.009,dt);dt-=h;
                velX*=Math.Exp(-.51*h);
                velY+=1750*h;
                opt.X+=velX*h;opt.Y+=velY*h;
                if(opt.X<limits.Left || opt.X>limits.Right){
                    opt.X=Fit(opt.X,limits.Left,limits.Right);velX*=-.57;
                }
                if(opt.Y<limits.Top){opt.Y=limits.Top;velY=Math.Abs(velY)*.45;}
                if(opt.Y>=limits.Bottom){
                    opt.Y=limits.Bottom;
                    if(velY<140){
                        action=Act.Sit;age=.24;duration=1.65;Frame(11);
                        break;
                    }
                    velY*=-.43;velX*=.68;
                }
            }
            if(action==Act.Throw){
                Frame(velY<0?9:10);
                tilt.Angle=Fit(velX*.009,-13,13);
            }else tilt.Angle=0;
        }
        MoveSprite();
        if(age>=duration)StopAction();
    }
    void StopAction(){
        if(action==Act.Rest)return;
        CompositionTarget.Rendering-=RenderMotion;
        holdTimer.Stop();
        if(action==Act.Hop || action==Act.Walk)opt.Y=oy;
        MoveSprite();
        action=Act.Rest;headingScale.ScaleX=1;tilt.Angle=0;
        nextWalk=DateTime.Now.AddSeconds(Dice.Next(12,26));
        nextFloat=DateTime.Now.AddSeconds(7);
        Choose();Save();
        if(opt.Pin && !preview && IsVisible)Expand(true);
    }
    void CaptureArea(){
        work=Area(Forms.Screen.PrimaryScreen);
        foreach(var screen in Forms.Screen.AllScreens){
            var r=Area(screen);
            if(r.Contains(opt.X,opt.Y)){work=r;break;}
        }
        double size=Sizes[opt.Size];
        limits=work;
        limits.Inflate(-Math.Max(82,size/2+5),-((size+(opt.Badge?34:0))/2+10));
    }
    void CaptureAnchor(){
        // WPF Left/Top may still reflect the preceding native window position.
        anchorX=Canvas.GetLeft(dragon)+dragon.Width*.5;
        anchorY=Canvas.GetTop(dragon)+(dragon.Height+(opt.Badge?34:0))*.5;
        lastX=lastY=int.MinValue;
    }
    static Point Pointer(){
        var p=Forms.Cursor.Position;
        return new Point(p.X,p.Y);
    }
    void BeginDragSample(){
        grab=Pointer();startX=opt.X;startY=opt.Y;
        CaptureArea();CaptureAnchor();
        sampleTime=Seconds;prevX=startX;prevY=startY;velX=velY=0;
        CompositionTarget.Rendering+=DragFrame;
    }
    void DragFrame(object sender,EventArgs e){
        if(holding)UpdateDrag(Pointer(),Seconds);
    }
    void UpdateDrag(Point cursor,double now){
        var delta=(cursor-grab)/dpi;
        if(!moving && delta.Length<4){sampleTime=now;return;}
        if(!moving){moving=true;Expand(false);}
        opt.X=startX+delta.X;opt.Y=startY+delta.Y;
        // Sample raw movement before clamping, so a fast flick at the edge still bounces.
        double dt=now-sampleTime;
        if(dt>=.004){
            double weight=1-Math.Exp(-dt/.026);
            velX+=((opt.X-prevX)/dt-velX)*weight;
            velY+=((opt.Y-prevY)/dt-velY)*weight;
            prevX=opt.X;prevY=opt.Y;sampleTime=now;
        }
        if(!work.Contains(opt.X,opt.Y)){
            var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)(opt.X*dpi),(int)(opt.Y*dpi)));
            var area=Area(screen);
            if(area!=work && area.Contains(opt.X,opt.Y))CaptureArea();
        }
        MoveSprite();
    }
    void EndDrag(bool released){
        CompositionTarget.Rendering-=DragFrame;
        if(released)UpdateDrag(Pointer(),Seconds);
        holding=false;
        if(dragon.IsMouseCaptured)dragon.ReleaseMouseCapture();
        Press(false);
        if(!moving){if(released)Touch();return;}
        moving=false;
        if(released && TryThrow())return;
        Place();Save();React(2,2);
        if(opt.Pin)Expand(true);
    }
    bool TryThrow(){
        double speed=Math.Sqrt(velX*velX+velY*velY);
        if(!opt.Toss || Seconds-sampleTime>.085 || speed<540)return false;
        double scale=Math.Min(.86,2150/speed);
        velX*=scale;velY*=scale;
        StartAction(Act.Throw,true);return action==Act.Throw;
    }
    void TestMotion(){
        for(int i=16;i<cycles.Length;i++){
            var frame=cycles[i];
            int side=frame.PixelWidth;
            var pixels=new byte[side*side*4];
            frame.CopyPixels(pixels,side*4,0);
            int solid=0;
            for(int n=0;n<side*side;n++){
                byte alpha=pixels[4*n+3];
                if(alpha==0)continue;
                if(n%side<4 || n%side>=side-4 || n/side<4 || n/side>=side-4)
                    throw new Exception("飞行帧边缘不透明 "+(i-16));
                if(alpha>=240)solid++;
            }
            if(solid<side*side/4)throw new Exception("飞行帧主体缺失 "+(i-16));
        }
        double x=opt.X,y=opt.Y;
        opt.X=320;opt.Y=360;startX=prevX=opt.X;startY=prevY=opt.Y;grab=new Point(0,0);
        CaptureArea();CaptureAnchor();
        sampleTime=Seconds;velX=velY=0;
        for(int j=1;j<=10;j++)UpdateDrag(new Point(j*3*dpi,0),sampleTime+.02);
        if(TryThrow())throw new Exception("慢拖误甩");
        UpdateDrag(new Point(100*dpi,0),sampleTime+.03);
        for(int j=0;j<8;j++)UpdateDrag(new Point(100*dpi,0),sampleTime+.02);
        if(TryThrow())throw new Exception("停住后误甩");
        moving=false;
        foreach(var screen in Forms.Screen.AllScreens){
            var area=Area(screen);
            foreach(Act a in new[]{Act.Walk,Act.Fly,Act.Hop,Act.Sit,Act.Throw}){
                opt.X=area.Left+area.Width*.6;opt.Y=area.Top+area.Height*.5;
                Place();double start=opt.X;
                velX=1450;velY=-1200;
                StartAction(a,true);
                for(int i=0;i<250 && action!=Act.Rest;i++){
                    StepAction(.04);
                    if(!limits.Contains(opt.X,opt.Y))throw new Exception("动作越界 "+a);
                }
                if(action!=Act.Rest || ((a==Act.Walk || a==Act.Fly) && Math.Abs(opt.X-start)<80)
                    || (a==Act.Throw && Math.Abs(opt.Y-limits.Bottom)>1))
                    throw new Exception("动作检查未通过 "+a);
            }
        }
        opt.X=x;opt.Y=y;Place();Expand(true);
    }
}
