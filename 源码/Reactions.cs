using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

sealed partial class Pet {
    // Paired drawings from matching atlases. Each strip has eight distinct poses.
    static readonly string[] Gestures={
        "012345676543210","012345676543210","012345676567","012343454567",
        "0123234545432367","0123454323456765","0123454567","01234567","012345657","01234567654",
        "0123454567","012345671234567","012345676543210","01234567654","012345676543210",
        "01234567","0121234567","01234567654","0123567476","01234567654","0123454567",
        "01234567","01234567","01234567","012345654567","01234567"
    };
    readonly DispatcherTimer reactionTimer=new DispatcherTimer();
    readonly RotateTransform tilt=new RotateTransform();
    int reaction=-1,beat;
    readonly BitmapSource[] propFrames=new BitmapSource[26*8];
    static readonly int[][] PoseTimes={
        new[]{165,88,127,93,212,102,240,405,145,85,125,90,125,90,120}, // 比心
        new[]{190,105,128,123,202,105,260,620,125,97,157,100,120,100,133},
        new[]{195,130,245,154,171,98,240,315,140,125,225,810},
        new[]{235,145,220,144,260,130,110,121,150,253,347,795},
        new[]{228,93,96,84,90,95,123,85,115,90,163,91,98,100,228,640},
        new[]{155,93,131,112,125,117,118,117,126,112,115,112,255,480,145,164},
        new[]{190,130,108,89,177,105,142,140,295,775},
        new[]{290,320,268,315,410,460,660,1730},
        new[]{133,85,120,80,226,97,136,124,815},
        new[]{211,115,135,118,166,123,182,170,141,125,525},
        new[]{265,134,169,133,209,118,152,155,225,635},
        new[]{174,103,125,106,177,108,125,232,130,106,122,186,115,183,710},
        new[]{218,101,143,119,345,152,306,395,225,112,183,125,186,111,267},
        new[]{285,145,213,164,378,180,324,371,218,170,545},
        new[]{210,145,146,145,147,145,146,218,146,146,146,146,146,146,402},
        new[]{253,148,162,141,239,232,374,825},
        new[]{220,150,220,120,230,155,129,107,211,716},
        new[]{228,167,215,167,306,181,313,505,264,219,442},
        new[]{230,150,235,164,170,201,280,220,274,822},
        new[]{290,182,224,209,386,153,215,257,187,156,604},
        new[]{249,157,210,175,192,151,182,130,225,779},
        new[]{297,178,260,163,248,175,339,1063},
        new[]{222,122,169,153,228,167,374,719},
        new[]{301,265,276,227,410,260,380,1300},
        new[]{305,230,338,260,533,310,496,254,380,221,386,1287},
        new[]{560,315,455,340,565,369,741,1430}
    };
    static readonly System.Resources.ResourceManager sprites=new System.Resources.ResourceManager("sprites",typeof(Pet).Assembly);
    readonly WriteableBitmap[] buffers=new WriteableBitmap[14];
    int transitionSlot;
    BitmapSource Sprite(string key,int width=0,int slot=-1){
        using(var stream=sprites.GetStream(key,System.Globalization.CultureInfo.InvariantCulture)){
            if(width>0){
                // Dispose decoder and temporary surfaces as soon as WPF has its own pixels.
                using(var raw=new System.Drawing.Bitmap(stream)){
                    width=Math.Min(width,raw.Width);
                    int height=(int)Math.Round((double)raw.Height*width/raw.Width);
                    var format=System.Drawing.Imaging.PixelFormat.Format32bppPArgb;
                    using(var scaled=new System.Drawing.Bitmap(width,height,format)){
                        using(var g=System.Drawing.Graphics.FromImage(scaled)){
                            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                            g.DrawImage(raw,0,0,width,height);
                        }
                        var data=scaled.LockBits(new System.Drawing.Rectangle(0,0,width,height),System.Drawing.Imaging.ImageLockMode.ReadOnly,format);
                        try{
                            var frame=slot<0?null:buffers[slot];
                            if(frame==null || frame.PixelWidth!=width || frame.PixelHeight!=height){
                                frame=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
                                if(slot>=0)buffers[slot]=frame;
                            }
                            frame.WritePixels(new Int32Rect(0,0,width,height),data.Scan0,height*data.Stride,data.Stride);
                            if(slot<0)frame.Freeze();
                            return frame;
                        }finally{scaled.UnlockBits(data);}
                    }
                }
            }
            var image=new BitmapImage();
            image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
            image.EndInit();image.Freeze();return image;
        }
    }
    // Keep just one gesture and its lead-in / recovery. Decode the next pose
    // in idle dispatcher time, with a synchronous fallback for rapid input.
    int cachedGesture=-1,cachedWidth;
    BitmapSource Pose(bool prop,int key){
        var cache=prop?propFrames:recovery;
        if(cache[key]==null){
            bool wide=prop?key>=200:key>=64;
            // Reserve one slot per distinct non-shared transition in this gesture.
            int slot=prop?key%8:key>=52 && key<64?-1:transitionSlot++;
            if(slot>=buffers.Length)slot=-1;
            cache[key]=Sprite((prop?"p":"r")+key,wide?(int)(cachedWidth*1.46):cachedWidth,slot);
        }
        return cache[key];
    }
    void PrepareGesture(int index){
        int width=Math.Min(384,(int)Math.Ceiling(Sizes[opt.Size]*dpi*1.2));
        if(cachedGesture==index && cachedWidth==width)return;
        transitionSlot=8;
        Array.Clear(propFrames,0,propFrames.Length);
        if(cachedWidth!=width)Array.Clear(recovery,0,recovery.Length);
        else{
            // Reuse the small set of common blink/hand poses.
            Array.Clear(recovery,0,52);
            Array.Clear(recovery,64,4);
        }
        cachedGesture=index;cachedWidth=width;
    }
    // 0..47: prop-specific pairs, 48..63: book, waking up, relaxed arms and blink.
    // 64..67: the whale leaves the wide shot before the normal hit area is restored.
    readonly BitmapSource[] recovery=new BitmapSource[68];
    // Negative beats lead into drawing zero. Reuse neutral and prop poses in
    // narrative order – e.g. pick up a whole melon, never start with the rind.
    static readonly int[][] Windups={
        new[]{61,62,58,1}, new[]{61,3,2}, new[]{61,58,5},              // 比心、墨镜、哭
        new[]{61,3,7,6}, new[]{61,3,9,8}, new[]{61,11,10},             // 奶茶、电脑、花球
        new[]{61,57,13}, new[]{61,53,54}, new[]{61,62,16},            // 喷火、困、震惊
        new[]{61,19,18}, new[]{61,3,59}, new[]{61,57,23,22},          // 偷笑、饼干、耶
        new[]{61,58,25,24}, new[]{61,27,26}, new[]{61,29,28},         // 侦探、偷看、耳机
        new[]{61,3,31,30}, new[]{61,33,32}, new[]{61,56,34},          // 煎蛋、喷嚏、贴贴
        new[]{61,3,37,36}, new[]{61,62,58}, new[]{61,3,59},          // 奖杯、下雨、西瓜
        new[]{61,63,43}, new[]{61,62,59}, new[]{61,53,46},           // 灵感、加冕、累趴
        new[]{61,51,50,49,48}, new[]{61,63,67,66}                    // 看书、鲸鱼探头
    };
    static readonly int[] relax={56,57,58,59},blink={60,61,62,63};
    static readonly int[] wake={53,54,55,57,58,59},book={48,49,50,51,58,59},whale={64,65,66,67,57,58,59};
    static int[] FinishPoses(int index){
        if(index==24)return book;
        if(index==25)return whale;
        if(index==7 || index==23)return wake;
        return index==0 || index==2 || index==8 || index==9 || index==10 || index==16 || index==20?blink:relax;
    }
    void PreloadNext(){
        if(preview || reaction<0)return;
        int index=reaction,step=beat;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
            if(reaction!=index || beat!=step)return;
            if(step<0)Pose(false,Windups[index][Windups[index].Length+step]);
            else if(step<Gestures[index].Length)Pose(true,index*8+Gestures[index][step]-'0');
            else{
                int tail=step-Gestures[index].Length;
                int lead=index<24?2:0;
                if(tail<lead)Pose(false,index*2+tail);
                else if(tail-lead<FinishPoses(index).Length)Pose(false,FinishPoses(index)[tail-lead]);
            }
        }));
    }
    void SetupReaction(){
        ((TransformGroup)dragon.RenderTransform).Children.Insert(0,tilt);
        reactionTimer.Tick+=delegate{NextBeat();};
    }
    void BeginReaction(int index){
        EndReaction();PrepareGesture(index);reaction=index;beat=-Windups[index].Length;
        if(!preview){
            double dip=Sizes[opt.Size]*(index==5 || index==11?.026:.014);
            var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
            double half=-beat*IntroDelay(index)/2.0;
            var prepare=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            prepare.KeyFrames.Add(new EasingDoubleKeyFrame(motion.Y,TimeSpan.Zero));
            prepare.KeyFrames.Add(new EasingDoubleKeyFrame(dip,TimeSpan.FromMilliseconds(half),ease));
            prepare.KeyFrames.Add(new EasingDoubleKeyFrame(0,TimeSpan.FromMilliseconds(2*half),ease));
            motion.BeginAnimation(TranslateTransform.YProperty,prepare);
        }
        NextBeat();
    }
    static int IntroDelay(int index){
        return index==7 || index==23 || index==25?106:index==5 || index==8 || index==11?72:85;
    }
    void WidenScene(){
        double size=Sizes[opt.Size],width=1.5*size;
        At(stage,dragon,sceneCenter-Left-width/2,Canvas.GetTop(dragon),width,size);
    }
    void ShowRecovery(int key){
        var frame=Pose(false,key);
        if(key<16)ShowDrawing(frame,.896,.938);
        else if(key<32)ShowDrawing(frame,.914,.956);
        else if(key<48)ShowDrawing(frame,.882,.915);
        else if(key<64)ShowDrawing(frame,.916,.935);
        else if(key<66)ShowDrawing(frame,.85,.879);
        else ShowDrawing(frame,.836,.86);
    }
    void ShowGesture(int drawing){
        var frame=Pose(true,reaction*8+drawing);
        if(reaction<3)ShowDrawing(frame,.932,.958);
        else if(reaction<6)ShowDrawing(frame,.945,.97);
        else if(reaction<18)ShowDrawing(frame,.932,.965);
        else if(reaction<22)ShowDrawing(frame,.916,.951);
        else if(reaction==22)ShowDrawing(frame,.813,.974);
        else if(reaction==23)ShowDrawing(frame,.877,.951);
        else if(reaction==24)ShowDrawing(frame,.89,.931);
        else if(drawing<4)ShowDrawing(frame,.88,.90);
        else ShowDrawing(frame,.912,.939);
    }
    void NextBeat(){
        if(reaction<0)return;
        if(beat<0){
            var intro=Windups[reaction];
            int key=intro[intro.Length+beat++];
            if(key>=64 && dragon.Width==Sizes[opt.Size])WidenScene();
            ShowRecovery(key);
            if(!preview){
                reactionTimer.Interval=TimeSpan.FromMilliseconds(IntroDelay(reaction));
                reactionTimer.Start();PreloadNext();
            }
            return;
        }
        var sequence=Gestures[reaction];
        if(beat>=sequence.Length){ReturnToIdle(beat-sequence.Length);return;}
        int drawing=sequence[beat]-'0',pose=drawing/2;
        double ms=PoseTimes[reaction][beat++];
        ShowGesture(drawing);

        double angle=0;
        switch(reaction){
            case 0: case 1: case 17: case 22: angle=pose==3?-4:0;break;
            case 5: case 14: angle=pose==1?-6:pose==3?6:0;break;
            case 6: case 16: angle=pose==2?-4:pose==1?3:0;break;
            case 9: case 19: angle=pose==2?-3:pose==3?3:0;break;
            case 12: angle=pose==2?4:pose==3?-4:0;break;
            case 24: case 25: angle=pose==1?2:0;break;
        }
        if(!preview){
            var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
            tilt.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(angle,TimeSpan.FromMilliseconds(Math.Min(ms*.85,220))){EasingFunction=ease});
            // One continuous weight shift across the strip, independent of keyframe rate.
            if(beat==1){
                double lift=reaction==11 || reaction==5?8:reaction==7 || reaction>=23?1.5:3.5;
                int total=0;
                foreach(int delay in PoseTimes[reaction])total+=delay;
                int waves=reaction==7 || reaction>=23?2:reaction==14?4:3;
                var bob=new DoubleAnimation(0,-lift,TimeSpan.FromMilliseconds(total/(2.0*waves))){
                    EasingFunction=ease,AutoReverse=true,RepeatBehavior=new RepeatBehavior(waves),FillBehavior=FillBehavior.Stop};
                motion.BeginAnimation(TranslateTransform.YProperty,bob);
            }
            reactionTimer.Interval=TimeSpan.FromMilliseconds(ms);
            reactionTimer.Start();PreloadNext();
        }
    }
    void RestoreWidth(){
        if(reaction!=25 || dragon.Width==Sizes[opt.Size])return;
        double size=Sizes[opt.Size];
        At(stage,dragon,Canvas.GetLeft(badge)+badge.Width/2-size/2,Canvas.GetTop(dragon),size,size);
    }
    void ReturnToIdle(int step){
        var tail=FinishPoses(reaction);
        int lead=reaction<24?2:0;
        if(step>=lead+tail.Length){EndReaction();return;}
        int key=step<lead?reaction*2+step:tail[step-lead];
        if(key<64)RestoreWidth();
        ShowRecovery(key);
        beat++;
        if(preview)return;
        int delay=key>=64?175:key>=60?82:key>=56?96:key>=52?134:135;
        if(step==0){
            var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
            tilt.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(235)){EasingFunction=ease});
            // A small dip as the hands lower, then settle with both feet planted.
            double dip=Sizes[opt.Size]*(reaction==7 || reaction==23?.024:.014);
            motion.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,dip,TimeSpan.FromMilliseconds(245)){
                EasingFunction=ease,AutoReverse=true,FillBehavior=FillBehavior.Stop});
        }
        reactionTimer.Interval=TimeSpan.FromMilliseconds(delay);
        reactionTimer.Start();PreloadNext();
    }
    // Explicit user input always cancels the sequence and its tail synchronously.
    void EndReaction(){
        if(reaction<0)return;
        RestoreWidth();
        reactionTimer.Stop();reaction=-1;
        tilt.BeginAnimation(RotateTransform.AngleProperty,null);
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        faceUntil=DateTime.MinValue;Choose();
    }
}
