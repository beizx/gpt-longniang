using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

sealed partial class Pet {
    // Values 0..5 are face poses, 10..21 are the transition drawings, 30..33 are jump/landing poses.
    static readonly int[][] Gestures={
        new[]{50,51,52,53,52,53,51,50}, new[]{50,51,52,53,52,53,52,51,50}, new[]{50,51,52,53,52,53,52,51,50},
        new[]{50,51,52,51,52,53,51,50}, new[]{50,51,52,51,52,51,52,51,50,53,50}, new[]{50,51,52,53,52,51,53,51,52,53,50},
        new[]{5,18,5,18,5}, new[]{19,21,3}, new[]{0,20,32,33,4}, new[]{11,1,11,1},
        new[]{19,21,0,21}, new[]{18,20,31,20,1},
        new[]{0,11,12,11,2}, new[]{18,30,19,0,19}, new[]{0,11,0,11,1}, new[]{19,20,1,2},
        new[]{0,20,30,19,0}, new[]{11,1,11,1}, new[]{18,20,31,1}, new[]{4,19,30,4},
        new[]{19,21,0,21,1}, new[]{0,11,20,2}, new[]{18,10,20,1}, new[]{0,18,19,33},
        new[]{18,19,21,40}, new[]{0,11,12,11,32,33,5}
    };
    readonly DispatcherTimer reactionTimer=new DispatcherTimer();
    readonly RotateTransform tilt=new RotateTransform();
    int reaction=-1,beat;
    readonly BitmapSource[] propFrames=new BitmapSource[24];
    static readonly int[][] PoseTimes={
        new[]{180,220,340,460,250,620,165,120},
        new[]{220,150,320,420,190,710,175,120,120},
        new[]{250,360,230,380,175,475,170,240,220},
        new[]{260,230,450,155,330,780,185,170},
        new[]{320,122,104,98,97,93,95,102,230,820,165},
        new[]{200,185,157,235,143,166,310,151,170,600,145}
    };
    void SetupReaction(){
        for(int set=0;set<2;set++){
            var sheet=Atlas(set==0?"hearts":"cheer");
            for(int n=0;n<12;n++)
                propFrames[set*12+n]=Cell(sheet,n%4*362,n/4*362,362);
        }
        ((TransformGroup)dragon.RenderTransform).Children.Insert(0,tilt);
        reactionTimer.Tick+=delegate{NextBeat();};
    }
    void BeginReaction(int index){
        EndReaction();reaction=index;beat=0;
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        NextBeat();
    }
    void NextBeat(){
        if(reaction<0)return;
        int[] sequence=Gestures[reaction];
        if(beat>=sequence.Length){EndReaction();return;}
        int pose=sequence[beat++];
        if(pose>=50)dragon.Source=propFrames[reaction*4+pose-50];
        else if(pose==40)dragon.Source=stickers[24];
        else if(pose>=30)Frame(pose-22);
        else if(pose>=10)Transition(pose-10);
        else dragon.Source=frames[pose];
        bool last=beat==sequence.Length;
        double ms=last?(reaction==24?4300:1800):reaction==25?256:reaction==4?105:170;
        double angle=pose==40?-3:reaction==25 && beat<=4?beat*2:
            reaction==14 || reaction==6 || reaction==15 || reaction==9 || reaction==17?(beat%2==0?5:-5):0;
        if(reaction<6){
            ms=PoseTimes[reaction][beat-1];
            if(reaction==5)angle=pose==51?-5:pose==52?5:0;
            if(reaction==1 && pose==53)angle=-4;
            if(reaction==0 && pose==53)angle=3;
        }
        if(!preview){
            tilt.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(angle,TimeSpan.FromMilliseconds(95)));
            if(reaction<6 && !last){
                double lift=reaction==5 && pose==53?11:reaction==0 && pose==52?6:
                    reaction==4?2:reaction==2 || reaction==3?1.6:3;
                var bob=new DoubleAnimation(0,-lift,TimeSpan.FromMilliseconds(Math.Min(ms*.46,130))){
                    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},AutoReverse=true,FillBehavior=FillBehavior.Stop};
                motion.BeginAnimation(TranslateTransform.YProperty,bob);
            }else if(pose==31 || pose==32){
                var jump=new DoubleAnimation(0,pose==31?-13:-9,TimeSpan.FromMilliseconds(93)){AutoReverse=true,FillBehavior=FillBehavior.Stop};
                motion.BeginAnimation(TranslateTransform.YProperty,jump);
            }
            reactionTimer.Interval=TimeSpan.FromMilliseconds(ms);
            reactionTimer.Start();
        }
    }
    void EndReaction(){
        if(reaction<0)return;
        reactionTimer.Stop();reaction=-1;
        tilt.BeginAnimation(RotateTransform.AngleProperty,null);
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        faceUntil=DateTime.MinValue;Choose();
    }
}
