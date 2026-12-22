using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Win32;

[assembly:AssemblyTitle("KDS Image Viewer Setup")]
[assembly:AssemblyProduct("KDS Image Viewer")]
[assembly:AssemblyCompany("Kiely Drone Service")]
[assembly:AssemblyVersion("2.0.0.0")]
[assembly:AssemblyFileVersion("2.0.0.0")]

static class Setup {
    const string AssetUrl="https://github.com/libvips/build-win64-mxe/releases/download/v8.18.7/vips-dev-x64-all-8.18.7.zip";
    const string Digest="78E56BA30C267BA32FF965200534BD5721364CADBEAD8C4D595E44B58DFEFF15";
    static string InstallPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","KDS Image Viewer");}}
    static string Exe {get{return Path.Combine(InstallPath,"KDS Image Viewer.exe");}}
    static string Uninstaller {get{return Path.Combine(InstallPath,"Uninstall.exe");}}
    static string Shortcut {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"KDS Image Viewer.lnk");}}
    static string DesktopShortcut {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"KDS Image Viewer.lnk");}}
    static string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\KDSImageViewer";
    static string ApplicationKey=@"Software\Classes\Applications\KDS Image Viewer.exe";
    static string ProgID=@"Software\Classes\KDS.ImageViewer.1";
    [STAThread] static int Main(string[] args){
        if(args.Length==2&&args[0]=="--verify-package"){
            try{Install(false,delegate(string msg){},args[1]);File.WriteAllText(Path.Combine(args[1],"verification.txt"),"Package and checksum verified.");return 0;}
            catch(Exception ex){File.WriteAllText(args[1]+".error.txt",ex.ToString());return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length>0&&args[0]=="--uninstall"){return Uninstall();}
        if(!Environment.Is64BitOperatingSystem){MessageBox.Show("This application requires 64-bit Windows.");return 1;}
        if(Assembly.GetExecutingAssembly().GetManifestResourceInfo("viewer.exe")==null){MessageBox.Show("Installation payload is missing.");return 1;}
        Application.Run(new SetupForm());return 0;
    }
    static bool Bundled {get{return Assembly.GetExecutingAssembly().GetManifestResourceInfo("vips.zip")!=null;}}
    sealed class SetupForm:Form {
        readonly Label status=new Label();readonly Button button=new Button();readonly ProgressBar bar=new ProgressBar();readonly CheckBox desktop=new CheckBox();readonly CheckBox open=new CheckBox();
        public SetupForm(){
            Text="KDS Image Viewer Setup";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ClientSize=new Size(500,300);BackColor=Color.FromArgb(26,30,36);ForeColor=Color.FromArgb(232,238,245);Font=new Font("Segoe UI",10);
            Label heading=new Label{Text="KDS Image Viewer",Font=new Font("Segoe UI",20,FontStyle.Bold),AutoSize=true,Location=new Point(24,24)};
            Label body=new Label{Text="Version 2.0.0 • Windows x64\nOpen, view and zoom large TIFF, GeoTIFF and JPEG files.",Location=new Point(27,73),Size=new Size(445,53),ForeColor=Color.FromArgb(180,195,207)};
            desktop.Text="Create a desktop shortcut";desktop.Location=new Point(27,132);desktop.AutoSize=true;desktop.Checked=true;
            open.Text="Open the viewer after installation";open.Location=new Point(27,160);open.AutoSize=true;open.Checked=true;
            status.Text=Bundled?"Ready to install offline.":"Setup downloads the image runtime once.";status.Location=new Point(27,194);status.Size=new Size(450,24);status.ForeColor=Color.FromArgb(180,195,207);
            bar.Location=new Point(27,221);bar.Size=new Size(446,8);bar.Style=ProgressBarStyle.Continuous;
            button.Text="Install";button.Size=new Size(110,38);button.Location=new Point(363,246);button.BackColor=Color.FromArgb(27,110,192);button.ForeColor=Color.White;button.FlatStyle=FlatStyle.Flat;button.Click+=InstallClick;
            Controls.AddRange(new Control[]{heading,body,desktop,open,status,bar,button});
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(!button.Enabled)e.Cancel=true;};
        }
        async void InstallClick(object sender,EventArgs e){
            button.Enabled=desktop.Enabled=open.Enabled=false;bar.Style=ProgressBarStyle.Marquee;bool d=desktop.Checked;bool launch=open.Checked;
            try{
                await Task.Run(delegate{Install(d,delegate(string msg){BeginInvoke((Action)(()=>status.Text=msg));});});
                bar.Style=ProgressBarStyle.Continuous;bar.Value=100;status.Text="Installed successfully.";button.Enabled=true;
                if(launch)Process.Start(Exe);Close();
            }catch(Exception ex){bar.Style=ProgressBarStyle.Continuous;bar.Value=0;status.Text="Installation could not finish.";MessageBox.Show(this,ex.Message,"Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);button.Enabled=desktop.Enabled=open.Enabled=true;}
        }
    }
    static void ExtractResource(string name,string path){using(Stream input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){if(input==null)throw new IOException("Missing "+name);using(FileStream output=File.Create(path))input.CopyTo(output);}}
    static void Install(bool desktop,Action<string> report,string verifyPath=null){
        string stage=Path.Combine(Path.GetTempPath(),"KDS-ImageViewer-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);string zip=Path.Combine(stage,"vips.zip");string files=Path.Combine(stage,"install");Directory.CreateDirectory(files);
        try{
            report(Bundled?"Unpacking image decoder…":"Downloading image decoder…");
            if(Bundled)ExtractResource("vips.zip",zip);
            else{ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;using(var wc=new WebClient()){wc.Headers[HttpRequestHeader.UserAgent]="KDS-ImageViewer-Setup/2.0.0";wc.DownloadFile(AssetUrl,zip);}}
            using(var sha=SHA256.Create())using(var stream=File.OpenRead(zip)){if(!String.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),Digest,StringComparison.OrdinalIgnoreCase))throw new IOException("Image runtime checksum mismatch. No files have been installed.");}
            Directory.CreateDirectory(Path.Combine(files,"runtime"));Directory.CreateDirectory(Path.Combine(files,"licenses"));
            using(ZipArchive z=ZipFile.OpenRead(zip)){
                foreach(ZipArchiveEntry item in z.Entries){
                    string n=item.FullName.Replace('\\','/');string basename=Path.GetFileName(n);if(String.IsNullOrEmpty(basename))continue;
                    string target=null;
                    if(n.StartsWith("vips-dev-8.18/bin/",StringComparison.Ordinal)&&n.Split('/').Length==3&&basename.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))target=Path.Combine(files,"runtime",basename);
                    else if(n.StartsWith("vips-dev-8.18/",StringComparison.Ordinal)&&n.Split('/').Length==2&&(basename=="LICENSE"||basename=="README.md"||basename=="versions.json"||basename=="ChangeLog"))target=Path.Combine(files,"licenses",basename);
                    if(target!=null)item.ExtractToFile(target,true);
                }
            }
            if(!File.Exists(Path.Combine(files,"runtime","libvips-42.dll")))throw new IOException("The image decoder package did not contain the required library.");
            ExtractResource("viewer.exe",Path.Combine(files,"KDS Image Viewer.exe"));ExtractResource("uninstall.exe",Path.Combine(files,"Uninstall.exe"));
            File.WriteAllText(Path.Combine(files,"licenses","NOTICE.txt"),"KDS Image Viewer uses libvips 8.18.7 and its distributed dependencies. libvips (LGPL-2.1-or-later) is dynamically loaded; the DLLs are replaceable. Source and license information: https://github.com/libvips/libvips/tree/v8.18.7 and https://github.com/libvips/build-win64-mxe/releases/tag/v8.18.7 . See versions.json and LICENSE.\r\n");
            foreach(string doc in new[]{"LICENSE","USER-MANUAL.txt","THIRD-PARTY-NOTICES.md","README.md"})if(Assembly.GetExecutingAssembly().GetManifestResourceInfo(doc)!=null)ExtractResource(doc,Path.Combine(files,doc));
            report("Installing KDS Image Viewer…");
            string destination=verifyPath??InstallPath;Directory.CreateDirectory(destination);
            foreach(string dir in Directory.GetDirectories(files,"*",SearchOption.AllDirectories))Directory.CreateDirectory(Path.Combine(destination,dir.Substring(files.Length+1)));
            foreach(string f in Directory.GetFiles(files,"*",SearchOption.AllDirectories))File.Copy(f,Path.Combine(destination,f.Substring(files.Length+1)),true);
            if(verifyPath==null){Register();MakeShortcut(Shortcut);if(desktop)MakeShortcut(DesktopShortcut);}
        }finally{try{Directory.Delete(stage,true);}catch{}}
    }
    static void MakeShortcut(string path){
        Type t=Type.GetTypeFromProgID("WScript.Shell");if(t==null)return;
        dynamic shell=Activator.CreateInstance(t);dynamic shortcut=shell.CreateShortcut(path);shortcut.TargetPath=Exe;shortcut.WorkingDirectory=InstallPath;shortcut.Description="View large TIFF, GeoTIFF and JPEG images";shortcut.IconLocation=Exe+",0";shortcut.Save();
    }
    static void Register(){
        using(RegistryKey k=Registry.CurrentUser.CreateSubKey(UninstallKey)){k.SetValue("DisplayName","KDS Image Viewer");k.SetValue("DisplayVersion","2.0.0");k.SetValue("Publisher","Kiely Drone Service");k.SetValue("InstallLocation",InstallPath);k.SetValue("DisplayIcon",Exe);k.SetValue("UninstallString","\""+Uninstaller+"\" --uninstall");k.SetValue("NoModify",1);k.SetValue("NoRepair",1);}
        string command="\""+Exe+"\" \"%1\"";
        using(var k=Registry.CurrentUser.CreateSubKey(ApplicationKey)){using(var x=k.CreateSubKey(@"shell\open\command"))x.SetValue("",command);using(var x=k.CreateSubKey("SupportedTypes"))foreach(string ext in new[]{".tif",".tiff",".jpg",".jpeg",".png"})x.SetValue(ext,"");k.SetValue("FriendlyAppName","KDS Image Viewer");}
        using(var k=Registry.CurrentUser.CreateSubKey(ProgID)){k.SetValue("","KDS Image Viewer image");using(var x=k.CreateSubKey(@"DefaultIcon"))x.SetValue("",Exe+",0");using(var x=k.CreateSubKey(@"shell\open\command"))x.SetValue("",command);}
        foreach(string ext in new[]{".tif",".tiff",".jpg",".jpeg",".png"})using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+ext+@"\OpenWithProgids"))k.SetValue("KDS.ImageViewer.1",new byte[0],RegistryValueKind.None);
    }
    static int Uninstall(){
        if(MessageBox.Show("Remove KDS Image Viewer? Your images will not be changed.","KDS Image Viewer",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return 0;
        try{
            foreach(string ext in new[]{".tif",".tiff",".jpg",".jpeg",".png"})using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Classes\"+ext+@"\OpenWithProgids",true))if(k!=null)k.DeleteValue("KDS.ImageViewer.1",false);
            foreach(string key in new[]{UninstallKey,ApplicationKey,ProgID})Registry.CurrentUser.DeleteSubKeyTree(key,false);
            foreach(string f in new[]{Shortcut,DesktopShortcut,Exe,Path.Combine(InstallPath,"LICENSE"),Path.Combine(InstallPath,"USER-MANUAL.txt"),Path.Combine(InstallPath,"THIRD-PARTY-NOTICES.md"),Path.Combine(InstallPath,"README.md")})if(File.Exists(f))File.Delete(f);
            foreach(string dir in new[]{"runtime","licenses"}){string p=Path.Combine(InstallPath,dir);if(Directory.Exists(p))Directory.Delete(p,true);}
            // Only delete the known uninstaller file after process exit; never delete user image folders.
            MessageBox.Show("KDS Image Viewer was removed. Your images were not modified.","KDS Image Viewer");
            string cmd="/d /c ping 127.0.0.1 -n 4 >nul & del /f /q \""+Uninstaller+"\" & rmdir \""+InstallPath+"\" 2>nul";
            Process.Start(new ProcessStartInfo("cmd.exe",cmd){UseShellExecute=false,CreateNoWindow=true});
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Uninstall",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
}
