# Build the Windows icon from Ada's two ribbon shapes at native shell sizes.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing,System.Drawing.Common,System.Drawing.Primitives,System.Runtime,System.Runtime.InteropServices,System.ComponentModel.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus -TypeDefinition @'
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
public static class AdaIconBuilder {
    static byte[] Frame(int size) {
        using(var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb))
        using(var output=new MemoryStream()) {
            int n=size<=64?16:6;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                int count=0;
                double r=0,g=0,b=0;
                for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                    double u=(x+(i+.5)/n)*256/size, v=(y+(j+.5)/n)*256/size;
                    double d=(u-128)*(u-128)+(v-128)*(v-128);
                    if(d>127*127)continue;
                    count++;
                    double t=(v-52)/146;
                    if(v>=52 && v<=212-(u-8)*.26 && u>=112-.49*(v-52) && u<=148-.48*(v-52)){
                        r+=117-58*t;g+=255-13*t;b+=220-25*t;
                    }else if(v>=52 && v<=196 && u<=148+.48*(v-52) && u>=112+.44*(v-52)){
                        r+=18+25*t;g+=164+60*t;b+=139+29*t;
                    }else{
                        double glow=Math.Max(0,1-d/16129);
                        r+=3+2*glow;g+=15+14*glow;b+=24+12*glow;
                    }
                }
                if(count>0)bitmap.SetPixel(x,y,Color.FromArgb((int)Math.Round(count*255.0/(n*n)),
                    (int)(r/count),(int)(g/count),(int)(b/count)));
            }
            bitmap.Save(output,ImageFormat.Png);
            return output.ToArray();
        }
    }
    public static void Build(string path) {
        int[] sizes={16,20,24,28,30,32,36,40,44,48,56,60,64,72,80,96,128,192,256};
        var images=Array.ConvertAll(sizes,Frame);
        using(var w=new BinaryWriter(File.Create(path))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);
                w.Write((short)1);w.Write((short)32);
                w.Write(images[i].Length);w.Write(offset);offset+=images[i].Length;
            }
            foreach(var data in images)w.Write(data);
        }
    }
}
'@
[AdaIconBuilder]::Build((Join-Path $PSScriptRoot 'Ada.ico'))
