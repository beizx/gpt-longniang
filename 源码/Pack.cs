using System;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Resources;
using System.IO;

// Build tool only. Split the large atlases once so the desktop process can
// decode a single pose without holding a reference to an entire sheet.
sealed partial class Pet {
    static void WriteFrames(ResourceWriter output,string prefix,BitmapSource[] images){
        for(int i=0;i<images.Length;i++){
            if(images[i]==null)continue;
            var image=new PngBitmapEncoder();
            image.Frames.Add(BitmapFrame.Create(images[i]));
            var data=new MemoryStream();
            image.Save(data);data.Position=0;
            output.AddResource(prefix+i,data,true);
        }
    }
    public static void Pack(string path){
        using(var output=new ResourceWriter(path)){
            var recovery=new BitmapSource[68];
            var propFrames=new BitmapSource[26*8];
            var cycles=new BitmapSource[32];
            var poses=new BitmapSource[12];
            var turn=new BitmapSource[12];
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
            var landing=Atlas("moves");
            for(int i=8;i<12;i++)poses[i]=Cell(landing,362*(i%4)+6,722,350);
            for(int set=0;set<2;set++){
                var atlas=Atlas(set==0?"walk16":"fly16");
                for(int i=0;i<16;i++){
                    int col=i%4,row=i/4;
                    int x=new[]{0,313,627,940}[col]+(set==0?4:3);
                    int y=(set==0?new[]{3,317,631,942}:new[]{12,324,639,951})[row];
                    if(set==0){if(i>=4)x+=i%2;y+=WalkY[row];}
                    else{x+=FlyX[i];y+=FlyY[i];}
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
            WriteFrames(output,"r",recovery);
            WriteFrames(output,"p",propFrames);
            WriteFrames(output,"c",cycles);
            WriteFrames(output,"s",poses);
            WriteFrames(output,"t",turn);
        }
    }
    static readonly string[] StripNames={"hearts","cheer","action0","action1","action2","action3","action4","unmask"};
    // Measured from the stationary part of the face, independent of wing and boot positions.
    static readonly int[] FlyX={0,-2,-4,-6,0,-1,-4,-5,0,-2,-3,-5,1,-1,-3,-5};
    static readonly int[] FlyY={0,0,0,0,0,0,0,0,-3,-3,-3,-3,-3,-3,-4,-3};
    static readonly int[] WalkY={0,0,-1,2};
}
class PackSprites {
    [STAThread] public static void Main(string[] args){Pet.Pack(args[0]);}
}
