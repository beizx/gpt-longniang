using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

sealed class Options {
    public double X,Y;
    public int Size=1, Face=-1;
    public int Chat=2, QuotaSource; // 0 auto, 1 official, 2 Codex++
    public bool Stickers=true;
    public bool Positioned, Top=true, Badge=true, Pin, Motion=true, Roam=true, Toss=true;
}

sealed partial class Pet : Window {
    static readonly string FilePath=Path.Combine(Feed.Local,@"GPTLongniang\settings.json");
    static readonly string[] Faces={"发呆","招手","星星眼","打盹","委屈","气鼓鼓"};
    static readonly int[] Sizes={106,146,190,238};
    static readonly Random Dice=new Random();
    static readonly string[] ColorsByLimit={"#7953CD","#247F86"};
    static readonly string[] Ends={"#BA91FC","#69D6C5"};
    const string Ink="#342746",Muted="#736986";
    const int CW=274, CH=183;
    readonly Options opt=new Options();
    readonly Canvas stage=new Canvas();
    readonly Image dragon=new Image{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
    readonly BitmapSource[] frames=new BitmapSource[6];
    readonly TranslateTransform motion=new TranslateTransform();
    readonly ScaleTransform press=new ScaleTransform();
    readonly Border badge=Box("#FFFEFF",18),card=Box("#FFFEFF",21);
    readonly Canvas panel=new Canvas();
    readonly TextBlock heading=Label("",14,Ink,true), status=Label("",11,Muted);
    readonly TextBlock[] amount=new TextBlock[2],name=new TextBlock[2],when=new TextBlock[2];
    readonly Border[] fill=new Border[2],rail=new Border[2];
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly bool preview;
    Snapshot info;
    DateTime nextCheck, nextQuery, hideAt, faceUntil, nextFloat, idleAt=DateTime.Now.AddSeconds(55), lastClick;
    int mood, taps;
    double dpi=1;
    bool busy, failed, moving, holding;
    Point grab;
    double startX,startY;
    string lastRender="";
    static SolidColorBrush Paint(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static Border Box(string color,double r){
        return new Border{Background=Paint(color),CornerRadius=new CornerRadius(r)};
    }
    static TextBlock Label(string s,double size,string color,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=Paint(color),
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static void At(Canvas target, FrameworkElement element,double x,double y,double width=0,double height=0){
        if(width>0)element.Width=width;if(height>0)element.Height=height;
        Canvas.SetLeft(element,x);Canvas.SetTop(element,y);
        if(element.Parent==null)target.Children.Add(element);
    }
    static void Decorate(Border b){
        b.BorderThickness=new Thickness(1); b.BorderBrush=Paint("#DED4F3");
        b.Effect=new DropShadowEffect{BlurRadius=14,Opacity=.23,Direction=270,ShadowDepth=3,Color=Paint("#24143F").Color};
    }
    void MakePanel(){
        Decorate(card);Decorate(badge);
        card.Background=new LinearGradientBrush(Paint("#F6F1FF").Color,Paint("#FFFFFF").Color,75);
        card.Child=panel;badge.Cursor=Cursors.Hand;
        var star=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 10,0 C 11,6 14,9 20,10 C 14,11 11,14 10,20 C 9,14 6,11 0,10 C 6,9 9,6 10,0 Z M 18,0 L 19,3 22,4 19,5 18,8 17,5 14,4 17,3 Z"),Fill=Paint("#9263DE")};
        At(panel,star,17,14);
        At(panel,heading,45,13,138);
        var more=ServiceButton("AI",OpenServices);
        more.ToolTip="管理 AI 额度";more.Padding=new Thickness(0);
        At(panel,more,192,11,32,26);
        At(panel,serviceCard,18,43,238,106);
        var refresh=Box("#EDE5FC",13);
        refresh.Cursor=Cursors.Hand;refresh.ToolTip="刷新当前额度";
        var icon=Label("\uE72C",13,"#6846A3"); icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
        icon.HorizontalAlignment=HorizontalAlignment.Center;refresh.Child=icon;
        refresh.MouseEnter+=delegate{refresh.Background=Paint("#E1D2FE");};
        refresh.MouseLeave+=delegate{refresh.Background=Paint("#EDE5FC");};
        refresh.MouseLeftButtonUp+=delegate{RefreshSelected();hideAt=DateTime.Now.AddSeconds(9);};
        At(panel,refresh,230,11,26,26);
        At(panel,single,0,0);
        At(panel,duo,18,43,238,106);
        for(int i=0;i<2;i++){
            int y=46+i*53;
            At(single,name[i]=Label("",13,Ink,true),18,y+3,59);
            At(single,when[i]=Label("",11.5,Muted),77,y+4,125);
            At(single,amount[i]=Label("",17,ColorsByLimit[i],true),201,y-2,53);
            amount[i].TextAlignment=TextAlignment.Right;
            At(single,rail[i]=Box("#EEEAF6",4),18,y+28,236,7);
            At(single,fill[i]=Box("#FFFFFF",4),18,y+28,236,7);
        }
        At(panel,status,18,150,174);
        var pin=Label("",11,"#7651BE",true);pin.Cursor=Cursors.Hand;
        Action pinTitle=delegate{pin.Text=opt.Pin?"取消常驻":"常驻";};
        pin.TextAlignment=TextAlignment.Right;pinTitle();
        pin.MouseLeftButtonUp+=delegate{opt.Pin=!opt.Pin;pinTitle();Save();Expand(true);};
        At(panel,pin,193,150,61);
        panel.MouseEnter+=delegate{hideAt=DateTime.Now.AddSeconds(8);};
        panel.MouseLeave+=delegate{hideAt=DateTime.Now.AddSeconds(4);};
    }
    static Brush Gradient(string a,string b){return new LinearGradientBrush(Paint(a).Color,Paint(b).Color,0);}
    void Draw(){
        UpdateSummary();
        var selected=SelectedService;
        if(selected!=null){DrawService(selected);return;}
        serviceCard.Visibility=Visibility.Collapsed;
        if(accounts!=null){ShowPair();return;}
        duo.Visibility=Visibility.Collapsed;single.Visibility=Visibility.Visible;
        var q=info;
        bool fresh=q!=null && q.Fresh;
        string hint=opt.QuotaSource==2?(readingPlus?"正在读取 Codex++":"暂无 Codex++ 双号记录"):
            busy?"正在更新…":failed?"请检查 Codex 登录和网络":q==null?"等待 Codex 官方版":!fresh?"缓存已过期":q.windows.Any(w=>w.Expired)?"重置后待刷新":"更新于 "+q.Time.ToString("HH:mm");
        string key=hint+(q==null?"":q.observedAt.ToString()+string.Join("",q.windows.Select(w=>w.When+w.Percent)));
        if(key==lastRender)return;
        lastRender=key;
        heading.Text=(opt.QuotaSource==2?"Codex++":"Codex 官方版")+(q==null||string.IsNullOrEmpty(q.planLabel)?"":"  ·  "+q.planLabel);
        status.Text=hint;
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<2;i++){
            var w=q!=null && i<q.windows.Length?q.windows[i]:null;
            bool live=w!=null && fresh && !w.Expired;
            string color=live?(w.remaining<=15?"#CC4564":ColorsByLimit[i]):Muted;
            name[i].Text=w==null?(q==null?(i==0?"5 小时":"每周"):""):w.label;
            amount[i].Text=live?w.Percent:w==null && q!=null?"":"—";
            when[i].Text=w==null?"":w.When;
            amount[i].Foreground=Paint(color);
            fill[i].Background=Gradient(color,color=="#CC4564"?"#FF9C8A":Ends[i]);
            fill[i].Width=live?236*w.remaining.Value/100:0;
            rail[i].Visibility=w==null && q!=null?Visibility.Hidden:Visibility.Visible;
            if(w!=null && fresh){
                if(i>0)row.Children.Add(new Border{Width=1,Height=13,Background=Paint("#DED5ED"),Margin=new Thickness(9,0,9,0)});
                row.Children.Add(Label(w.ShortName+" ",11.5,Muted,true));
                row.Children.Add(Label(live?w.Percent:"—",13.5,color,true));
            }
        }
        if(!fresh)row.Children.Add(Label(hint,11.5,Muted,true));
        badge.Child=row;
        badge.ToolTip="GPT 剩余额度  ·  "+hint+"\n单击查看重置时间，右键设置";
        tray.Text="GPT龙娘  ·  "+(fresh?string.Join("   ",q.windows.Select(w=>w.ShortName+" "+w.Percent)):hint);
    }
    int sourceVersion;
    void PickSource(int source){
        if(SelectedService!=null && !StoreServices(services.Accounts,""))return;
        opt.QuotaSource=source;sourceVersion++;lastRender="";
        busy=failed=readingPlus=false;accounts=null;info=null;
        nextQuery=nextPlus=DateTime.MinValue;
        Draw();Expand(true);Query();
    }
    void Query(){
        if(preview)return;
        RefreshPlus();
        if(busy || opt.QuotaSource==2)return;
        int version=sourceVersion;
        busy=true;Draw();
        System.Threading.Tasks.Task.Run(new Func<Snapshot>(Feed.Query)).ContinueWith(t=>{
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate{
                if(version!=sourceVersion)return;
                busy=false;failed=t.IsFaulted || t.Result==null;
                info=failed?null:t.Result;
                nextQuery=DateTime.Now.AddSeconds(failed?60:100);Draw();
            }));
        });
    }
    void Tick(){
        DateTime now=DateTime.Now;
        if(now>=nextPlus && !holding)RefreshPlus();
        if(now>=nextCheck && !holding && action==Act.Rest){
            nextCheck=now.AddSeconds(3);UpdateServices(false);
            if(opt.QuotaSource!=2 && now>=nextQuery)Query();
            Draw();
        }
        if(opt.Motion && IsVisible && !holding && action==Act.Rest && reaction<0 && now>=nextFloat)Float();
        if(!opt.Pin && card.Visibility==Visibility.Visible && now>=hideAt && !card.IsMouseOver)Expand(false);
        ChatTick(now);
        if(!Speaking)RoamTick(now);
        if(gallery==null && !Speaking && now>=idleAt && !dragon.IsMouseOver && !holding && action==Act.Rest && !inMenu){
            React(3,13);idleAt=now.AddSeconds(Dice.Next(65,120));
        }
        Choose();
    }
    // Measured on each sheet's upright reference, excluding accessories.
    // Keep this transform separate from leaning, pressing and movement. Scaling
    // each live silhouette would also enlarge a crouching or seated pose.
    readonly MatrixTransform registration=new MatrixTransform();
    void ShowDrawing(BitmapSource source,double standing=.968,double feet=.975){
        double scale=.968/standing;
        double offset=Sizes[opt.Size]*((1-feet)*scale-(1-.975));
        var transform=new Matrix(scale,0,0,scale,0,offset);
        if(registration.Matrix!=transform)registration.Matrix=transform;
        if(dragon.Source!=source)dragon.Source=source;
    }
    void Choose(){
        if(action!=Act.Rest || reaction>=0)return;
        int f=opt.Face;
        if(f<0){
            f=0;
            if(DateTime.Now<faceUntil) f=mood;
            else if(info!=null && info.Fresh && info.windows.Any(w=>!w.Expired && w.remaining<=15)) f=4;
        }
        ShowDrawing(frames[f]);
    }
    void React(int face,double seconds){mood=face;faceUntil=DateTime.Now.AddSeconds(seconds);Choose();}
    void Expand(bool open){
        if(open){StopAction();Dismiss();}
        hideAt=DateTime.Now.AddSeconds(8);
        bool changed=open!=(card.Visibility==Visibility.Visible);
        card.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        if(IsLoaded && (open || (changed && !holding)))Place();
        if(!changed)return;
        if(open && !preview && opt.Motion)card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(170)));
    }
    void Float(){
        motion.BeginAnimation(TranslateTransform.YProperty,null);
        if(!opt.Motion || preview)return;
        nextFloat=DateTime.Now.AddSeconds(Dice.Next(13,20));
        var a=new DoubleAnimation(0,-4,TimeSpan.FromSeconds(1.45)){AutoReverse=true,FillBehavior=FillBehavior.Stop,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
        motion.BeginAnimation(TranslateTransform.YProperty,a);
    }
    void Press(bool down){
        if(!opt.Motion)return;
        var a=new DoubleAnimation(down?0.9:1,TimeSpan.FromMilliseconds(down?80:280));
        if(!down)a.EasingFunction=new BackEase{Amplitude=.8,EasingMode=EasingMode.EaseOut};
        press.BeginAnimation(ScaleTransform.ScaleYProperty,a);
        press.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(down?1.05:1,TimeSpan.FromMilliseconds(130)));
    }

    static double Fit(double n,double a,double b){return Math.Max(a,Math.Min(b,n));}
    Rect Area(Forms.Screen screen){
        var r=screen.WorkingArea;
        return new Rect(r.Left/dpi,r.Top/dpi,r.Width/dpi,r.Height/dpi);
    }
    double sceneCenter;
    void Place(bool home=false,bool bubble=false){
        double s=Sizes[opt.Size], h=s+(opt.Badge?34:0);
        var area=action!=Act.Rest?work:Area(Forms.Screen.PrimaryScreen);
        if(action!=Act.Rest){ /* keep the work area captured at takeoff */ }
        else if(!home && opt.Positioned){
            foreach(var screen in Forms.Screen.AllScreens){
                var r=Area(screen);
                if(r.Contains(opt.X,opt.Y)){area=r;break;}
            }
        } else{
            opt.X=area.Right-Math.Max(100,s/2+25);
            opt.Y=area.Bottom-h/2-26;opt.Positioned=true;
        }
        double pad=Math.Max(82,s/2+5);
        opt.X=Fit(opt.X,area.Left+pad,area.Right-pad);
        opt.Y=Fit(opt.Y,area.Top+h/2+10,area.Bottom-h/2-10);
        double tx=opt.X,ty=opt.Y-h/2;
        double cx=Fit(tx-CW/2,area.Left+10,area.Right-CW-10);
        // The two-character drawing needs its own space, independent of the
        // speech bubble's fixed width. Keep the whole scene on this monitor.
        double radius=bubble && lastSticker==25?s*.87:0;
        sceneCenter=Fit(tx,area.Left+radius+4,area.Right-radius-4);
        double crown=bubble && lastSticker==22?s*.15:0;
        double cy=ty-CH-10-crown;
        if(cy<area.Top+8)cy=ty+h+9;
        if(cy+CH>area.Bottom-8){
            cy=Fit(opt.Y-CH/2,area.Top+8,area.Bottom-CH-8);
            cx=tx+pad+CW+18<area.Right?tx+pad+6:tx-pad-CW-6;
        }
        // A transparent WPF window still composites its entire surface on every move.
        // Reserve space for the card or bubble only while one is actually on screen.
        bool compact=!preview && !bubble && !Speaking && card.Visibility!=Visibility.Visible;
        double minX=Math.Min(tx-pad,sceneCenter-radius),maxX=Math.Max(tx+pad,sceneCenter+radius);
        Left=Math.Round((compact?minX:Math.Min(cx,minX))-12);
        Top=Math.Round((compact?ty:Math.Min(cy,ty-crown))-12);
        Width=Math.Ceiling((compact?maxX:Math.Max(cx+CW,maxX))-Left+12);
        Height=Math.Ceiling((compact?ty+h:Math.Max(cy+CH,ty+h))-Top+14);
        At(stage,card,cx-Left,cy-Top,CW,CH);
        At(stage,thought,cx-Left,cy-Top,CW,CH);
        if(Speaking)ArrangeThought();
        At(stage,dragon,tx-s/2-Left,ty-Top,s,s);
        At(stage,badge,tx-74-Left,ty+s-Top,148,34);
        badge.Visibility=opt.Badge?Visibility.Visible:Visibility.Collapsed;
    }
    void Save(){
        if(preview)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath,new JavaScriptSerializer().Serialize(opt));
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    Action queuedMove;
    void AfterMenu(Action play){
        if(inMenu)queuedMove=play;
        else Dispatcher.BeginInvoke(DispatcherPriority.Background,play);
    }
    void Popup(){
        if(inMenu || holding)return;
        StopAction();Dismiss();inMenu=true;
        var menu=new ContextMenu{FontFamily=FontFamily,FontSize=13,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        menu.Closed+=delegate{
            inMenu=false;nextWalk=DateTime.Now.AddSeconds(8);
            var playNext=queuedMove;queuedMove=null;
            if(playNext!=null)Dispatcher.BeginInvoke(DispatcherPriority.Background,playNext);
        };
        var sources=Item("额度来源",false,null);
        var names=new[]{"自动（优先 Codex++ 双号）","Codex 官方版","Codex++ 双号"};
        for(int i=0;i<names.Length;i++){
            int source=i;
            sources.Items.Add(Item(names[i],opt.QuotaSource==i,delegate{PickSource(source);}));
        }
        menu.Items.Add(Item("AI 额度与账户",false,delegate{AfterMenu(OpenServices);}));
        menu.Items.Add(sources);
        menu.Items.Add(Item("刷新当前额度",false,delegate{Expand(true);RefreshSelected();}));
        menu.Items.Add(Item("显示脚下额度",opt.Badge,delegate{opt.Badge=!opt.Badge;Place();}));
        AddChatterMenu(menu);
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("自动散步和飞行",opt.Roam,delegate{opt.Roam=!opt.Roam;}));
        menu.Items.Add(Item("甩出后弹跳",opt.Toss,delegate{opt.Toss=!opt.Toss;}));
        var play=Item("做个动作",false,null);
        foreach(var pair in new[]{Tuple.Create("走几步",Act.Walk),Tuple.Create("飞一圈",Act.Fly),Tuple.Create("蹦起来",Act.Hop),Tuple.Create("坐一会儿",Act.Sit)}){
            var chosen=pair.Item2;
            var entry=new MenuItem{Header=pair.Item1,Padding=new Thickness(5,4,12,4)};
            entry.Click+=delegate{AfterMenu(delegate{if(!IsVisible)Show();StartAction(chosen,true);});};
            play.Items.Add(entry);
        }
        menu.Items.Add(play);
        menu.Items.Add(new Separator());
        var faces=Item("表情",false,null);
        for(int i=-1;i<6;i++){
            int j=i;
            var item=Item(i<0?"自动切换":Faces[i],opt.Face==i,delegate{opt.Face=j;faceUntil=DateTime.MinValue;Choose();});
            if(i>=0 && opt.Face!=i)item.Icon=new Image{Source=frames[i],Width=22,Height=22};
            faces.Items.Add(item);
        }
        menu.Items.Add(faces);
        var sizes=Item("大小",false,null);
        for(int i=0;i<Sizes.Length;i++){
            int j=i;sizes.Items.Add(Item(new[]{"迷你","标准","大号","超大"}[i],opt.Size==i,delegate{opt.Size=j;Place();}));
        }
        menu.Items.Add(sizes);
        menu.Items.Add(Item("轻微浮动",opt.Motion,delegate{opt.Motion=!opt.Motion;Float();}));
        menu.Items.Add(Item("始终置顶",opt.Top,delegate{opt.Top=!opt.Top;Topmost=opt.Top;}));
        menu.Items.Add(Item("回到主屏",false,delegate{Place(true);Show();Expand(true);}));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(IsVisible?"隐藏到托盘":"显示GPT龙娘",false,delegate{if(IsVisible)Hide();else Show();}));
        menu.Items.Add(Item("退出GPT龙娘",false,Close));
        menu.PlacementTarget=this;
        menu.IsOpen=true;
    }
    MenuItem Item(string title,bool check,Action click){
        var item=new MenuItem{Header=title,IsChecked=check,Padding=new Thickness(5,4,12,4)};
        if(click!=null)item.Click+=delegate{click();Save();};
        return item;
    }
    void Touch(){
        DateTime now=DateTime.Now;
        taps=(now-lastClick).TotalSeconds<1.1?taps+1:1;lastClick=now;
        React(taps>=3?5:taps==2?2:1,3);
        idleAt=now.AddSeconds(60);
        if(opt.Pin || taps>1 || card.Visibility!=Visibility.Visible)Expand(true);else Expand(false);
        if(accounts!=null)RefreshPlus();
        if((info==null || !info.Fresh) && now>=nextQuery)Query();
    }
    void Connect(){
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.Visible=true;
        tray.MouseClick+=(sender,e)=>{
            if(e.Button==Forms.MouseButtons.Right)Popup();
            else{Show();Expand(true);Activate();}
        };
        MouseRightButtonUp+=delegate{Popup();};
        dragon.MouseDown+=(sender,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;OpenGallery();}};
        dragon.MouseEnter+=delegate{if(!holding && action==Act.Rest && DateTime.Now>faceUntil)React(2,2);};
        dragon.MouseLeftButtonDown+=delegate{
            StopAction();Dismiss();nextWalk=DateTime.Now.AddSeconds(14);
            holding=dragon.CaptureMouse();moving=false;
            if(holding){BeginDragSample();Press(true);}
        };
        dragon.LostMouseCapture+=delegate{
            if(!holding)return;
            EndDrag(false);
        };
        dragon.MouseLeftButtonUp+=delegate{
            if(!holding)return;
            EndDrag(true);
        };
        badge.MouseLeftButtonUp+=delegate{Touch();};
        MouseWheel+=(sender,e)=>{
            if(holding)return;
            StopAction();Dismiss();
            opt.Size=(int)Fit(opt.Size+Math.Sign(e.Delta),0,Sizes.Length-1);Place();Save();
        };
        Closed+=delegate{CompositionTarget.Rendering-=DragFrame;timer.Stop();StopAction();tray.Visible=false;tray.Dispose();Save();};
        timer.Tick+=delegate{Tick();};
        timer.Start();
    }
    Pet(bool testing){
        preview=testing;
        if(!preview && File.Exists(FilePath))try{
            opt=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(FilePath))??new Options();
        }catch{opt=new Options();}
        opt.Size=(int)Fit(opt.Size,0,3);opt.Face=(int)Fit(opt.Face,-1,5);
        Title="GPT龙娘 · GPT 额度";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
        Topmost=opt.Top;Content=stage;FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        for(int i=0;i<6;i++){
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("pet"+i)){
                frames[i]=BitmapFrame.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                frames[i].Freeze();
            }
        }
        var group=new TransformGroup();group.Children.Add(press);group.Children.Add(motion);
        dragon.RenderTransformOrigin=new Point(.5,1);dragon.RenderTransform=group;
        RenderOptions.SetBitmapScalingMode(dragon,BitmapScalingMode.HighQuality);
        dragon.Effect=new DropShadowEffect{ShadowDepth=2,BlurRadius=5,Opacity=.28,Color=Paint("#362146").Color};
        LoadServices();LoadActions();SetupReaction();group.Children.Insert(0,registration);MakePanel();MakeThought();Choose();Float();
        opt.QuotaSource=(int)Fit(opt.QuotaSource,0,2);
        if(opt.QuotaSource!=1)accounts=ValidPair(Plus.Read());
        Draw();Expand(true);
        SourceInitialized+=delegate{
            dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            dragon.CacheMode=new BitmapCache(dpi);
            Place();Connect();Tick();
        };
    }
    void RenderPreview(string filename){
        Place();
        var size=new Size(Width,Height);
        stage.Measure(size);stage.Arrange(new Rect(size));stage.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Width*2,(int)Height*2,192,192,PixelFormats.Pbgra32);
        bitmap.Render(stage);
        var file=new PngBitmapEncoder();file.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(filename))file.Save(f);
    }
    void Check(){
        accounts=null;Draw();TestMotion();
        TestChat();
        if(info==null || !info.Fresh)throw new Exception("未获得额度");
        if(amount[0].Text!=info.windows[0].Percent)throw new Exception("显示异常");
        foreach(var frame in frames)if(frame.PixelWidth!=440 || frame.PixelHeight!=448)throw new Exception("表情尺寸错误");
        for(int i=0;i<6;i++){React(i,2);if(dragon.Source!=frames[i])throw new Exception("表情切换失败");}
        Touch();Touch();Touch();if(dragon.Source!=frames[5])throw new Exception("连点失败");
        foreach(var screen in Forms.Screen.AllScreens){
            var a=Area(screen);
            for(int j=0;j<4;j++)foreach(int corner in new[]{0,1,2,3}){
                opt.Size=j;opt.X=(corner%2==0?a.Left+1:a.Right-1);opt.Y=corner<2?a.Top+1:a.Bottom-1;Place();
                foreach(var child in new FrameworkElement[]{dragon,badge,card}){
                    var box=new Rect(Left+Canvas.GetLeft(child),Top+Canvas.GetTop(child),child.Width,child.Height);
                    if(!a.Contains(box))throw new Exception("窗口越界");
                }
                Say(25,true);
                for(int i=0;i<Windups[25].Length;i++)NextBeat();
                double width=dragon.Width*registration.Matrix.M11;
                double center=Left+Canvas.GetLeft(dragon)+dragon.Width/2;
                if(width<1.6*Sizes[j] || center-width/2<Math.Max(Left,a.Left) ||
                   center+width/2>Math.Min(Left+Width,a.Right))throw new Exception("双人动作缩小或越界");
                Dismiss();
                if(!registration.Matrix.IsIdentity || dragon.Width!=Sizes[j])
                    throw new Exception("取消动作后缩放未恢复");
            }
        }
        info.observedAt-=200000;Draw();if(amount[0].Text!="—")throw new Exception("过期检查失败");
        info=null;Draw();if(amount[0].Text!="—")throw new Exception("空值检查失败");
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==2 && args[0]=="--gallery"){new Pet(true).GalleryPreview(args[1]);return 0;}
            if(args.Length==1 && args[0]=="--stickers"){ExportStickers();return 0;}
            if(args.Length==2 && args[0]=="--bubble"){
                var demo=new Pet(true);demo.Place();demo.Say(25,true);for(int j=0;j<Windups[25].Length+4;j++)demo.NextBeat();demo.RenderPreview(args[1]);return 0;
            }
            if(args.Length==2 && args[0]=="--preview"){new Pet(true).RenderPreview(args[1]);return 0;}
            if(args.Length==1 && args[0]=="--check"){
                var app=new Pet(true);
                app.info=Feed.Query();
                app.Place();app.Check();return 0;
            }
            bool first;
            using(var single=new Mutex(true,@"Local\GPTLongniang_Desktop_Pet",out first))
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\GPTLongniang_Show")){
                if(!first){wake.Set();return 0;}
                var win=new Pet(false);
                var handler=ThreadPool.RegisterWaitForSingleObject(wake,delegate{
                    win.Dispatcher.BeginInvoke(new Action(delegate{win.Show();win.Expand(true);win.Activate();}));
                },null,-1,false);
                new Application().Run(win);handler.Unregister(null);
            }
            return 0;
        }catch(Exception e){
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(Path.ChangeExtension(FilePath,"log"),e.ToString());
            if(args.Length==0)MessageBox.Show("启动失败，请查看 "+Path.ChangeExtension(FilePath,"log"),"GPT龙娘");
            return 1;
        }
    }
}
