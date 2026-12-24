using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using Forms=System.Windows.Forms;

sealed partial class Pet {
    const int GalleryWidth=534, GalleryHeight=556;
    Window gallery;
    readonly Button[] tiles=new Button[26];
    readonly Border[] cards=new Border[26];
    int chosenTile=-1;
    static Button FlatButton(FrameworkElement visual,string title){
        var host=new FrameworkElementFactory(typeof(ContentPresenter));
        var b=new Button{Cursor=Cursors.Hand,Content=visual,Template=new ControlTemplate(typeof(Button)){VisualTree=host}};
        AutomationProperties.SetName(b,title);
        return b;
    }
    void StyleTile(int i){
        var cardVisual=cards[i];
        bool selected=chosenTile==i;
        bool hot=tiles[i].IsMouseOver || tiles[i].IsKeyboardFocused;
        cardVisual.Background=Paint(selected?"#EBDFFF":hot?"#F1EAFF":i<6?"#FFF8FC":"#FFFFFF");
        cardVisual.BorderBrush=Paint(selected?"#9263DE":hot?"#CBAFF9":i<6?"#F1DDEB":"#EAE5F3");
    }
    void Pick(int index){
        int old=chosenTile;chosenTile=index;
        if(old>=0)StyleTile(old);
        StyleTile(index);
        Say(index,true);
    }
    Border GalleryContent(){
        var frame=Box("#FBF9FF",20);
        frame.Width=GalleryWidth;frame.Height=GalleryHeight;
        frame.Background=new LinearGradientBrush(Paint("#F2ECFF").Color,Paint("#FCFBFF").Color,85);
        frame.BorderBrush=Paint("#D7CCEF");frame.BorderThickness=new Thickness(1);
        var layout=new Canvas();frame.Child=layout;
        var titleBar=new Canvas{Background=Brushes.Transparent};
        titleBar.MouseLeftButtonDown+=delegate{if(gallery!=null && Mouse.LeftButton==MouseButtonState.Pressed)gallery.DragMove();};
        At(layout,titleBar,0,0,477,56);
        At(titleBar,new Image{Source=stickers[9],Stretch=Stretch.Uniform},16,10,38,38);
        At(titleBar,Label("GPT龙娘表情包",18,Ink,true),62,15);
        var total=Box("#E7DDFC",11);
        var count=Label("26",12,"#7244B7",true);count.TextAlignment=TextAlignment.Center;total.Child=count;
        At(titleBar,total,211,18,34,22);
        At(titleBar,Label("点击播放  ·  可连续切换",12,Muted),332,20);
        var closeVisual=Box("#E9E1FA",15);
        var glyph=Label("\uE711",12,"#5E497B",true);glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");glyph.HorizontalAlignment=HorizontalAlignment.Center;
        closeVisual.Child=glyph;closeVisual.Width=closeVisual.Height=29;
        var close=FlatButton(closeVisual,"关闭");
        close.Click+=delegate{if(gallery!=null)gallery.Close();};
        close.MouseEnter+=delegate{closeVisual.Background=Paint("#D9C9F7");};
        close.MouseLeave+=delegate{closeVisual.Background=Paint("#E9E1FA");};
        At(layout,close,486,14,29,29);
        for(int i=0;i<tiles.Length;i++){
            int index=i;
            bool special=i>=24;
            var b=cards[i]=Box("#FFFFFF",13);
            b.BorderThickness=new Thickness(1.3);b.Width=special?245:76;b.Height=89;
            var row=new StackPanel{Orientation=special?Orientation.Horizontal:Orientation.Vertical,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            b.Child=row;
            var icon=new Image{Source=stickers[i],Stretch=Stretch.Uniform,Width=special?102:61,Height=special?72:60};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            row.Children.Add(icon);
            var label=Label(Titles[i],special?13:12,i<6?"#90436A":Ink,special);
            label.TextAlignment=TextAlignment.Center;label.Margin=special?new Thickness(8,0,0,0):new Thickness(0,3,0,0);
            row.Children.Add(label);
            var tile=tiles[i]=FlatButton(b,Titles[i]);
            tile.Click+=delegate{Pick(index);};
            tile.MouseEnter+=delegate{StyleTile(index);};
            tile.MouseLeave+=delegate{StyleTile(index);};
            tile.IsKeyboardFocusedChanged+=delegate{StyleTile(index);};
            StyleTile(i);
            At(layout,tile,17+(special?(i-24)*253:i%6*84),58+(special?4:i/6)*97,b.Width,b.Height);
        }
        return frame;
    }
    void OpenGallery(){
        if(gallery!=null){gallery.Activate();return;}
        if(!IsVisible)Show();
        StopAction();Dismiss();Expand(false);Place();
        var a=Area(Forms.Screen.PrimaryScreen);
        foreach(var monitor in Forms.Screen.AllScreens){
            var r=Area(monitor);if(r.Contains(opt.X,opt.Y)){a=r;break;}
        }
        double side=Math.Max(a.Right-opt.X,opt.X-a.Left);
        double scale=Math.Min(1,Math.Min((a.Height-22)/GalleryHeight,(side-158)/GalleryWidth));
        scale=Fit(scale,.56,1);
        double w=GalleryWidth*scale,h=GalleryHeight*scale;
        bool right=opt.X-a.Left<a.Right-opt.X;
        double left=right?opt.X+155:opt.X-155-w;
        var pane=gallery=new Window{Owner=this,ShowInTaskbar=false,Topmost=Topmost,WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,
            Title="GPT龙娘表情包",FontFamily=FontFamily,Width=w,Height=h,
            Left=Fit(left,a.Left+8,a.Right-w-8),Top=Fit(opt.Y-h/2,a.Top+8,a.Bottom-h-8),
            Content=new Viewbox{Child=GalleryContent()}};
        pane.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape)pane.Close();};
        pane.Deactivated+=delegate{if(pane.IsVisible)pane.Close();};
        pane.Closed+=delegate{
            gallery=null;
            nextWalk=DateTime.Now.AddSeconds(9);
            if(IsVisible && !Speaking && opt.Pin)Expand(true);
        };
        pane.Show();pane.Activate();
    }
    void GalleryPreview(string filename){
        var root=GalleryContent();
        var size=new Size(GalleryWidth,GalleryHeight);
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        var output=new RenderTargetBitmap(GalleryWidth*2,GalleryHeight*2,192,192,PixelFormats.Pbgra32);
        output.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(output));
        using(var f=File.Create(filename))png.Save(f);
    }
}
