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
    static readonly string[] StripNames={"hearts","cheer","action0","action1","action2","action3","action4","unmask"};
    // 0..47: prop-specific pairs, 48..63: book, waking up, relaxed arms and blink.
    // 64..67: the whale leaves the wide shot before the normal hit area is restored.
    readonly BitmapSource[] recovery=new BitmapSource[68];
    static readonly int[] relax={56,57,58,59},blink={60,61,62,63};
    static readonly int[] wake={53,54,55,57,58,59},book={48,49,50,51,58,59},whale={64,65,66,67,57,58,59};
    static int[] FinishPoses(int index){
        if(index==24)return book;
        if(index==25)return whale;
        if(index==7 || index==23)return wake;
        return index==0 || index==2 || index==8 || index==9 || index==10 || index==16 || index==20?blink:relax;
    }
    void LoadRecovery(){
        for(int sheet=0;sheet<5;sheet++){
            var atlas=Atlas("return"+sheet);
            int cols=sheet==4?2:4;
            for(int j=0;j<cols*cols;j++){
                int x=j%cols*atlas.PixelWidth/cols,y=j/cols*atlas.PixelHeight/cols;
                if(sheet==4){
                    var pair=new CroppedBitmap(atlas,new Int32Rect(x,y,atlas.PixelWidth/cols,atlas.PixelHeight/cols));
                    pair.Freeze();recovery[64+j]=pair;
                }else recovery[sheet*16+j]=Cell(atlas,x,y,atlas.PixelWidth/cols);
            }
        }
    }
    void SetupReaction(){
        LoadRecovery();
        int offset=0;
        for(int set=0;set<StripNames.Length;set++){
            int columns=set==7?2:4, count=set==7?4:set<2 || set==6?12:16;
            for(int variant=0;variant<2;variant++){
                var sheet=Atlas(variant==0?StripNames[set]:"between"+set);
                int w=sheet.PixelWidth/columns,h=set==7?sheet.PixelHeight/2:w;
                for(int n=0;n<count;n++){
                    int x=n%columns*sheet.PixelWidth/columns,y=n/columns*h;
                    if(columns==4)y=n/4*sheet.PixelHeight/(set<2?3:4);
                    int key=(offset+n)*2+variant;
                    if(set==7){
                        var sprite=new CroppedBitmap(sheet,new Int32Rect(x,y,w,h));
                        sprite.Freeze();propFrames[key]=sprite;
                    }else propFrames[key]=Cell(sheet,x,y,w);
                }
            }
            offset+=count;
        }
        ((TransformGroup)dragon.RenderTransform).Children.Insert(0,tilt);
        reactionTimer.Tick+=delegate{NextBeat();};
    }
    void BeginReaction(int index){
        EndReaction();reaction=index;beat=0;
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        if(index==25){
            // Keep the two-character scene legible, even near a monitor edge.
            double size=Sizes[opt.Size],width=Math.Min(1.46*size,CW-8);
            double middle=Canvas.GetLeft(dragon)+size/2;
            double left=Fit(middle-width/2,Canvas.GetLeft(thought)+4,Canvas.GetLeft(thought)+CW-width-4);
            At(stage,dragon,left,Canvas.GetTop(dragon),width,size);
        }
        NextBeat();
    }
    void NextBeat(){
        if(reaction<0)return;
        var sequence=Gestures[reaction];
        if(beat>=sequence.Length){ReturnToIdle(beat-sequence.Length);return;}
        int drawing=sequence[beat]-'0',pose=drawing/2;
        double ms=PoseTimes[reaction][beat++];
        dragon.Source=propFrames[reaction*8+drawing];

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
            reactionTimer.Start();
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
        dragon.Source=recovery[key];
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
        reactionTimer.Start();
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
