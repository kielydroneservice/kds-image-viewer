using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.IO;
class ZoomPreviewSmoke {
 static BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Get(object o,string f){return o.GetType().GetField(f,B).GetValue(o);}
 static void Call(object o,string m,params object[] args){o.GetType().GetMethod(m,B).Invoke(o,args);}
 static void Assert(bool pass,string message){if(!pass)throw new Exception(message);Console.WriteLine("PASS "+message);}
 static double Zoom(Viewer v){return (double)Get(v,"zoom")*100;}
 static bool Ready(Viewer v){return !(bool)Get(v,"busy")&&((Label)Get(v,"status")).Text.EndsWith("Ready")&&(int)Get(v,"frameVersion")==(int)Get(v,"version");}
 static void TypeZoom(ComboBox cb,string value){cb.Focus();cb.Text=value;typeof(Control).GetMethod("OnKeyDown",B).Invoke(cb,new object[]{new KeyEventArgs(Keys.Enter)});}
 static void Pick(ComboBox cb,string value){cb.Focus();cb.SelectedIndex=cb.Items.IndexOf(value);typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",B).Invoke(cb,new object[]{EventArgs.Empty});}
 static Bitmap Capture(Control s){Bitmap b=new Bitmap(s.ClientSize.Width,s.ClientSize.Height);s.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));return b;}
 static int Main(string[] a){
  Native.Init();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string input=Path.Combine(a[0],"Bright-pattern.png");
  using(Bitmap b=new Bitmap(4096,3072,PixelFormat.Format24bppRgb))using(Graphics g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(188,207,166)); for(int y=0;y<b.Height;y+=64)for(int x=0;x<b.Width;x+=64){int k=((x/64)+(y/64))%3;using(Brush br=new SolidBrush(k==0?Color.FromArgb(220,188,96):k==1?Color.FromArgb(111,192,214):Color.FromArgb(180,218,128)))g.FillRectangle(br,x,y,64,64);}b.Save(input,ImageFormat.Png);}
  using(Bitmap original=new Bitmap(input))using(Viewer v=new Viewer()){
   int stage=0,exit=1;var sw=Stopwatch.StartNew();var timer=new Timer{Interval=35};var cb=(ComboBox)Get(v,"zoomBox");var surface=(Control)Get(v,"surface");var pixels=(Button)Get(v,"pixels");Bitmap frame;
   v.Shown+=delegate{v.OpenPath(input);timer.Start();};
   timer.Tick+=delegate{
    try{
     if(sw.Elapsed.TotalSeconds>35)throw new Exception("Smoke test timeout, stage="+stage+" status="+((Label)Get(v,"status")).Text);
     if(!Ready(v))return;
     frame=(Bitmap)Get(v,"frame");
     if(stage==0){
      Assert(cb.Enabled&&cb.DropDownStyle==ComboBoxStyle.DropDown,"Editable zoom control active");
      foreach(int z in new[]{10,25,50,75,100,200,300,400,500,600,700,800})Assert(cb.Items.Contains(z+"%"),"Preset "+z+"%");
      Assert(Get(v,"fallbackOverview")!=null,"Full-image fallback retained");
      using(var screenshot=new Bitmap(v.Width,v.Height)){v.DrawToBitmap(screenshot,new Rectangle(0,0,v.Width,v.Height));screenshot.Save(Path.Combine(a[0],"Viewer-toolbar.png"),ImageFormat.Png);}
      TypeZoom(cb,"743.25%");Assert(Math.Abs(Zoom(v)-743.25)<0.000001,"Custom decimal zoom committed exactly");stage=1;return;
     }
     if(stage==1){
      Assert(Math.Abs(Zoom(v)-743.25)<0.000001,"Custom zoom remains after decode");
      TypeZoom(cb,"nonsense");Assert(Math.Abs(Zoom(v)-743.25)<0.000001,"Invalid zoom rejected without changing view");
      Pick(cb,"800%");Assert(Math.Abs(Zoom(v)-800)<0.000001,"Dropdown commits 800%");
      stage=2;return;
     }
     if(stage==2){
      pixels.PerformClick();Assert((bool)Get(v,"pixelDetail"),"Native-pixel mode enabled");stage=3;return;
     }
     if(stage==3){
      Rectangle region=(Rectangle)Get(v,"frameSource");
      Assert(frame.Width==region.Width&&frame.Height==region.Height,"800% pixel mode renders original source-sized frame");
      Color actual=frame.GetPixel(frame.Width/2,frame.Height/2),expected=original.GetPixel(region.X+frame.Width/2,region.Y+frame.Height/2);
      Assert(actual.ToArgb()==expected.ToArgb(),"Pixel mode preserves actual native RGB");
      // Move the image while deliberately holding the high-resolution worker.
      // Read the paint result before the timer can dispatch its next decode.
      var down=new MouseEventArgs(MouseButtons.Left,1,surface.Width/2,surface.Height/2,0);
      Call(v,"MouseDownSurface",surface,down);
      Call(v,"MouseMoveSurface",surface,new MouseEventArgs(MouseButtons.Left,1,surface.Width/2+surface.Width/2,surface.Height/2,0));
      RectangleF patch=(RectangleF)v.GetType().GetMethod("FrameDestination",B).Invoke(v,null);
      using(Bitmap painted=Capture(surface)){
       int n=0,black=0;
       for(int y=20;y<painted.Height-20;y+=13)for(int x=20;x<painted.Width-20;x+=13)if(!patch.Contains(x,y)){n++;Color p=painted.GetPixel(x,y);if(p.R<20&&p.G<20&&p.B<20)black++;}
       Assert(n>100,"Pan creates a substantial newly exposed area");
       Assert(black==0,"Every sampled newly exposed point shows preview; zero black holes ("+n+" samples)");
       painted.Save(Path.Combine(a[0],"Pan-pending-preview.png"),ImageFormat.Png);
      }
      pixels.PerformClick();stage=4;return;
     }
     if(stage==4){
      Pick(cb,"100%");Assert(Math.Abs(Zoom(v)-100)<0.000001,"Dropdown commits 100%");stage=5;return;
     }
     if(stage==5){
      Rectangle region=(Rectangle)Get(v,"frameSource");Assert(frame.Width==region.Width&&frame.Height==region.Height,"100% frame is source pixel size");
      Assert(frame.GetPixel(20,20).ToArgb()==original.GetPixel(region.X+20,region.Y+20).ToArgb(),"100% exact RGB preserved");
      TypeZoom(cb,"10");Assert(Math.Abs(Zoom(v)-10)<0.000001,"Custom bare numeric value accepted");stage=6;return;
     }
     if(stage==6){Assert(Zoom(v)==10,"Exact zoom persists after frame update");Console.WriteLine("Total test time "+sw.ElapsedMilliseconds+" ms");exit=0;timer.Stop();v.Close();}
    }catch(Exception ex){Console.Error.WriteLine(ex);timer.Stop();v.Close();}
   };
   Application.Run(v);return exit;
  }
 }
}
