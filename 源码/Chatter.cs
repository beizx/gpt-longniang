using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

sealed partial class Pet {
    static readonly string[] Titles={"比心","稳了","爆哭","奶茶","敲键盘","打气","喷火","困困","震惊","偷笑","饼干","耶","侦探","偷看","耳机","煎蛋","喷嚏","贴贴","奖杯","下雨","西瓜","灵感","加冕","累趴","视而不见","这是个什么东西？"};
    static readonly string[][] Quips={
        new[]{"给你一颗心，拿好啦。","翅膀借你挡挡风。","今天也陪你守着桌面！","抱一下，龙角朝外。"},
        new[]{"别慌，我戴上墨镜了。","这波稳了，我给满分。","小场面。扶一下我墨镜。","今天的我，帅得很低调。"},
        new[]{"我刚叠好的窗口啊……","奶茶喝完了，珍珠还在。","谁把周末调这么短的？","这点眼泪，够洗键盘了。"},
        new[]{"奶茶半糖，快乐全糖。","咕噜咕噜……到你喝水了。","这颗珍珠，吸了三次。","老大，碰个杯呗。"},
        new[]{"啪嗒啪嗒，我也会敲。","我来按回车！就一下！","键盘好暖，适合趴着。","先存一下，听我的。"},
        new[]{"加油！我负责摇花球！","给你鼓掌，翅膀也算。","再来一点点，冲鸭！","今天的掌声双倍奉上。"},
        new[]{"气到能把奶茶加热了。","别惹我，我会喷小火苗。","谁偷吃了最后一块饼干！","哼，尾巴打结了。"},
        new[]{"我眯一会儿，你别卷了。","被窝里还有一个位置。","翅膀收好，准备打盹。","嘘，我在梦里巡逻。"},
        new[]{"啊？刚刚不是才整点吗？","等等，我的脑子还在路上。","差点把龙角吓直了。","刚才谁按了时间快进？"},
        new[]{"嘿嘿，摸鱼算游泳吗？","我偷偷给你放了个假。","别告诉别人，我怕痒。","刚才那步，算我滑行。"},
        new[]{"这块给你。我就咬了一口。","饼干掉渣，谁来扫键盘？","一口饼干，一口快乐。","再给我五分钟，吃完就飞。"},
        new[]{"安全着陆，给我打个分！","耶，又陪你过了一关。","小龙出勤，打卡成功！","今天也有好事发生！"},
        new[]{"等下，让我放大看看。","这个像素有点可疑。"},
        new[]{"我就看一眼。","书后面藏着小秘密。"},
        new[]{"耳机一戴，世界安静。","跟着节拍晃两下。"},
        new[]{"今天加个蛋！","单面煎，龙焰刚刚好。"},
        new[]{"啊啾！谁在想我？","鼻子痒痒，忍不住了。"},
        new[]{"猫猫贴贴，快乐翻倍。","它睡着了，先别动。"},
        new[]{"本日最佳，颁给你！","金杯借我装奶茶吧！"},
        new[]{"下雨啦，往我这边靠。","龙角差点把伞戳漏了。"},
        new[]{"西瓜最甜那口给你。","吃瓜怎么能少了我。"},
        new[]{"叮！想到个好办法。","别动，灵感来了。"},
        new[]{"本龙宣布，现在下课。","小小王冠，刚好卡住龙角。"},
        new[]{"让我趴五分钟……","我的电量只剩一格。"},
        new[]{"我在看书，什么都没看见。"},
        new[]{"DeepSeek 接的单，怎么又是我答？"}
    };
    readonly Canvas thought=new Canvas{Visibility=Visibility.Collapsed};
    readonly Border cloud=Box("#FFFEFF",26),dot=Box("#FFFEFF",9),smallDot=Box("#FFFEFF",6);
    readonly TextBlock sentence=Label("",14,Ink,true);
    readonly Image emoji=new Image{Width=94,Height=94,Stretch=Stretch.Uniform};
    readonly Queue<int> deck=new Queue<int>();
    readonly int[] lastLine=Enumerable.Repeat(-1,Titles.Length).ToArray();
    BitmapSource[] stickers;
    DateTime chatDue=DateTime.Now.AddSeconds(15),chatEnd;
    int lastSticker=-1;
    bool Speaking {get{return thought.Visibility==Visibility.Visible;}}

    static BitmapSource Atlas(string key){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(key)){
            var raw=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var pixels=new FormatConvertedBitmap(raw,PixelFormats.Bgra32,null,0);pixels.Freeze();return pixels;
        }
    }
    static BitmapSource Cell(BitmapSource source,int x,int y,int side,int matte=0){
        var pixels=new byte[side*side*4];
        source.CopyPixels(new Int32Rect(x,y,side,side),pixels,side*4,0);
        for(int p=3;p<pixels.Length;p+=4){
            int a=pixels[p];
            if(a<20 || a<=matte)pixels[p]=0;
            // Fade in the outline above the atlas haze, retaining antialiased edges.
            else if(matte>0 && a<240)pixels[p]=(byte)((a-matte)*240/(240-matte));
        }
        var frame=BitmapSource.Create(side,side,96,96,PixelFormats.Bgra32,null,pixels,side*4);
        frame.Freeze();return frame;
    }
    static BitmapSource Picture(string name,int width){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
            var b=new BitmapImage();b.BeginInit();b.StreamSource=stream;
            b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=width;
            b.EndInit();b.Freeze();return b;
        }
    }
    static void ExportStickers(){
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"气泡表情包");
        Directory.CreateDirectory(folder);
        BitmapSource atlas=null;
        for(int i=0;i<Titles.Length;i++){
            var path=Path.Combine(folder,(i+1).ToString("00")+"·"+Titles[i]+".png");
            using(var packed=Assembly.GetExecutingAssembly().GetManifestResourceStream("sticker"+i)){
                if(packed!=null){using(var output=File.Create(path))packed.CopyTo(output);continue;}
            }
            if(i>=24){
                using(var file=File.Create(path))
                using(var raw=Assembly.GetExecutingAssembly().GetManifestResourceStream(i==24?"book":"whale"))raw.CopyTo(file);
                continue;
            }
            if(i%12==0)atlas=Atlas(i==0?"emotes":"emotes2");
            int j=i%12;
            var png=new PngBitmapEncoder();
            // The lightbulb in the third row overhangs its cell slightly.
            int x=j%4*362;
            if(i==21)x-=8;
            png.Frames.Add(BitmapFrame.Create(Cell(atlas,x,j/4*362,362)));
            using(var file=File.Create(path))png.Save(file);
        }
    }
    void MakeThought(){
        stickers=Enumerable.Range(0,Titles.Length).Select(i=>Picture("sticker"+i,i<24?156:420)).ToArray();
        opt.Chat=(int)Fit(opt.Chat,0,3);
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(emoji,BitmapScalingMode.HighQuality);
        emoji.Margin=new Thickness(0,0,0,4);
        sentence.TextAlignment=TextAlignment.Center;
        stack.Children.Add(emoji);stack.Children.Add(sentence);
        cloud.Child=stack;cloud.Cursor=Cursors.Hand;
        cloud.Background=Gradient("#FFFFFF","#F8F3FF");
        Decorate(cloud);Decorate(dot);Decorate(smallDot);
        thought.Children.Add(smallDot);thought.Children.Add(dot);thought.Children.Add(cloud);
        thought.MouseLeftButtonUp+=delegate{Dismiss();};
    }
    void ArrangeThought(){
        double px=Canvas.GetLeft(dragon)+dragon.Width/2-Canvas.GetLeft(thought);
        bool above=Canvas.GetTop(thought)<Canvas.GetTop(dragon);
        bool special=lastSticker>=24 && emoji.Visibility==Visibility.Visible;
        double height=special?154:emoji.Visibility==Visibility.Visible?144:51;
        sentence.Measure(new Size(254,40));
        double width=special?(lastSticker==24?166:238):Fit(sentence.DesiredSize.Width+38,158,268);
        double left=Fit(px-width/2,2,CW-width-2);
        double tail=Fit(px,left+27,left+width-27);
        At(thought,cloud,left,above?CH-height-29:29,width,height);
        At(thought,dot,tail-13,above?CH-25:11,14,14);
        At(thought,smallDot,tail+1,above?CH-9:1,8,8);
    }
    int DrawSticker(){
        if(deck.Count==0){
            var sequence=Enumerable.Range(0,Titles.Length).OrderBy(i=>Dice.Next()).ToArray();
            if(sequence[0]==lastSticker){sequence[0]=sequence[1];sequence[1]=lastSticker;}
            foreach(int n in sequence)deck.Enqueue(n);
        }
        return deck.Dequeue();
    }
    void ScheduleChat(){
        int delay=opt.Chat==3?Dice.Next(18,36):opt.Chat==2?Dice.Next(45,91):Dice.Next(150,301);
        chatDue=DateTime.Now.AddSeconds(delay);
    }
    void Dismiss(){
        EndReaction();
        if(!Speaking)return;
        thought.Visibility=Visibility.Collapsed;
        nextWalk=DateTime.Now.AddSeconds(Dice.Next(3,9));
    }
    void Say(int index=-1,bool requested=false){
        StopAction();
        Dismiss();Expand(false);Place(bubble:true);
        if(index<0)index=DrawSticker();
        lastSticker=index;
        int line=preview?0:Dice.Next(Quips[index].Length);
        if(line==lastLine[index])line=(line+1)%Quips[index].Length;
        lastLine[index]=line;
        sentence.FontSize=index==25?12:14;
        sentence.Text=Quips[index][line];
        emoji.Source=stickers[index];
        bool show=requested || opt.Stickers;
        emoji.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        emoji.Width=index==25?209:index==24?143:94;
        emoji.Height=index==25?110:index==24?141:94;
        sentence.Visibility=index==24 && show?Visibility.Collapsed:Visibility.Visible;
        thought.Visibility=Visibility.Visible;
        ArrangeThought();
        if(!preview){
            thought.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(175)));
            var entrance=new TranslateTransform();
            thought.RenderTransform=entrance;
            entrance.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(7,0,TimeSpan.FromMilliseconds(260)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        }
        BeginReaction(index);
        chatEnd=DateTime.Now.AddSeconds(7);
        ScheduleChat();
    }
    void ChatTick(DateTime now){
        if(Speaking){
            if((now>=chatEnd && reaction<0) || !IsVisible){
                Dismiss();if(opt.Pin && IsVisible)Expand(true);else if(IsVisible)Place();
            }
            return;
        }
        if(gallery!=null || opt.Chat==0 || now<chatDue || !IsVisible || inMenu || holding || action!=Act.Rest ||
            card.Visibility==Visibility.Visible || NearPointer())return;
        Say();
    }
    void AddChatterMenu(ContextMenu menu){
        menu.Items.Insert(0,Item("点播表情包",false,delegate{AfterMenu(OpenGallery);}));
        menu.Items.Add(Item("说一句",false,delegate{AfterMenu(delegate{Show();Say();});}));
        var frequency=Item("碎碎念频率",false,null);
        string[] rates={"关闭","偶尔    约 3–5 分钟","日常    45–90 秒","话痨    18–35 秒"};
        for(int i=0;i<rates.Length;i++){
            int n=i;
            frequency.Items.Add(Item(rates[n],opt.Chat==n,delegate{opt.Chat=n;ScheduleChat();}));
        }
        menu.Items.Add(frequency);
        menu.Items.Add(Item("气泡配表情包",opt.Stickers,delegate{opt.Stickers=!opt.Stickers;}));
    }
    void TestChat(){
        for(int n=0;n<2;n++){
            var seen=new HashSet<int>();
            for(int i=0;i<Titles.Length;i++){
                int last=lastSticker;Say();
                foreach(int key in Windups[lastSticker]){
                    if(beat>0 || dragon.Source!=recovery[key] || (key<64)!=(dragon.Width==Sizes[opt.Size]))
                        throw new Exception("起手帧或宽度错误 "+lastSticker);
                    NextBeat();
                }
                if(Gestures[lastSticker].Distinct().Count()!=8 || Gestures[lastSticker].Length!=PoseTimes[lastSticker].Length)
                    throw new Exception("动作帧数错误 "+lastSticker);
                for(int step=0;step<Gestures[lastSticker].Length;step++){
                    int pose=Gestures[lastSticker][step]-'0';
                    if(dragon.Source==null || dragon.Source!=propFrames[lastSticker*8+pose])
                        throw new Exception("动作帧不匹配 "+lastSticker);
                    NextBeat();
                }
                int tailSteps=0;
                while(reaction>=0 && tailSteps<10){
                    if(!recovery.Contains(dragon.Source))throw new Exception("缺少收尾帧 "+lastSticker);
                    tailSteps++;NextBeat();
                }
                if(tailSteps<6 || reaction>=0 || !frames.Contains(dragon.Source) || dragon.Width!=Sizes[opt.Size])
                    throw new Exception("未恢复待机 "+lastSticker);
                if(last==lastSticker || !seen.Add(lastSticker) || !Speaking || emoji.Source==null)
                    throw new Exception("表情轮换异常");
                if(sentence.Visibility==Visibility.Visible && sentence.DesiredSize.Width+20>cloud.Width)throw new Exception("文字越界");
            }
        }
        int defaultFace=opt.Face;
        for(int face=0;face<frames.Length;face++){
            opt.Face=face;Say(25,true);
            for(int step=0;step<Windups[25].Length+Gestures[25].Length;step++)NextBeat();
            if(reaction!=25 || !recovery.Contains(dragon.Source))throw new Exception("退场没有开始");
            Dismiss();
            if(reaction!=-1 || dragon.Source!=frames[face] || dragon.Width!=Sizes[opt.Size])
                throw new Exception("取消退场后表情异常");
        }
        opt.Face=defaultFace;Choose();
        Expand(true);if(Speaking)throw new Exception("额度被遮挡");
        faceUntil=DateTime.MinValue;
    }
}
