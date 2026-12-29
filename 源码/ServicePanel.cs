using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

sealed partial class Pet {
    ServiceList services=new ServiceList();
    bool serviceStoreFailed;
    readonly Dictionary<string,UsageResult> readings=new Dictionary<string,UsageResult>();
    readonly HashSet<string> loading=new HashSet<string>();
    readonly Canvas serviceCard=new Canvas{Visibility=Visibility.Collapsed};
    Window center;
    StackPanel serviceRows;
    TextBlock serviceNote;
    bool adding;
    ServiceAccount SelectedService {get{return services.Accounts.FirstOrDefault(a=>a.Id==services.Pinned);}}
    void LoadServices(){
        if(preview)return;
        try{services=ServiceList.Load();}
        catch{serviceStoreFailed=true;}
    }
    bool StoreServices(List<ServiceAccount> accounts,string selected){
        var next=new ServiceList{Accounts=accounts,Pinned=selected};
        try{
            if(!preview)next.Save();
            services=next;
            return true;
        }catch{if(serviceNote!=null)serviceNote.Text="保存失败，请检查本机目录权限";return false;}
    }
    void PinService(string id){
        if(serviceStoreFailed || !StoreServices(services.Accounts,id))return;
        lastRender="";Draw();Expand(true);RenderServices();
        if(id!="")RefreshService(SelectedService,false);
    }
    void RefreshService(ServiceAccount a,bool force){
        if(a==null || preview || loading.Contains(a.Id))return;
        UsageResult prev;
        if(!force && readings.TryGetValue(a.Id,out prev) && (DateTime.Now-prev.Time).TotalMinutes<5)return;
        loading.Add(a.Id);
        Task.Run(()=>UsageApi.Fetch(a)).ContinueWith(t=>{
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate{
                loading.Remove(a.Id);
                if(!services.Accounts.Contains(a))return;
                readings[a.Id]=t.IsFaulted?UsageResult.Fail("暂时无法查询"):t.Result;
                if(SelectedService==a){lastRender="";Draw();}
                RenderServices();
            }));
        });
    }
    void UpdateServices(bool force){
        foreach(var a in services.Accounts)if(center!=null || a.Id==services.Pinned)RefreshService(a,force);
    }
    void RefreshSelected(){
        var a=SelectedService;
        if(a==null)Query();else{RefreshService(a,true);lastRender="";Draw();}
    }
    void DrawService(ServiceAccount a){
        string key="service:"+a.Id+loading.Contains(a.Id);
        if(lastRender==key)return;
        lastRender=key;
        single.Visibility=duo.Visibility=Visibility.Collapsed;
        serviceCard.Visibility=Visibility.Visible;serviceCard.Children.Clear();
        UsageResult r;
        if(!readings.TryGetValue(a.Id,out r))r=new UsageResult("正在获取","—","");
        string color=r.Error==null?"#6745B2":"#AD4968";
        heading.Text=a.Name;
        At(serviceCard,Label(r.Label,12,Muted,true),0,1,236);
        var big=Label(r.Value,26,color,true);big.ToolTip=r.Value;
        At(serviceCard,big,0,19,236);
        if(r.RemainingFraction.HasValue)At(serviceCard,CouponMeter(r.RemainingFraction.Value),0,53,236,5);
        var caption=Label(r.Error??r.Detail,12,r.Error==null?Muted:color);
        caption.ToolTip=caption.Text;
        At(serviceCard,caption,0,60,236);
        if(r.Usage!=null){
            var usage=Label(r.Usage,11,Muted);usage.ToolTip=r.Usage;At(serviceCard,usage,0,81,236);
        }
        status.Text=loading.Contains(a.Id)?"正在更新…":r.Error!=null?"点击刷新重试":"更新于 "+r.Time.ToString("HH:mm");
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var title=Label(a.Name,11,Muted,true);title.MaxWidth=62;
        var amountLabel=Label("  "+r.Value,12,color,true);amountLabel.MaxWidth=76;
        line.Children.Add(title);line.Children.Add(amountLabel);
        badge.Child=line;badge.ToolTip=a.Name+" · "+r.Label+" "+r.Value+"\n"+caption.Text;
        var tip="GPT龙娘 · "+a.Name+" "+r.Value;
        tray.Text=tip.Substring(0,Math.Min(63,tip.Length));
    }
    static Button ServiceButton(string title,Action click,bool accent=false){
        var button=new Button{Content=title,FontSize=12,FontWeight=FontWeights.SemiBold,
            Height=32,Padding=new Thickness(13,0,13,0),Cursor=Cursors.Hand,
            Foreground=Paint(accent?"#FFFFFF":"#644799"),Background=Paint(accent?"#7451C5":"#F0EAFC")};
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(content);
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        button.MouseEnter+=delegate{button.Background=Paint(accent?"#6040AE":"#E4D8FC");};
        button.MouseLeave+=delegate{button.Background=Paint(accent?"#7451C5":"#F0EAFC");};
        if(click!=null)button.Click+=delegate{click();};
        return button;
    }
    static TextBlock Note(string text){
        var t=Label(text,12,Muted);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=19;
        return t;
    }
    static Border Tile(){
        var b=Box("#FFFFFF",16);b.BorderBrush=Paint("#E6DFF3");b.BorderThickness=new Thickness(1);
        b.Padding=new Thickness(15,12,15,12);b.Margin=new Thickness(0,0,0,10);return b;
    }
    static Border CouponMeter(double fraction){
        var rail=Box("#EDE8F8",4);
        var bar=Box("#8862DB",4);
        bar.HorizontalAlignment=HorizontalAlignment.Left;
        bar.Background=fraction<=.15?Gradient("#EE946A","#DB5479"):Gradient("#8061D7","#B284F1");
        rail.SizeChanged+=delegate{bar.Width=rail.ActualWidth*fraction;};
        rail.Child=bar;
        return rail;
    }
    TextBlock codexSummary;
    void UpdateSummary(){
        if(center==null || adding || codexSummary==null)return;
        if(accounts!=null){
            var limits=CurrentLimits(ActiveAccount(accounts,info));
            var now=(DateTime.UtcNow-Snapshot.Epoch).TotalMilliseconds;
            codexSummary.Text=string.Join("\n",Enumerable.Range(0,2).Select(i=>
                (i==0?"A":"B")+"    "+string.Join("     ",limits.Skip(i*2).Take(2).Select(w=>w.ShortName+"  "+
                (w.Expired || now-w.observed>86400000?"—":w.Percent+(now-w.observed>900000?" (缓存)":""))))));
        }else codexSummary.Text=info!=null && info.Fresh?
            string.Join("     ",info.windows.Select(w=>w.ShortName+"  "+(w.Expired?"—":w.Percent))):busy?"正在更新…":"暂无有效记录";
    }
    void RenderServices(){
        if(center==null || adding)return;
        serviceRows.Children.Clear();
        serviceNote.Text=serviceStoreFailed?"无法解密本机账户文件，已暂停写入":"打开面板或设为常显后，每 5 分钟更新";
        var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
        var add=ServiceButton("＋ 添加平台",delegate{EditService(null);},true);
        add.IsEnabled=!serviceStoreFailed;DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);
        var refresh=ServiceButton("全部刷新",delegate{Query();UpdateServices(true);RenderServices();});
        refresh.HorizontalAlignment=HorizontalAlignment.Left;
        top.Children.Add(refresh);serviceRows.Children.Add(top);
        AddServiceTile(null);
        foreach(var a in services.Accounts)AddServiceTile(a);
        if(services.Accounts.Count==0){
            var welcome=Tile();var stack=new StackPanel();
            stack.Children.Add(Label("连接你的第一个 API 账户",15,Ink,true));
            var note=Note("阿里云百炼、DeepSeek、Kimi、OpenRouter 等平台可以分开添加。每张卡片都会注明统计范围。");
            note.Margin=new Thickness(0,6,0,12);stack.Children.Add(note);
            var start=ServiceButton("添加阿里云百炼  →",delegate{EditService(null);});
            start.HorizontalAlignment=HorizontalAlignment.Left;start.IsEnabled=!serviceStoreFailed;
            stack.Children.Add(start);welcome.Child=stack;serviceRows.Children.Add(welcome);
        }
    }
    void AddServiceTile(ServiceAccount a){
        string id=a==null?"":a.Id;
        bool selected=services.Pinned==id;
        var tile=Tile();
        if(selected){tile.BorderBrush=Paint("#BCA2F1");tile.Background=Gradient("#F6F1FF","#FFFFFF");}
        var stack=new StackPanel();tile.Child=stack;
        var title=new DockPanel();
        var pin=ServiceButton(selected?"✓ 桌宠常显":"设为常显",delegate{PinService(id);},selected);
        pin.IsEnabled=!selected;DockPanel.SetDock(pin,Dock.Right);title.Children.Add(pin);
        title.Children.Add(Label(a==null?"Codex  ·  订阅额度":a.Name,15,Ink,true));stack.Children.Add(title);
        if(a==null){
            codexSummary=Note("");codexSummary.Margin=new Thickness(0,7,0,3);
            stack.Children.Add(codexSummary);UpdateSummary();
        }else{
            UsageResult r;readings.TryGetValue(id,out r);
            bool waiting=loading.Contains(id);
            var label=Label(r==null?"—":r.Value,23,r!=null && r.Error!=null?"#AB4261":"#6144AD",true);
            label.Margin=new Thickness(0,2,0,2);stack.Children.Add(label);
            if(r!=null && r.RemainingFraction.HasValue){
                var meter=CouponMeter(r.RemainingFraction.Value);
                meter.Height=7;meter.Margin=new Thickness(0,4,0,9);stack.Children.Add(meter);
            }
            var desc=Note(r==null?"正在查询…":r.Error??(r.Label+"  ·  "+r.Detail));
            if(r!=null && r.Error!=null)desc.Foreground=Paint("#B33C5F");
            stack.Children.Add(desc);
            if(r!=null && r.Usage!=null)stack.Children.Add(Note(r.Usage));
            var bar=new DockPanel{Margin=new Thickness(0,10,0,0)};
            var edit=ServiceButton("设置",delegate{EditService(a);});
            DockPanel.SetDock(edit,Dock.Right);bar.Children.Add(edit);
            var refresh=ServiceButton("刷新",delegate{RefreshService(a,true);RenderServices();});
            refresh.IsEnabled=!waiting;refresh.Margin=new Thickness(0,0,6,0);
            DockPanel.SetDock(refresh,Dock.Right);bar.Children.Add(refresh);
            bar.Children.Add(Label(UsageApi.Names[a.Kind]+"  ·  "+(waiting?"更新中":r==null?"待更新":r.Time.ToString("HH:mm")),11,Muted));
            stack.Children.Add(bar);
        }
        serviceRows.Children.Add(tile);
    }
    static void Input(StackPanel stack,string title,Control field){
        var label=Label(title,12,Ink,true);label.Margin=new Thickness(0,6,0,3);
        stack.Children.Add(label);
        field.Height=32;field.FontSize=13;field.Padding=new Thickness(8,4,8,4);
        field.VerticalContentAlignment=VerticalAlignment.Center;
        field.BorderBrush=Paint("#DCD3F2");field.Background=Paint("#FDFBFF");field.Foreground=Paint(Ink);
        stack.Children.Add(field);
    }
    static void OpenBailian(){
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(UsageApi.ConsoleUrl){UseShellExecute=true});}
        catch{MessageBox.Show("请在浏览器打开 "+UsageApi.ConsoleUrl);}
    }
    void EditService(ServiceAccount old){
        adding=true;serviceRows.Children.Clear();
        serviceNote.Text="凭据由 Windows 当前用户加密保存";
        var back=ServiceButton("‹  全部账户",delegate{adding=false;RenderServices();});
        back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new Thickness(0,0,0,10);
        serviceRows.Children.Add(back);
        var box=Tile();var form=new StackPanel();box.Child=form;serviceRows.Children.Add(box);
        var kinds=UsageApi.Names.Keys.ToList();
        var pick=new ComboBox{ItemsSource=kinds.Select(k=>UsageApi.Names[k]).ToArray(),
            SelectedIndex=old==null?kinds.IndexOf("ali"):kinds.IndexOf(old.Kind),IsEnabled=old==null};
        var alias=new TextBox{MaxLength=18,Text=old==null?"":old.Alias};
        var secret=new PasswordBox{MaxLength=4096};
        var extra=new TextBox{Text=old==null?"":old.Extra};
        var filter=new TextBox{Text=old==null?"":old.Filter};
        var path=new TextBox{Text=old==null?"":old.Path};
        var unit=new TextBox{MaxLength=10,Text=old==null?"":old.Unit};
        var type=new ComboBox{ItemsSource=new[]{"剩余额度","已用量"},SelectedIndex=old!=null && old.Filter=="used"?1:0};
        var fields=new StackPanel();var result=Note("");
        var save=ServiceButton(old==null?"测试连接并添加":"验证并保存",null,true);
        var done=new CheckBox{Content="在桌宠脚下常显该账户",IsChecked=old==null || old.Id==services.Pinned,Foreground=Paint(Ink),Margin=new Thickness(0,12,0,6)};
        Input(form,"平台",pick);form.Children.Add(fields);
        Action fillFields=delegate{
            fields.Children.Clear();secret.Clear();result.Text="";
            string k=kinds[pick.SelectedIndex];
            var hint=Note(UsageApi.Hint(k));hint.Margin=new Thickness(0,7,0,0);fields.Children.Add(hint);
            if(k=="ali"){
                var link=ServiceButton("百炼用量页  ↗",OpenBailian);link.HorizontalAlignment=HorizontalAlignment.Left;
                link.Margin=new Thickness(0,6,0,0);fields.Children.Add(link);
            }
            if(k=="ali" || k=="student")Input(fields,"RAM AccessKey ID",extra);
            if(k=="custom")Input(fields,"查询地址 · HTTPS GET",extra);
            if(k=="xai")Input(fields,"Team ID",extra);
            Input(fields,(k=="ali" || k=="student"?"AccessKey Secret":k=="xai"?"Management Key":"API Key")+
                (old!=null?"  ·  留空沿用原密钥":""),secret);
            if(k=="ali")Input(fields,"API Key ID  ·  选填，填账单中的 ID，勿填 sk-",filter);
            if(k=="student")Input(fields,"券 ID 或券号  ·  留空自动匹配并绑定",filter);
            if(k=="custom"){
                Input(fields,"数值字段  ·  例如 data.balance",path);
                Input(fields,"数据类型",type);Input(fields,"单位  ·  例如 CNY、USD、tokens",unit);
            }
            Input(fields,"显示名称  ·  可选",alias);
        };
        pick.SelectionChanged+=delegate{extra.Clear();filter.Clear();path.Clear();unit.Clear();fillFields();};
        fillFields();form.Children.Add(done);form.Children.Add(result);
        save.Margin=new Thickness(0,8,0,0);form.Children.Add(save);
        save.Click+=async delegate{
            string kind=kinds[pick.SelectedIndex];
            var a=new ServiceAccount{Kind=kind,Alias=alias.Text.Trim(),Key=secret.Password.Trim(),
                Extra=extra.Text.Trim(),Filter=kind=="custom"?(type.SelectedIndex==1?"used":"left"):filter.Text.Trim(),
                Unit=unit.Text.Trim(),Path=path.Text.Trim()};
            if(old!=null && a.Key==""){
                if(old.Extra!=a.Extra){result.Text="地址或身份已更改，请重新填写密钥";return;}
                a.Key=old.Key;
            }
            try{UsageApi.Validate(a);}catch(UsageProblem e){result.Text=e.Message;return;}
            form.IsEnabled=false;back.IsEnabled=false;result.Text="正在查询，请稍候…";
            var owner=center;
            var reading=await Task.Run(()=>UsageApi.Fetch(a));
            if(center!=owner)return;
            form.IsEnabled=back.IsEnabled=true;
            if(reading.Error!=null){result.Text=reading.Error;result.Foreground=Paint("#B43E62");return;}
            if(kind=="student")a.Filter=reading.CouponId;
            var list=services.Accounts.ToList();
            if(old==null)list.Add(a);else list[list.IndexOf(old)]=a;
            string selected=done.IsChecked==true?a.Id:old!=null && services.Pinned==old.Id?"":services.Pinned;
            if(!StoreServices(list,selected))return;
            if(old!=null)readings.Remove(old.Id);
            readings[a.Id]=reading;secret.Clear();adding=false;lastRender="";
            Draw();RenderServices();Expand(true);
        };
        if(old!=null){
            var remove=ServiceButton("移除账户",delegate{
                if(MessageBox.Show(center,"移除这个账户和本机保存的凭据？","移除账户",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                var list=services.Accounts.Where(x=>x!=old).ToList();
                if(!StoreServices(list,services.Pinned==old.Id?"":services.Pinned))return;
                readings.Remove(old.Id);adding=false;lastRender="";Draw();RenderServices();
            });
            remove.Foreground=Paint("#A83E5D");remove.Margin=new Thickness(0,8,0,0);form.Children.Add(remove);
        }
    }
    void OpenServices(){
        if(center!=null){center.Activate();return;}
        StopAction();Dismiss();Expand(false);
        var bounds=SystemParameters.WorkArea;
        var pane=center=new Window{Title="龙娘 · AI 额度",Owner=this,ShowInTaskbar=false,Topmost=Topmost,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,
            FontFamily=FontFamily,Width=Math.Min(450,bounds.Width-10),Height=Math.Min(714,bounds.Height-14),
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var outer=Box("#F7F5FC",22);outer.Margin=new Thickness(10);Decorate(outer);
        var main=new DockPanel();outer.Child=main;pane.Content=outer;
        var head=Box("#F0E9FF",20);head.Background=Gradient("#ECE2FF","#F7F5FC");head.Margin=new Thickness(1);
        head.MouseLeftButtonDown+=delegate{pane.DragMove();};
        var row=new DockPanel{Margin=new Thickness(16,13,15,14)};head.Child=row;
        var close=ServiceButton("✕",pane.Close);DockPanel.SetDock(close,Dock.Right);row.Children.Add(close);
        var face=new Image{Source=frames[0],Width=56,Height=58,Margin=new Thickness(0,0,10,0)};
        RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);row.Children.Add(face);
        var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        group.Children.Add(Label("AI 额度",20,Ink,true));serviceNote=Label("",11,Muted);
        group.Children.Add(serviceNote);row.Children.Add(group);
        DockPanel.SetDock(head,Dock.Top);main.Children.Add(head);
        serviceRows=new StackPanel{Margin=new Thickness(16,10,14,12)};
        var scroll=new ScrollViewer{Content=serviceRows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        main.Children.Add(scroll);
        pane.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape)pane.Close();};
        pane.Closed+=delegate{center=null;codexSummary=null;serviceRows=null;serviceNote=null;adding=false;if(opt.Pin && IsVisible)Expand(true);};
        UpdateServices(false);RenderServices();pane.Show();pane.Activate();
    }
}
