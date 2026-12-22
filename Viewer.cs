using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("KDS Image Viewer")]
[assembly: AssemblyProduct("KDS Image Viewer")]
[assembly: AssemblyCompany("Kiely Drone Service")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

static class Native {
    const string V="libvips-42.dll", G="libgobject-2.0-0.dll", L="libglib-2.0-0.dll";
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool SetDllDirectory(string path);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern int vips_init(byte[] name);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern void vips_cache_set_max_mem(UIntPtr max);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern void vips_cache_set_max(int max);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern void vips_cache_set_max_files(int max);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern void vips_concurrency_set(int n);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vips_error_buffer();
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern void vips_error_clear();
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr vips_image_new_from_file(byte[] path, IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl, EntryPoint="vips_tiffload")] public static extern int Tiff(byte[] path,out IntPtr image,byte[] k1,int v1,byte[] k2,int v2,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl, EntryPoint="vips_jpegload")] public static extern int Jpeg(byte[] path,out IntPtr image,byte[] k1,int v1,byte[] k2,int v2,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_image_get_width(IntPtr image);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_image_get_height(IntPtr image);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_image_get_bands(IntPtr image);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_image_get_format(IntPtr image);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern UIntPtr vips_image_get_typeof(IntPtr image,byte[] key);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_image_get_int(IntPtr image,byte[] key,out int value);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_extract_area(IntPtr input,out IntPtr output,int left,int top,int width,int height,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_resize(IntPtr input,out IntPtr output,double scale,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_subsample(IntPtr input,out IntPtr output,int xfac,int yfac,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_colourspace(IntPtr input,out IntPtr output,int interpretation,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern int vips_cast(IntPtr input,out IntPtr output,int format,IntPtr end);
    [DllImport(V, CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr vips_image_write_to_memory(IntPtr image,out UIntPtr size);
    [DllImport(G, CallingConvention=CallingConvention.Cdecl)] public static extern void g_object_unref(IntPtr obj);
    [DllImport(L, CallingConvention=CallingConvention.Cdecl)] public static extern void g_free(IntPtr obj);
    public static byte[] U(string s){return Encoding.UTF8.GetBytes(s+"\0");}
    public static void Init(){
        string bin=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");
        if(Directory.Exists(bin)) SetDllDirectory(bin);
        Environment.SetEnvironmentVariable("VIPS_DISC_THRESHOLD","64m");
        // Disk spill files are managed by libvips and removed on close.
        if(vips_init(U("kds-image-viewer"))!=0) throw Error("Could not start image decoder");
        vips_cache_set_max_mem(new UIntPtr(128UL*1024*1024)); vips_cache_set_max(12);
        vips_cache_set_max_files(16); vips_concurrency_set(Math.Max(1,Math.Min(4,Environment.ProcessorCount/2)));
    }
    public static Exception Error(string prefix) {
        string s=Marshal.PtrToStringAnsi(vips_error_buffer()); vips_error_clear();
        return new IOException(prefix+(String.IsNullOrWhiteSpace(s)?".":": "+s.Trim()));
    }
    public static void Check(int code,string message){if(code!=0)throw Error(message);}
    public static void Release(IntPtr p){if(p!=IntPtr.Zero)g_object_unref(p);}
    public static int Meta(IntPtr p,string k){int v;return vips_image_get_typeof(p,U(k)).ToUInt64()!=0 && vips_image_get_int(p,U(k),out v)==0?v:0;}
}

// Session is confined to the background decoder thread. Only viewport-sized
// bitmaps cross into the UI thread, not the source raster.
sealed class Raster : IDisposable {
    public readonly string PathName;
    public readonly int Width,Height;
    public readonly long Bytes;
    public readonly bool Geo, IsTiff, IsJpeg;
    class Level { public IntPtr Image; public int Width,Height; public Level(IntPtr p){Image=p;Width=Native.vips_image_get_width(p);Height=Native.vips_image_get_height(p);} }
    readonly List<Level> levels=new List<Level>(); RawRgbaTiff raw;
    public Raster(string path){
        PathName=path; Bytes=new FileInfo(path).Length;
        using(var fs=File.OpenRead(path)){
            byte[] b=new byte[4]; if(fs.Read(b,0,4)<4)throw new IOException("Image is empty or incomplete.");
            IsTiff=(b[0]==73&&b[1]==73&&(b[2]==42||b[2]==43)&&b[3]==0)||(b[0]==77&&b[1]==77&&b[2]==0&&(b[3]==42||b[3]==43));
            IsJpeg=b[0]==255&&b[1]==216;
        }
        IntPtr p=IntPtr.Zero;
        try {
            if(IsTiff){raw=RawRgbaTiff.TryOpen(path);if(raw!=null){Width=raw.Width;Height=raw.Height;Geo=TiffMetadata.HasGeoTags(path);return;}}
            if(IsTiff)Native.Check(Native.Tiff(Native.U(path),out p,Native.U("page"),0,Native.U("subifd"),-1,IntPtr.Zero),"Cannot open TIFF");
            else if(IsJpeg)Native.Check(Native.Jpeg(Native.U(path),out p,Native.U("shrink"),1,Native.U("autorotate"),1,IntPtr.Zero),"Cannot open JPEG");
            else {if(!String.Equals(System.IO.Path.GetExtension(path),".png",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a TIFF, GeoTIFF, JPEG or PNG image.");p=Native.vips_image_new_from_file(Native.U(path),IntPtr.Zero);if(p==IntPtr.Zero)throw Native.Error("Cannot open image");}
            Level baseLevel=new Level(p);levels.Add(baseLevel);p=IntPtr.Zero;Width=baseLevel.Width;Height=baseLevel.Height;
            if(Width<=0||Height<=0)throw new IOException("Invalid image dimensions.");
            Geo=IsTiff&&TiffMetadata.HasGeoTags(path);
            if(IsTiff){
                int n=Math.Min(16,Native.Meta(baseLevel.Image,"n-subifds"));
                for(int k=0;k<n;k++)TryTiffLevel(0,k);
                // Older pyramids often use main IFDs instead of SubIFDs.
                int pages=Math.Min(16,Native.Meta(baseLevel.Image,"n-pages"));
                for(int k=1;k<pages;k++)TryTiffLevel(k,-1);
            } else if(IsJpeg){
                foreach(int shrink in new[]{8}) {
                    IntPtr q=IntPtr.Zero;
                    if(Native.Jpeg(Native.U(path),out q,Native.U("shrink"),shrink,Native.U("autorotate"),1,IntPtr.Zero)==0) AddLevel(q); else {Native.Release(q);Native.vips_error_clear();}
                }
            }
            levels.Sort((a,b)=>b.Width.CompareTo(a.Width));
        } catch {Native.Release(p);Dispose();throw;}
    }
    void TryTiffLevel(int page,int sub){
        IntPtr q=IntPtr.Zero;
        if(Native.Tiff(Native.U(PathName),out q,Native.U("page"),page,Native.U("subifd"),sub,IntPtr.Zero)==0)AddLevel(q);
        else {Native.Release(q);Native.vips_error_clear();}
    }
    void AddLevel(IntPtr p){
        var l=new Level(p);
        // Reject unrelated pages / thumbnails that do not match the source aspect ratio.
        double factor=(double)l.Width/Width, fy=(double)l.Height/Height;
        if(l.Width<Width && l.Height<Height && factor>0 && Math.Abs(factor-fy)<=Math.Max(0.005,2.0/Math.Min(Width,Height)) && !levels.Exists(x=>x.Width==l.Width&&x.Height==l.Height))levels.Add(l);
        else Native.Release(p);
    }
    public int LevelCount {get{return raw!=null?1:levels.Count;}}
    public bool NeedsRefinement(Rectangle source,int outWidth,int outHeight){
        if(!IsTiff||raw!=null||(long)source.Width*source.Height<=32000000)return false;
        double target=Math.Max(outWidth/(double)source.Width,outHeight/(double)source.Height);
        return target<0.10&&target*Math.Max(Width,Height)<=4096.5;
    }
    public Bitmap Render(Rectangle source,int outWidth,int outHeight){return Render(source,outWidth,outHeight,false);}
    public Bitmap Render(Rectangle source,int outWidth,int outHeight,bool exactOverview){
        if(source.Width<=0||source.Height<=0)throw new IOException("Empty image region.");
        outWidth=Math.Max(1,Math.Min(4096,outWidth));outHeight=Math.Max(1,Math.Min(4096,outHeight));
        // Choose the smallest embedded level that still meets the requested display resolution.
        if(raw!=null)return raw.Render(source,outWidth,outHeight);
        double target=Math.Min(1.0,Math.Max((double)outWidth/source.Width,(double)outHeight/source.Height));
        Level l=levels[0];
        // Native pixels and intermediate downsampling use the base raster; use overviews only for genuinely low-resolution display.
        if(!exactOverview&&(NeedsRefinement(source,outWidth,outHeight)||(IsJpeg&&target<=0.125)))foreach(var candidate in levels) if((double)candidate.Width/Width>=target && (double)candidate.Height/Height>=target)l=candidate;
        double fx=(double)l.Width/Width,fy=(double)l.Height/Height;
        int x=Math.Max(0,(int)Math.Floor(source.X*fx)),y=Math.Max(0,(int)Math.Floor(source.Y*fy));
        int w=Math.Max(1,Math.Min(l.Width-x,(int)Math.Ceiling((source.X+(double)source.Width)*fx)-x));
        int h=Math.Max(1,Math.Min(l.Height-y,(int)Math.Ceiling((source.Y+(double)source.Height)*fy)-y));
        List<IntPtr> owned=new List<IntPtr>();IntPtr mem=IntPtr.Zero;
        try{
            IntPtr curr,q;
            Native.Check(Native.vips_extract_area(l.Image,out curr,x,y,w,h,IntPtr.Zero),"Read image region");owned.Add(curr);
            double scale=Math.Min((double)outWidth/w,(double)outHeight/h);
            // For giant TIFFs without overviews, subsample first to avoid huge intermediate images.
            if(!exactOverview && NeedsRefinement(source,outWidth,outHeight) && scale<0.08 && (long)w*h>32000000){int step=Math.Max(1,(int)Math.Floor(0.5/scale));step=Math.Min(step,Math.Min(w,h));if(step>1){
                Native.Check(Native.vips_subsample(curr,out q,step,step,IntPtr.Zero),"Read reduced image");owned.Add(q);curr=q;
                scale=Math.Min((double)outWidth/Native.vips_image_get_width(curr),(double)outHeight/Native.vips_image_get_height(curr));
            }}
            if(Math.Abs(scale-1.0)>0.001){Native.Check(Native.vips_resize(curr,out q,scale,IntPtr.Zero),"Resize image");owned.Add(q);curr=q;}
            // libvips understands RGB16, grayscale, CMYK and standard RGB/alpha TIFFs.
            if(Native.vips_colourspace(curr,out q,22,IntPtr.Zero)==0){owned.Add(q);curr=q;}else Native.vips_error_clear();
            if(Native.vips_image_get_format(curr)!=0){Native.Check(Native.vips_cast(curr,out q,0,IntPtr.Zero),"Convert image to display pixels");owned.Add(q);curr=q;}
            int aw=Native.vips_image_get_width(curr),ah=Native.vips_image_get_height(curr),bands=Native.vips_image_get_bands(curr);
            if(aw<=0||ah<=0||bands<=0||aw>8192||ah>8192||((long)aw*ah*bands)>256L*1024*1024)throw new IOException("Decoded view is too large.");
            UIntPtr sz;mem=Native.vips_image_write_to_memory(curr,out sz);if(mem==IntPtr.Zero)throw Native.Error("Decode image");
            if(sz.ToUInt64()<(ulong)aw*(ulong)ah*(ulong)bands)throw new IOException("Image decoder returned incomplete data.");
            Bitmap bm=new Bitmap(aw,ah,PixelFormat.Format32bppPArgb);
            try{
                BitmapData bd=bm.LockBits(new Rectangle(0,0,aw,ah),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                try{
                    byte[] row=new byte[checked(aw*bands)];byte[] bgra=new byte[aw*4];
                    for(int yy=0;yy<ah;yy++){
                        Marshal.Copy(IntPtr.Add(mem,checked(yy*row.Length)),row,0,row.Length);
                        for(int xx=0;xx<aw;xx++){
                            int i=xx*bands,o=xx*4;int rr=row[i],gg=bands>=3?row[i+1]:rr,bb=bands>=3?row[i+2]:rr;
                            int a=bands==4?row[i+3]:(bands==2?row[i+1]:255);
                            bgra[o]=(byte)((bb*a+127)/255);bgra[o+1]=(byte)((gg*a+127)/255);bgra[o+2]=(byte)((rr*a+127)/255);bgra[o+3]=(byte)a;
                        }
                        Marshal.Copy(bgra,0,IntPtr.Add(bd.Scan0,yy*bd.Stride),bgra.Length);
                    }
                }finally{bm.UnlockBits(bd);}
                if(bm.Width!=outWidth||bm.Height!=outHeight){
                    Bitmap fixedSize=new Bitmap(outWidth,outHeight,PixelFormat.Format32bppPArgb); using(Graphics g=Graphics.FromImage(fixedSize)){g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(bm,new Rectangle(0,0,outWidth,outHeight));}bm.Dispose();return fixedSize;
                }return bm;
            }catch{bm.Dispose();throw;}
        }finally{if(mem!=IntPtr.Zero)Native.g_free(mem);for(int i=owned.Count-1;i>=0;i--)Native.Release(owned[i]);}
    }
    public void Dispose(){if(raw!=null){raw.Dispose();raw=null;}foreach(var l in levels)Native.Release(l.Image);levels.Clear();}
}

// Targeted fallback for tiled 8-bit RGB + alpha JPEG TIFFs that TIFF loaders
// incorrectly ask libjpeg to convert to three-band RGB. Native libtiff RAW mode
// preserves all four stored bands, including the alpha. Original files are read-only.
sealed class RawRgbaTiff : IDisposable {
    const string T="libtiff-6.dll";
    [DllImport(T,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,EntryPoint="TIFFOpenW")] static extern IntPtr OpenW(string p,byte[] m);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl,EntryPoint="TIFFOpen")] static extern IntPtr Open8(byte[] p,byte[] m);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl)] static extern void TIFFClose(IntPtr t);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl)] static extern int TIFFIsTiled(IntPtr t);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl,EntryPoint="TIFFGetField")] static extern int Get32(IntPtr t,uint tag,out uint v);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl,EntryPoint="TIFFGetField")] static extern int Get16(IntPtr t,uint tag,out ushort v);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl,EntryPoint="TIFFGetField")] static extern int GetExtra(IntPtr t,uint tag,out ushort n,out IntPtr v);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl)] static extern int TIFFSetField(IntPtr t,uint tag,int value);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl)] static extern long TIFFTileSize(IntPtr t);
    [DllImport(T,CallingConvention=CallingConvention.Cdecl)] static extern long TIFFReadEncodedTile(IntPtr t,uint tile,byte[] buffer,long count);
    readonly string path; public readonly int Width,Height;
    readonly int tw,th,nx;readonly bool associated;
    IntPtr handle; Bitmap overview;int overviewFactor;
    static IntPtr Open(string path){
        IntPtr p;try{p=OpenW(path,Native.U("rM"));}catch(EntryPointNotFoundException){p=Open8(Native.U(path),Native.U("rM"));}return p;
    }
    static ushort Tag(IntPtr p,uint key,ushort fallback){ushort v;return Get16(p,key,out v)==1?v:fallback;}
    public static RawRgbaTiff TryOpen(string path){
        IntPtr p=IntPtr.Zero;
        try{
            p=Open(path);if(p==IntPtr.Zero)return null;
            if(TIFFIsTiled(p)==0||Tag(p,259,1)!=7||Tag(p,262,0)!=2||Tag(p,258,0)!=8||Tag(p,277,0)!=4||Tag(p,284,1)!=1)return null;
            ushort n;IntPtr extras;if(GetExtra(p,338,out n,out extras)!=1||n!=1||extras==IntPtr.Zero)return null;
            int a=Marshal.ReadInt16(extras);if(a!=1&&a!=2)return null;
            uint w,h,tw,th;
            if(Get32(p,256,out w)!=1||Get32(p,257,out h)!=1||Get32(p,322,out tw)!=1||Get32(p,323,out th)!=1||w==0||h==0||w>int.MaxValue||h>int.MaxValue||tw==0||th==0||tw>4096||th>4096)return null;
            if(TIFFSetField(p,65538,0)!=1||TIFFTileSize(p)!=(long)tw*th*4)return null;
            var obj=new RawRgbaTiff(path,p,(int)w,(int)h,(int)tw,(int)th,a==1);p=IntPtr.Zero;return obj;
        }finally{if(p!=IntPtr.Zero)TIFFClose(p);}
    }
    RawRgbaTiff(string p,IntPtr h,int w,int height,int tileW,int tileH,bool assoc){path=p;handle=h;Width=w;Height=height;tw=tileW;th=tileH;nx=(int)(((long)w+tw-1)/tw);associated=assoc;}
    IntPtr OpenThread(){IntPtr p=Open(path);if(p==IntPtr.Zero)throw new IOException("Cannot reopen TIFF tile stream.");if(TIFFSetField(p,65538,0)!=1){TIFFClose(p);throw new IOException("Cannot select native TIFF color mode.");}return p;}
    sealed class Job {public IntPtr Handle;public byte[] Tile;public Job(IntPtr p,int n){Handle=p;Tile=new byte[n];}}
    static int DivUp(int n,int d){return (int)(((long)n+d-1)/d);}
    static Bitmap Scale(Bitmap b,RectangleF source,int width,int height){
        Bitmap result=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        using(Graphics g=Graphics.FromImage(result)){g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var attr=new ImageAttributes()){attr.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(b,new Rectangle(0,0,width,height),source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,attr);}}
        return result;
    }
    public Bitmap Render(Rectangle source,int ow,int oh){
        // Reuse an accurate low-resolution overview, once generated for this open file.
        if(overview!=null&&source.Width/(double)ow>=overviewFactor&&source.Height/(double)oh>=overviewFactor)
            return Scale(overview,new RectangleF(source.X/(float)overviewFactor,source.Y/(float)overviewFactor,source.Width/(float)overviewFactor,source.Height/(float)overviewFactor),ow,oh);
        int factor=1;double reduction=Math.Min(source.Width/(double)ow,source.Height/(double)oh);
        // Keep a bounded intermediate. At normal zoom decode the actual source pixels.
        if((long)source.Width*source.Height>32000000){
            while(factor<32&&factor*2<=reduction&&tw%(factor*2)==0&&th%(factor*2)==0)factor*=2;
        }
        int left=source.X/factor*factor,top=source.Y/factor*factor;
        int right=Math.Min(Width,source.Right),bottom=Math.Min(Height,source.Bottom);
        int w=DivUp(right-left,factor),h=DivUp(bottom-top,factor);
        if((long)w*h>64000000)throw new IOException("Requested TIFF view exceeds the safe temporary image size.");
        byte[] pixels=new byte[checked(w*h*4)];
        int tx0=left/tw, tx1=(right-1)/tw, ty0=top/th, ty1=(bottom-1)/th;
        int total=checked((tx1-tx0+1)*(ty1-ty0+1));int stride=tx1-tx0+1;
        Action<int,Job> renderTile=(i,j)=>{
            int tx=tx0+i%stride,ty=ty0+i/stride;
            int x0=Math.Max(left,tx*tw),y0=Math.Max(top,ty*th),x1=Math.Min(right,(tx+1)*tw),y1=Math.Min(bottom,(ty+1)*th);
            long read=TIFFReadEncodedTile(j.Handle,(uint)((long)ty*nx+tx),j.Tile,j.Tile.Length);
            if(read!=j.Tile.Length)throw new IOException("Cannot decode TIFF tile "+tx+","+ty+".");
            for(int y=y0;y<y1;y+=factor)for(int x=x0;x<x1;x+=factor){
                int dst=(((y-top)/factor)*w+(x-left)/factor)*4;
                int sx=x-tx*tw,sy=y-ty*th;
                if(factor==1){int k=(sy*tw+sx)*4;int a=j.Tile[k+3];pixels[dst+3]=(byte)a;
                    pixels[dst]=(byte)(associated?j.Tile[k+2]:(j.Tile[k+2]*a+127)/255);
                    pixels[dst+1]=(byte)(associated?j.Tile[k+1]:(j.Tile[k+1]*a+127)/255);
                    pixels[dst+2]=(byte)(associated?j.Tile[k]:(j.Tile[k]*a+127)/255);continue;}
                // Area samples across each source block; preserve premultiplied alpha.
                int sr=0,sg=0,sb=0,sa=0,count=0,step=Math.Max(1,factor/8);
                for(int yy=sy;yy<Math.Min(sy+factor,y1-ty*th);yy+=step)for(int xx=sx;xx<Math.Min(sx+factor,x1-tx*tw);xx+=step){
                    int k=(yy*tw+xx)*4,a=j.Tile[k+3];sa+=a;count++;
                    if(associated){sr+=j.Tile[k];sg+=j.Tile[k+1];sb+=j.Tile[k+2];}
                    else{sr+=(j.Tile[k]*a+127)/255;sg+=(j.Tile[k+1]*a+127)/255;sb+=(j.Tile[k+2]*a+127)/255;}
                }
                pixels[dst]=(byte)(sb/count);pixels[dst+1]=(byte)(sg/count);pixels[dst+2]=(byte)(sr/count);pixels[dst+3]=(byte)(sa/count);
            }
        };
        int tileBytes=checked(tw*th*4);
        if(total<12){var j=new Job(handle,tileBytes);for(int i=0;i<total;i++)renderTile(i,j);}
        else{
            int workers=Math.Max(1,Math.Min(8,Environment.ProcessorCount/3));
            Parallel.For<Job>(0,total,new ParallelOptions{MaxDegreeOfParallelism=workers},()=>new Job(OpenThread(),tileBytes),(i,state,j)=>{renderTile(i,j);return j;},j=>TIFFClose(j.Handle));
        }
        Bitmap intermediate=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        try{
            BitmapData data=intermediate.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{for(int y=0;y<h;y++)Marshal.Copy(pixels,y*w*4,IntPtr.Add(data.Scan0,y*data.Stride),w*4);}finally{intermediate.UnlockBits(data);}
            if(factor==1&&source.X==left&&source.Y==top&&w==ow&&h==oh){Bitmap exact=intermediate;intermediate=null;return exact;}
            Bitmap scaled=Scale(intermediate,new RectangleF((source.X-left)/(float)factor,(source.Y-top)/(float)factor,source.Width/(float)factor,source.Height/(float)factor),ow,oh);
            if(source.X==0&&source.Y==0&&source.Width==Width&&source.Height==Height&&factor>=8){if(overview!=null)overview.Dispose();overview=intermediate;overviewFactor=factor;intermediate=null;}
            return scaled;
        }finally{if(intermediate!=null)intermediate.Dispose();}
    }
    public void Dispose(){if(overview!=null){overview.Dispose();overview=null;}if(handle!=IntPtr.Zero){TIFFClose(handle);handle=IntPtr.Zero;}}
}

// Read only the IFD entry identifiers to recognize georeferencing; no pixel loading.
static class TiffMetadata {
    public static bool HasGeoTags(string path){
        try{using(var f=File.OpenRead(path)){
            byte[] b=new byte[16];if(f.Read(b,0,16)<16)return false;
            bool le=b[0]==73;Func<byte[],int,int,ulong> read=(a,o,n)=>{ulong v=0;for(int j=0;j<n;j++)v=(v<<8)|a[o+(le?n-j-1:j)];return v;};
            bool big=read(b,2,2)==43;ulong off=read(b,big?8:4,big?8:4);
            int nc=big?8:2,es=big?20:12;
            if(off>(ulong)f.Length || (ulong)f.Length-off<(ulong)nc)return false;
            f.Position=(long)off;if(f.Read(b,0,nc)!=nc)return false;
            ulong count=Math.Min(65536UL,read(b,0,nc));byte[] entry=new byte[es];
            for(ulong i=0;i<count;i++){if(f.Read(entry,0,es)!=es)break;ulong tag=read(entry,0,2);if(tag==34735||tag==33550||tag==33922||tag==34264)return true;}
        }}catch{}return false;
    }
}

sealed class Surface : Control {
    public Surface(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);TabStop=true;BackColor=Color.FromArgb(18,21,25);}
    protected override bool IsInputKey(Keys keyData){return true;}
    protected override void OnPaintBackground(PaintEventArgs e){}
}

sealed class Viewer : Form {
    readonly Surface surface=new Surface();readonly Label status=new Label();readonly ComboBox zoomBox=new ComboBox();readonly ToolTip viewTips=new ToolTip();bool zoomSync=false,zoomDirty=false,pixelDetail=false;
    readonly Button open,fit,actual,minus,plus,full,pixels;
    readonly System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer();
    readonly Color dark=Color.FromArgb(27,31,37),text=Color.FromArgb(226,232,239),muted=Color.FromArgb(157,172,188);
    Raster raster; // worker-owned; UI never disposes this while worker is active
    string workerPath="",pendingPath="",displayPath="";
    int generation=0,version=0,iw=0,ih=0;long bytes=0;bool geo=false;
    double zoom=1,ox=0,oy=0;bool fitMode=true,dragging=false,busy=false,closed=false,fullscreen=false;
    Point mouse;Bitmap frame;Bitmap refinedOverview;Bitmap fallbackOverview;bool overviewBusy=false,frameNeedsRefine=false;int frameVersion=-1;Rectangle frameSource; string notice="Open a TIFF, GeoTIFF or JPEG to begin.";
    FormBorderStyle oldBorder;FormWindowState oldState;
    public Viewer(){
        Text="KDS Image Viewer";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);MinimumSize=new Size(710,420);Size=new Size(1160,760);StartPosition=FormStartPosition.CenterScreen;
        BackColor=dark;ForeColor=text;Font=new Font("Segoe UI",10);KeyPreview=true;AutoScaleMode=AutoScaleMode.Dpi;AllowDrop=true;
        var toolbar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=56,BackColor=dark,Padding=new Padding(12,8,8,8),WrapContents=false};
        open=MakeButton("Open",83,delegate{Open();},true);minus=MakeButton("−",43,delegate{ZoomAt(0.8,Center());},false);plus=MakeButton("+",43,delegate{ZoomAt(1.25,Center());},false);
        zoomBox.Name="ZoomPercentage";zoomBox.AccessibleName="Zoom percentage";zoomBox.AccessibleDescription="Type a percentage and press Enter, or select a preset.";
        zoomBox.DropDownStyle=ComboBoxStyle.DropDown;zoomBox.FlatStyle=FlatStyle.Flat;zoomBox.Width=108;zoomBox.Height=36;zoomBox.Margin=new Padding(0,5,6,0);
        zoomBox.Font=new Font("Segoe UI",10);zoomBox.BackColor=Color.FromArgb(42,49,58);zoomBox.ForeColor=text;
        zoomBox.IntegralHeight=false;zoomBox.DropDownHeight=350;zoomBox.DropDownWidth=116;zoomBox.MaxDropDownItems=14;
        foreach(int p in new[]{1600,1200,1000,800,700,600,500,400,300,200,100,75,50,25,10})zoomBox.Items.Add(p.ToString()+"%");
        zoomBox.TextChanged+=delegate{if(!zoomSync)zoomDirty=true;};
        zoomBox.SelectionChangeCommitted+=delegate{CommitZoom(zoomBox.SelectedItem==null?zoomBox.Text:zoomBox.SelectedItem.ToString(),true);};
        zoomBox.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Enter){e.Handled=true;e.SuppressKeyPress=true;CommitZoom(zoomBox.Text,true);}
            else if(e.KeyCode==Keys.Escape&&!zoomBox.DroppedDown){e.Handled=true;e.SuppressKeyPress=true;SyncZoomText();surface.Focus();}
        };
        zoomBox.Leave+=delegate{if(zoomDirty&&!zoomSync)CommitZoom(zoomBox.Text,false);};
        viewTips.SetToolTip(zoomBox,"Type an exact zoom (0.01% to 1600%) and press Enter, or choose a preset.");
        fit=MakeButton("Fit",64,delegate{Fit();},false);actual=MakeButton("100%",66,delegate{SetZoom(1,Center());},false);full=MakeButton("Full screen",108,delegate{ToggleFull();},false);
        pixels=MakeButton("Pixels",74,delegate{pixelDetail=!pixelDetail;UpdateControls();if(iw>0)Schedule();surface.Focus();},false);
        pixels.AccessibleName="Pixel detail";viewTips.SetToolTip(pixels,"Toggle crisp source pixels at 100% and above; off uses smooth interpolation. No image data is changed.");
        toolbar.Controls.AddRange(new Control[]{open,minus,zoomBox,plus,fit,actual,pixels,full});
        status.Dock=DockStyle.Bottom;status.Height=30;status.BackColor=dark;status.ForeColor=muted;status.TextAlign=ContentAlignment.MiddleLeft;status.Padding=new Padding(13,0,0,0);status.Text="Ready";
        surface.Dock=DockStyle.Fill;surface.Paint+=PaintSurface;surface.MouseWheel+=Wheel;surface.MouseDown+=MouseDownSurface;surface.MouseMove+=MouseMoveSurface;
        surface.MouseUp+=delegate{dragging=false;surface.Capture=false;surface.Cursor=Cursors.Default;Schedule();};
        surface.MouseCaptureChanged+=delegate{if(!surface.Capture){dragging=false;surface.Cursor=Cursors.Default;}};
        surface.DoubleClick+=delegate{if(iw>0){if(fitMode)SetZoom(1,Center());else Fit();}};
        surface.Resize+=delegate{if(iw>0&&fitMode)ApplyFit();else Schedule();};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=dark};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,56));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
        toolbar.Dock=DockStyle.Fill;toolbar.Margin=Padding.Empty;surface.Margin=Padding.Empty;status.Dock=DockStyle.Fill;status.Margin=Padding.Empty;
        layout.Controls.Add(toolbar,0,0);layout.Controls.Add(surface,0,1);layout.Controls.Add(status,0,2);Controls.Add(layout);
        debounce.Interval=16;debounce.Tick+=delegate{debounce.Stop();StartWork();};
        DragEnter+=OnDragEnter;DragDrop+=OnDrop;surface.AllowDrop=true;surface.DragEnter+=OnDragEnter;surface.DragDrop+=OnDrop;
        KeyDown+=KeysDown;FormClosed+=delegate{closed=true;debounce.Stop();if(frame!=null)frame.Dispose();if(fallbackOverview!=null){fallbackOverview.Dispose();fallbackOverview=null;}if(refinedOverview!=null){refinedOverview.Dispose();refinedOverview=null;}if(!busy&&raster!=null){raster.Dispose();raster=null;}};
        UpdateControls();Shown+=delegate{surface.Focus();};
    }
    Button MakeButton(string title,int width,EventHandler press,bool primary){
        Button b=new Button{Text=title,Width=width,Height=36,FlatStyle=FlatStyle.Flat,Margin=new Padding(0,0,6,0),BackColor=primary?Color.FromArgb(27,110,192):Color.FromArgb(42,49,58),ForeColor=text,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=primary?Color.FromArgb(35,132,220):Color.FromArgb(61,69,79);b.Click+=press;return b;
    }
    Point Center(){return new Point(surface.ClientSize.Width/2,surface.ClientSize.Height/2);}
    string ZoomText(){return iw>0?(zoom*100).ToString("0.####",System.Globalization.CultureInfo.CurrentCulture)+"%":"—";}
    void SyncZoomText(){zoomSync=true;try{zoomBox.SelectedIndex=-1;zoomBox.Text=ZoomText();zoomDirty=false;}finally{zoomSync=false;}}
    void CommitZoom(string input,bool returnFocus){
        if(zoomSync)return;
        zoomDirty=false;
        if(iw<=0){SyncZoomText();return;}
        string number=(input??"").Trim();if(number.EndsWith("%"))number=number.Substring(0,number.Length-1).Trim();
        double pct;var styles=System.Globalization.NumberStyles.AllowDecimalPoint|System.Globalization.NumberStyles.AllowLeadingSign;
        bool valid=Double.TryParse(number,styles,System.Globalization.CultureInfo.CurrentCulture,out pct)||
            Double.TryParse(number,styles,System.Globalization.CultureInfo.InvariantCulture,out pct);
        if(valid&&!Double.IsNaN(pct)&&!Double.IsInfinity(pct)&&pct>=0.01&&pct<=1600.0){SetZoom(pct/100.0,Center());}
        else if(returnFocus)viewTips.Show("Enter a zoom from 0.01% to 1600%.",zoomBox,2500);
        SyncZoomText();if(returnFocus)surface.Focus();
    }
    void UpdateControls(){
        bool yes=iw>0;foreach(Button b in new[]{fit,actual,minus,plus,pixels})b.Enabled=yes;
        zoomBox.Enabled=yes;pixels.BackColor=pixelDetail?Color.FromArgb(27,110,192):Color.FromArgb(42,49,58);
        if(!yes||!zoomBox.ContainsFocus||!zoomDirty)SyncZoomText();
    }
    void OnDragEnter(object sender,DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;}
    void OnDrop(object sender,DragEventArgs e){var files=(string[])e.Data.GetData(DataFormats.FileDrop);if(files!=null&&files.Length>0)OpenPath(files[0]);}
    void Open(){using(OpenFileDialog dlg=new OpenFileDialog()){dlg.Filter="Images (*.tif;*.tiff;*.jpg;*.jpeg;*.png)|*.tif;*.tiff;*.jpg;*.jpeg;*.png|All files (*.*)|*.*";dlg.Title="Open image";dlg.CheckFileExists=true;if(dlg.ShowDialog(this)==DialogResult.OK)OpenPath(dlg.FileName);}surface.Focus();}
    public void OpenPath(string path){
        pendingPath=System.IO.Path.GetFullPath(path);displayPath=pendingPath;generation++;version++;iw=ih=0;fitMode=true;
        if(frame!=null){frame.Dispose();frame=null;}if(fallbackOverview!=null){fallbackOverview.Dispose();fallbackOverview=null;}if(refinedOverview!=null){refinedOverview.Dispose();refinedOverview=null;}frameNeedsRefine=false;frameVersion=-1;notice="Opening "+System.IO.Path.GetFileName(path)+"…";status.Text=notice;Text=System.IO.Path.GetFileName(path)+" — KDS Image Viewer";surface.Invalidate();UpdateControls();debounce.Stop();StartWork();
    }
    void Fit(){if(iw==0)return;fitMode=true;ApplyFit();}
    void ApplyFit(){if(iw==0)return;zoom=Math.Min((surface.ClientSize.Width-12.0)/iw,(surface.ClientSize.Height-12.0)/ih);zoom=Math.Max(0.00000001,zoom);ox=(surface.ClientSize.Width-iw*zoom)/2;oy=(surface.ClientSize.Height-ih*zoom)/2;Schedule();}
    void SetZoom(double z,Point p){if(iw==0)return;if(Double.IsNaN(z)||Double.IsInfinity(z))return;z=Math.Max(0.00000001,Math.Min(16,z));double ix=(p.X-ox)/zoom,iy=(p.Y-oy)/zoom;zoom=z;ox=p.X-ix*z;oy=p.Y-iy*z;fitMode=false;Clamp();Schedule();}
    void ZoomAt(double amount,Point p){double min=iw>0?Math.Min((double)surface.ClientSize.Width/iw,(double)surface.ClientSize.Height/ih)*0.25:0.0001;SetZoom(Math.Max(Math.Min(zoom,min),zoom*amount),p);}
    void Clamp(){double sw=surface.ClientSize.Width,sh=surface.ClientSize.Height,w=iw*zoom,h=ih*zoom;ox=w<=sw?(sw-w)/2:Math.Min(0,Math.Max(sw-w,ox));oy=h<=sh?(sh-h)/2:Math.Min(0,Math.Max(sh-h,oy));}
    void Wheel(object sender,MouseEventArgs e){if(iw>0){ZoomAt(Math.Pow(1.25,e.Delta/120.0),e.Location);}}
    void MouseDownSurface(object sender,MouseEventArgs e){surface.Focus();if(iw>0&&e.Button==MouseButtons.Left){dragging=true;mouse=e.Location;surface.Capture=true;surface.Cursor=Cursors.Hand;}}
    void MouseMoveSurface(object sender,MouseEventArgs e){if(dragging){ox+=e.X-mouse.X;oy+=e.Y-mouse.Y;mouse=e.Location;fitMode=false;Clamp();version++;surface.Invalidate();debounce.Stop();debounce.Start();}}
    void KeysDown(object sender,KeyEventArgs e){if(zoomBox.ContainsFocus&&!(e.Control&&e.KeyCode==Keys.O)&&e.KeyCode!=Keys.F11)return;if(e.Control&&e.KeyCode==Keys.O){Open();e.Handled=true;}else if(e.KeyCode==Keys.F11){ToggleFull();e.Handled=true;}else if(e.KeyCode==Keys.Escape&&fullscreen){ToggleFull();e.Handled=true;}else if(e.KeyCode==Keys.F){Fit();e.Handled=true;}else if(e.KeyCode==Keys.D0||e.KeyCode==Keys.NumPad0){SetZoom(1,Center());e.Handled=true;}else if(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus){ZoomAt(1.25,Center());e.Handled=true;}else if(e.KeyCode==Keys.Subtract||e.KeyCode==Keys.OemMinus){ZoomAt(0.8,Center());e.Handled=true;}}
    void ToggleFull(){if(!fullscreen){oldBorder=FormBorderStyle;oldState=WindowState;FormBorderStyle=FormBorderStyle.None;WindowState=FormWindowState.Maximized;fullscreen=true;full.Text="Exit full screen";}else{FormBorderStyle=oldBorder;WindowState=oldState;fullscreen=false;full.Text="Full screen";}surface.Focus();}
    void Schedule(){version++;UpdateControls();surface.Invalidate();debounce.Stop();debounce.Start();}
    string SizeText(long n){return n>=1073741824?(n/1073741824.0).ToString("0.00")+" GiB":(n/1048576.0).ToString("0.0")+" MiB";}
    void ShowStatus(string extra){status.Text=iw>0?String.Format("{0:N0} × {1:N0} px   •   {2}{3}   •   {4}",iw,ih,SizeText(bytes),geo?"   •   GeoTIFF":"",extra):extra;}
    Rectangle VisibleRegion(){
        double pad=160;int l=(int)Math.Max(0,Math.Floor((-ox-pad)/zoom)),t=(int)Math.Max(0,Math.Floor((-oy-pad)/zoom));
        int r=(int)Math.Min(iw,Math.Ceiling((surface.ClientSize.Width-ox+pad)/zoom)),b=(int)Math.Min(ih,Math.Ceiling((surface.ClientSize.Height-oy+pad)/zoom));
        return Rectangle.FromLTRB(l,t,Math.Max(l+1,r),Math.Max(t+1,b));
    }
    bool CanUseOverview(Rectangle region,int rw,int rh){
        return refinedOverview!=null&&(long)region.Width*region.Height>32000000&&
          rw/(double)region.Width<=refinedOverview.Width/(double)iw+1.0/region.Width&&
          rh/(double)region.Height<=refinedOverview.Height/(double)ih+1.0/region.Height;
    }
    Bitmap RefinedCrop(Rectangle region,int rw,int rh){
        Bitmap b=new Bitmap(rw,rh,PixelFormat.Format32bppPArgb);
        using(Graphics g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var att=new ImageAttributes()){att.SetWrapMode(WrapMode.TileFlipXY);
                float fx=(float)refinedOverview.Width/iw,fy=(float)refinedOverview.Height/ih;
                g.DrawImage(refinedOverview,new Rectangle(0,0,rw,rh),region.X*fx,region.Y*fy,region.Width*fx,region.Height*fy,GraphicsUnit.Pixel,att);
            }}return b;
    }
    void BeginOverviewRefinement(){
        if(closed||overviewBusy||!frameNeedsRefine||refinedOverview!=null||iw<=0||String.IsNullOrEmpty(pendingPath))return;
        overviewBusy=true;int gen=generation;string path=pendingPath;int w=iw,h=ih;
        int ow=Math.Max(1,(int)Math.Ceiling(4096.0*w/Math.Max(w,h))),oh=Math.Max(1,(int)Math.Ceiling(4096.0*h/Math.Max(w,h)));
        Task.Run(delegate{
            Bitmap result=null;Exception error=null;
            try{using(var decoder=new Raster(path)){result=decoder.Render(new Rectangle(0,0,w,h),ow,oh,true);}}
            catch(Exception ex){error=ex;}
            if(closed||!IsHandleCreated){if(result!=null)result.Dispose();return;}
            Post(delegate{
                overviewBusy=false;
                if(gen==generation&&!closed){
                    if(result!=null){
                        if(refinedOverview!=null)refinedOverview.Dispose();refinedOverview=result;
                        if(frameNeedsRefine&&frameVersion==version&&!busy){
                            Rectangle current=VisibleRegion();int rw=Math.Max(1,Math.Min(4096,(int)Math.Ceiling(current.Width*zoom))),rh=Math.Max(1,Math.Min(4096,(int)Math.Ceiling(current.Height*zoom)));
                            if(CanUseOverview(current,rw,rh)){
                                Bitmap newFrame=RefinedCrop(current,rw,rh);if(frame!=null)frame.Dispose();frame=newFrame;frameSource=current;frameNeedsRefine=false;notice="";ShowStatus("Ready");surface.Invalidate();
                            }else{version++;StartWork();}
                        }
                    }else if(frameNeedsRefine&&frameVersion==version&&!busy){frameNeedsRefine=false;ShowStatus("Preview (refinement unavailable)");}
                }else if(result!=null)result.Dispose();
                if(gen!=generation)BeginOverviewRefinement();
            });
        });
    }
    void StartWork(){
        if(closed||busy||String.IsNullOrEmpty(pendingPath))return;
        string path=pendingPath;int gen=generation,ver=version;
        if(iw==0&&workerPath!=path){
            busy=true;Task.Run(delegate{
                Raster opened=null;Exception error=null;
                try{if(raster!=null){raster.Dispose();raster=null;}workerPath="";opened=new Raster(path);raster=opened;workerPath=path;}catch(Exception ex){error=ex;}
                int w=opened!=null?opened.Width:0,h=opened!=null?opened.Height:0;long sz=opened!=null?opened.Bytes:0;bool g=opened!=null&&opened.Geo;
                Post(delegate{busy=false;if(gen==generation){if(error!=null){notice=error.Message;pendingPath="";ShowStatus("Unable to open image");surface.Invalidate();}else{iw=w;ih=h;bytes=sz;geo=g;notice="Loading preview…";ShowStatus("Loading preview…");ApplyFit();}}StartWork();});
            });return;
        }
        if(iw==0&&workerPath==path){ // Reopening the same path: close/reopen so changed files are read afresh.
            busy=true;Task.Run(delegate{if(raster!=null){raster.Dispose();raster=null;}workerPath="";Post(delegate{busy=false;StartWork();});});return;
        }
        if(iw==0)return;
        Rectangle region=VisibleRegion();bool inspect=pixelDetail&&zoom>=1.0;
        int rw=(int)Math.Max(1,Math.Min(4096,inspect?region.Width:Math.Ceiling(region.Width*zoom))),rh=(int)Math.Max(1,Math.Min(4096,inspect?region.Height:Math.Ceiling(region.Height*zoom)));
        // Do not repeat a finished or already queued render without a viewport change.
        if(lastRequestedGeneration==gen&&lastRequestedVersion==ver)return;
        lastRequestedGeneration=gen;lastRequestedVersion=ver;
        if(CanUseOverview(region,rw,rh)){
            var finalFrame=RefinedCrop(region,rw,rh);if(frame!=null)frame.Dispose();frame=finalFrame;frameSource=region;frameVersion=ver;frameNeedsRefine=false;notice="";ShowStatus("Ready");surface.Invalidate();return;
        }
        busy=true;ShowStatus("Rendering…");
        Task.Run(delegate{
            Bitmap rendered=null;Exception error=null;bool needsRefine=false;
            try{needsRefine=raster.NeedsRefinement(region,rw,rh);rendered=raster.Render(region,rw,rh);}catch(Exception ex){error=ex;}
            Post(delegate{busy=false;if(gen==generation){if(rendered!=null){RememberFullPreview(rendered,region);if(frame!=null)frame.Dispose();frame=rendered;frameSource=region;frameVersion=ver;frameNeedsRefine=needsRefine;notice="";ShowStatus(ver==version?(needsRefine?"Preview (refining...)":"Ready"):"Rendering…");}else if(ver==version){notice=error.Message;ShowStatus("Unable to render region");}surface.Invalidate();}else if(rendered!=null)rendered.Dispose();if(ver!=version||gen!=generation)StartWork();else if(frameNeedsRefine){if(refinedOverview!=null){version++;StartWork();}else BeginOverviewRefinement();}});
        });
    }
    int lastRequestedGeneration=-1,lastRequestedVersion=-1;
    void Post(MethodInvoker a){try{if(!closed&&IsHandleCreated)BeginInvoke(a);}catch(InvalidOperationException){}}
    void RememberFullPreview(Bitmap rendered,Rectangle region){
        if(region.X!=0||region.Y!=0||region.Width!=iw||region.Height!=ih||rendered==null||fallbackOverview!=null)return;
        double scale=Math.Min(1.0,2048.0/Math.Max(rendered.Width,rendered.Height));
        int w=Math.Max(1,(int)Math.Round(rendered.Width*scale)),h=Math.Max(1,(int)Math.Round(rendered.Height*scale));
        fallbackOverview=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(Graphics g=Graphics.FromImage(fallbackOverview)){
            g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.DrawImage(rendered,new Rectangle(0,0,w,h),new Rectangle(0,0,rendered.Width,rendered.Height),GraphicsUnit.Pixel);
        }
    }
    RectangleF ImageDestination(){return new RectangleF((float)ox,(float)oy,(float)(iw*zoom),(float)(ih*zoom));}
    RectangleF FrameDestination(){return new RectangleF((float)(ox+frameSource.X*zoom),(float)(oy+frameSource.Y*zoom),(float)(frameSource.Width*zoom),(float)(frameSource.Height*zoom));}
    static bool Covers(RectangleF outer,RectangleF inner){return outer.Left<=inner.Left+0.01f&&outer.Top<=inner.Top+0.01f&&outer.Right>=inner.Right-0.01f&&outer.Bottom>=inner.Bottom-0.01f;}
    // Only draw the portion visible on screen. A stale fit preview zoomed to
    // 1600% can otherwise ask GDI+ to scale an enormous off-screen rectangle.
    static void DrawClipped(Graphics g,Bitmap bitmap,RectangleF destination,RectangleF visible,bool nearest,bool fast){
        RectangleF clip=RectangleF.Intersect(destination,visible);
        if(clip.Width<=0||clip.Height<=0||destination.Width<=0||destination.Height<=0)return;
        if(Math.Abs(destination.Width-bitmap.Width)<0.01f&&Math.Abs(destination.Height-bitmap.Height)<0.01f){
            g.DrawImageUnscaled(bitmap,(int)Math.Round(destination.X),(int)Math.Round(destination.Y));return;
        }
        double fx=bitmap.Width/(double)destination.Width,fy=bitmap.Height/(double)destination.Height;
        float sx=(float)Math.Max(0,(clip.Left-destination.Left)*fx),sy=(float)Math.Max(0,(clip.Top-destination.Top)*fy);
        float sw=(float)Math.Min(bitmap.Width-sx,clip.Width*fx),sh=(float)Math.Min(bitmap.Height-sy,clip.Height*fy);
        if(sw<=0||sh<=0)return;
        g.InterpolationMode=nearest?InterpolationMode.NearestNeighbor:(fast?InterpolationMode.Bilinear:InterpolationMode.HighQualityBicubic);
        g.PixelOffsetMode=nearest?PixelOffsetMode.Half:PixelOffsetMode.HighQuality;
        g.DrawImage(bitmap,clip,new RectangleF(sx,sy,sw,sh),GraphicsUnit.Pixel);
    }
    void PaintSurface(object sender,PaintEventArgs e){
        Graphics g=e.Graphics;g.Clear(surface.BackColor);
        if(iw>0){
            RectangleF image=ImageDestination(),canvas=new RectangleF(0,0,surface.ClientSize.Width,surface.ClientSize.Height);
            RectangleF visible=RectangleF.Intersect(image,canvas);
            if(visible.Width>0&&visible.Height>0){
                g.FillRectangle(Brushes.Black,visible);
                RectangleF current=frame!=null?FrameDestination():RectangleF.Empty;
                Bitmap preview=refinedOverview??fallbackOverview;
                bool fill=preview!=null&&(frame==null||!Covers(current,visible));
                if(fill)DrawClipped(g,preview,image,visible,false,true);
                if(frame!=null){
                    RectangleF patch=RectangleF.Intersect(current,visible);
                    // Transparent/no-data pixels in the high-resolution patch
                    // must not reveal older preview imagery.
                    if(fill&&patch.Width>0&&patch.Height>0)g.FillRectangle(Brushes.Black,patch);
                    bool sourcePixels=frame.Width==frameSource.Width&&frame.Height==frameSource.Height;
                    bool exact=pixelDetail&&zoom>=1.0&&sourcePixels;
                    DrawClipped(g,frame,current,visible,exact,frameVersion!=version);
                }
            }
        }
        if(frame==null||!String.IsNullOrEmpty(notice)){var rect=new RectangleF(30,30,Math.Max(1,surface.ClientSize.Width-60),Math.Max(1,surface.ClientSize.Height-60));using(Brush brush=new SolidBrush(muted))using(StringFormat sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){g.DrawString(notice,Font,brush,rect,sf);}}
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] args){
        bool test=args.Length>=2&&args[0]=="--self-test";
        try{
            Native.Init();
            if(test){using(var r=new Raster(args[1])){
                int dw=Math.Max(1,(int)(1024.0*r.Width/Math.Max(r.Width,r.Height))),dh=Math.Max(1,(int)(1024.0*r.Height/Math.Max(r.Width,r.Height)));
                using(Bitmap b=r.Render(new Rectangle(0,0,r.Width,r.Height),dw,dh)){if(args.Length>2)b.Save(args[2],ImageFormat.Png);Console.WriteLine("Preview: "+b.Width+"x"+b.Height+" center="+b.GetPixel(b.Width/2,b.Height/2));}
                int x=r.Width/2,y=r.Height/2,w=Math.Min(512,r.Width-x),h=Math.Min(512,r.Height-y);
                using(Bitmap b=r.Render(new Rectangle(x,y,w,h),w,h)){Console.WriteLine("Detail: "+b.Width+"x"+b.Height+" center="+b.GetPixel(b.Width/2,b.Height/2));if(args.Length>2)b.Save(args[2]+".detail.png",ImageFormat.Png);}
                Console.WriteLine("OK "+r.Width+"x"+r.Height+" bytes="+r.Bytes+" levels="+r.LevelCount+" GeoTIFF="+r.Geo+" peakWorkingSet="+Process.GetCurrentProcess().PeakWorkingSet64);
            }return 0;}
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var window=new Viewer()){if(args.Length>0)window.Shown+=delegate{window.OpenPath(args[0]);};Application.Run(window);}return 0;
        }catch(Exception e){if(test){Console.Error.WriteLine(e.ToString());return 1;}MessageBox.Show("KDS Image Viewer could not start.\n\n"+e.Message,"KDS Image Viewer",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
}
