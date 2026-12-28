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
    readonly TranslateTransform remainder=new TranslateTransform();
    const double TurnTime=.20, RampTime=.36;
    // Integral of a raised cosine velocity ramp. Keep travelling through both turns.
    static double Travel(double time,double length){
        double t=Fit(time,0,length),tail=Math.Min(t,length-t);
        double d=tail<RampTime?.5*(tail-RampTime/Math.PI*Math.Sin(tail*Math.PI/RampTime)):tail-RampTime*.5;
        double p=d/(length-RampTime);
        return t<length*.5?p:1-p;
    }
    static readonly double[] FootTimes={0,.092,.212,.344,.468,.584,.715,.862};
    // Match the body lean to the current drawing. Between drawings the compositor
    // can translate the existing surface without rasterizing a new shadow.
    void TravelPose(BitmapSource next,double angle){
        if(dragon.Source==next)return;
        if(action==Act.Fly)ShowDrawing(next,.9,.953);
        else ShowDrawing(next,.93,.965);
        tilt.Angle=angle;
    }
    void WalkFrame(double progress,double edge){
        opt.Y=oy;
        if(edge<TurnTime){
            Transition((int)Fit(edge*4/TurnTime,0,3));
            tilt.Angle=0;
            return;
        }
        // Lock footfalls to travelled distance so slowing down also shortens the last swing.
        double margin=Travel(TurnTime,duration);
        double phase=Fit((progress-margin)/(1-2*margin),0,1)*strides*2;
        int step=(int)phase;
        double u=phase-step;
        int index=0;
        while(index<7 && u>=FootTimes[index+1])index++;
        var sprite=cycles[(step%2)*8+index];
        double lift=Math.Sin(Math.PI*u);
        opt.Y-=Sizes[opt.Size]*.016*lift*lift;
        // The heading transform already mirrors local rotation when walking left.
        TravelPose(sprite,1.15*Math.Sin(Math.PI*phase)+.42*Math.Sin(2*Math.PI*u));
    }
    void FlyFrame(double progress,double edge){
        double t=Fit(age/duration,0,1);
        double arc=Math.Min(66,Math.Min(oy,oy+dy)-limits.Top);
        double lift=Math.Sin(Math.PI*t);
        double cruise=duration-2*TurnTime;
        double phase=Fit((age-TurnTime)/cruise,0,1)*Math.Max(2,Math.Round(cruise*1.75));
        double wing=2*Math.PI*phase;
        // Downstroke leads body lift. Fade the oscillation at takeoff and touchdown.
        double amplitude=Math.Min(arc*.14,Sizes[opt.Size]*.018);
        opt.Y=oy+dy*progress-lift*lift*(arc-amplitude*Math.Cos(wing));
        double pitch=lift*(2.4*(2*t-1)+1.5*dy/130-.85*lift*Math.Sin(wing));
        if(edge<TurnTime){
            TravelPose(turn[4+(int)Fit(edge*4/TurnTime,0,3)],pitch);
            return;
        }
        // Spend less time on the near-identical poses across the wrap.
        double stroke=phase+.14*Math.Sin(wing)/(2*Math.PI);
        int index=16+(int)(stroke*16)%16;
        TravelPose(cycles[index],pitch);
    }
    double Seconds { get{return clock.Elapsed.TotalSeconds;} }

    void LoadActions(){
        ((TransformGroup)dragon.RenderTransform).Children.Add(headingScale);
        ((TransformGroup)dragon.RenderTransform).Children.Add(remainder);
        for(int i=8;i<12;i++)poses[i]=Sprite("s"+i);
        for(int i=0;i<cycles.Length;i++)cycles[i]=Sprite("c"+i);
        for(int i=0;i<turn.Length;i++)turn[i]=Sprite("t"+i);
        holdTimer.Tick+=delegate{holdTimer.Stop();previous=Seconds;age=duration-.32;CompositionTarget.Rendering+=RenderMotion;};
        SourceInitialized+=delegate{native=new System.Windows.Interop.WindowInteropHelper(this).Handle;};
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=delegate{
            if(!preview && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(delegate{StopAction();Place();}));
        };
    }
    TimeSpan lastMotionRender=TimeSpan.MinValue;
    void RenderMotion(object sender,EventArgs e){
        var stamp=((RenderingEventArgs)e).RenderingTime;
        if(stamp==lastMotionRender)return;
        lastMotionRender=stamp;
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
        double px=(opt.X-anchorX)*dpi,py=(opt.Y-anchorY)*dpi;
        int x=(int)Math.Round(px),y=(int)Math.Round(py);
        if(action==Act.Walk || action==Act.Fly){
            // Preserve fractional motion at takeoff and landing. At cruising speed
            // whole-pixel moves reuse the window surface between drawings.
            bool slow=Math.Min(age,duration-age)<TurnTime;
            remainder.X=slow?(px-x)/dpi:0;
            remainder.Y=slow?(py-y)/dpi:0;
        }
        if(x==lastX && y==lastY)return;
        if(SetWindowPos(native,IntPtr.Zero,x,y,0,0,0x0015)){lastX=x;lastY=y;}
    }
    void Transition(int n){ShowDrawing(turn[n],.93,.96);}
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
        ShowDrawing(poses[n],.93,.96);
    }
    void StartAction(Act kind,bool requested){
        StopAction();
        bool hadBubble=Speaking;
        Dismiss();
        if(hadBubble)Place();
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
        if(kind==Act.Walk || kind==Act.Fly){
            headingScale.ScaleX=sign;
            duration+=2*TurnTime;
        }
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
            double progress=Travel(age,duration);
            opt.X=ox+dx*progress;
            if(action==Act.Fly)FlyFrame(progress,edge);
            else WalkFrame(progress,edge);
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
        remainder.X=remainder.Y=0;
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
    void TestTravel(){
        foreach(Act kind in new[]{Act.Walk,Act.Fly}){
            foreach(int hz in new[]{60,144}){
                StartAction(kind,true);
                double start=ox,finish=ox+dx,land=oy+dy;
                double last=start;
                int seen=0;
                for(int i=0;i<10*hz && action!=Act.Rest;i++){
                    StepAction(1.0/hz);
                    if((opt.X-last)*dx<-.0001 || Math.Abs(opt.X-last)>Math.Abs(dx)/(duration-RampTime)/hz+.001)
                        throw new Exception("移动不连续 "+kind);
                    if(age>=TurnTime*.6 && age<TurnTime && Math.Abs(opt.X-start)<.01)
                        throw new Exception("转身原地停顿 "+kind);
                    int offset=kind==Act.Fly?16:0;
                    for(int j=0;j<16;j++)if(dragon.Source==cycles[offset+j])seen|=1<<j;
                    last=opt.X;
                }
                if(action!=Act.Rest || seen!=65535 || Math.Abs(opt.X-finish)>.001 || Math.Abs(opt.Y-land)>.001)
                    throw new Exception("移动帧或落点异常 "+kind+" "+hz);
            }
        }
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
        Place();TestTravel();
        opt.X=startX;opt.Y=startY;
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
