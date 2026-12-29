using System;
using System.IO;
using Brisa;
using System.Threading;
using System.Runtime.InteropServices;
using System.Linq;
class Tests {
    static void Check(bool ok,string message) {
        Console.WriteLine((ok ? "PASS " : "FAIL ")+message);
        if(!ok) Environment.ExitCode=1;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool CreateHardLink(string path,string existing,IntPtr attributes);
    static string Sample(string anchor, string relative, int age) {
        string path=Path.Combine(anchor,relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,"sample");
        File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-age));
        return path;
    }
    static void BrowserTests(string anchor) {
        string[] allowed={
            @"Google\Chrome\User Data\Default\Cache\Cache_Data\old",
            @"Google\Chrome\User Data\Profile 2\GPUCache\old",
            @"Microsoft\Edge\User Data\Profile 1\Code Cache\js\old",
            @"Mozilla\Firefox\Profiles\usuario.default\cache2\entries\old",
            @"D3DSCache\archivo con ñ.tmp",
            @"Temp\nested\older"
        };
        foreach(string file in allowed) Sample(anchor,file,9);
        string[] protectedFiles={
            @"Google\Chrome\User Data\Default\Cookies",
            @"Google\Chrome\User Data\Default\History",
            @"Google\Chrome\User Data\Profile backup\GPUCache\old",
            @"Microsoft\Edge\User Data\Default\Login Data",
            @"Mozilla\Firefox\Profiles\usuario.default\cookies.sqlite",
            @"Downloads\keep.txt"
        };
        foreach(string file in protectedFiles) Sample(anchor,file,12);
        Sample(anchor,@"Temp\young",6);
        Sample(anchor,@"D3DSCache\new",0);
        var linked=Sample(anchor,@"Temp\linked",12);
        Check(CreateHardLink(Path.Combine(anchor,"other"),linked,IntPtr.Zero),"create hardlink");
        var scan=Cleaner.AnalyzeProfile(anchor,CancellationToken.None);
        Check(scan.Files.Count==allowed.Length,"exact count");
        foreach(string file in allowed)
            Check(scan.Files.Any(f=>f.FileName==Path.Combine(anchor,file)),"include "+file);
        Check(!scan.Files.Any(f=>f.FileName==linked),"skip hardlink");
        var cancelled=new CancellationToken(true);
        try { Cleaner.AnalyzeProfile(anchor,cancelled); Check(false,"cancel scan"); }
        catch(OperationCanceledException) { Check(true,"cancel scan"); }
        Check(Cleaner.Clean(scan.Files,cancelled)==0,"cancel clean");
        foreach(var entry in scan.Files) Check(Cleaner.Remove(entry,anchor),"remove "+entry.Group);
        foreach(string file in protectedFiles)
            Check(File.Exists(Path.Combine(anchor,file)),"preserve "+file);
        Check(File.Exists(linked),"linked file survives");
        var many=Path.Combine(anchor,"Temp","many");
        for(int i=0;i<1000;i++) Sample(many,i+".tmp",10);
        var batch=Cleaner.AnalyzeProfile(anchor,CancellationToken.None);
        Check(batch.Files.Count==1000,"1000-file scan");
        var f0=batch.Files[0];
        File.Delete(f0.FileName);
        Check(!Cleaner.Remove(f0,anchor),"already removed");
        var f1=batch.Files[1];
        File.SetAttributes(f1.FileName,FileAttributes.ReadOnly);
        try { Check(!Cleaner.Remove(f1,anchor),"read only after preview"); }
        finally { File.SetAttributes(f1.FileName,FileAttributes.Normal); }
    }
    static void SecurityCases(string dir) {
        Directory.CreateDirectory(dir);
        var now=DateTime.UtcNow;
        int bad=0;
        for(int i=0;i<4096;i++) {
            string file="doc"+i+".tmp";
            if(!Cleaner.Inside(dir+"\\"+file,dir)) bad++;
            foreach(string path in new[]{dir+"2\\"+file,dir+@"\..\"+file,dir+"\\"+file+":ads",dir+"/"+file})
                if(Cleaner.Inside(path,dir)) bad++;
        }
        Check(bad==0,"20480 path decisions; errors="+bad);
        bad=0;
        var bits=new[]{FileAttributes.Hidden,FileAttributes.ReadOnly,FileAttributes.System,FileAttributes.ReparsePoint,
            FileAttributes.Offline,FileAttributes.Directory,FileAttributes.Archive,FileAttributes.Encrypted};
        for(int mask=0;mask<256;mask++) {
            FileAttributes attr=0;
            for(int j=0;j<bits.Length;j++) if((mask&(1<<j))!=0) attr|=bits[j];
            for(int t=-1;t<=1;t++)
                if(Cleaner.Eligible(attr,now.AddTicks(t),now)!=((mask&191)==0 && t<0)) bad++;
        }
        Check(bad==0,"768 attribute and age decisions; errors="+bad);
        string icon=Directory.CreateDirectory(Path.Combine(dir,"folder.exe")).FullName;
        Check(ProgramInfo.SafeIcon(icon)==null,"reject directory as icon");
        Check(ProgramInfo.Product(" "+Guid.NewGuid().ToString("B"),true,true)==null,"strict MSI identity");
        var startup=Path.Combine(dir,"start");
        var fileName=Sample(startup,"Protected.lnk",9);
        File.SetAttributes(fileName,FileAttributes.ReadOnly);
        try {
            try { BootRow.Move(startup,dir,"Protected.lnk",false); } catch(IOException) {}
            Check(File.Exists(fileName),"preserve protected shortcut");
        } finally { File.SetAttributes(File.Exists(fileName)?fileName:Path.Combine(dir,"Protected.lnk"),FileAttributes.Normal); }
        var root=Path.Combine(dir,"batch");
        for(int i=0;i<1200;i++) Sample(root,i+".tmp",i%3==0?1:10);
        var scan=new Scan();
        Cleaner.Collect(scan,dir,root,Cleaner.Groups[0],null,now.AddDays(-7));
        Check(scan.Files.Count==800,"mixed batch selection");
        bad=0;
        foreach(var item in scan.Files) {
            int id=int.Parse(Path.GetFileNameWithoutExtension(item.FileName));
            if(id%3==1) File.AppendAllText(item.FileName,"changed");
            if(Cleaner.Remove(item,dir)!=(id%3==2)) bad++;
        }
        for(int i=0;i<1200;i++) if(File.Exists(Path.Combine(root,i+".tmp"))!=(i%3!=2)) bad++;
        Check(bad==0,"1200 mixed files postconditions; errors="+bad);
    }
    static void Main() {
        var anchor=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        var root=Path.Combine(anchor,"Temp");
        Directory.CreateDirectory(root);
        try {
            SecurityCases(Path.Combine(anchor,"cases"));
            Check(Metrics.CpuUsage(40,100,20,60)==50,"cpu delta");
            Check(Metrics.CpuUsage(1,10,1,10)==null,"empty sample");
            Check(Metrics.CpuUsage(10,5,0,0)==null,"inconsistent counters");
            Check(Metrics.CpuUsage(80,100,0,0)==20,"idle excluded");
            var counters=new System.Collections.Generic.Dictionary<string,double>();
            Metrics.AddEngine(counters,"pid_1_luid_a",45);
            Metrics.AddEngine(counters,"pid_2_luid_a",20);
            Metrics.AddEngine(counters,"pid_1_luid_b",55);
            Check(counters.Count==2 && counters["luid_a"]==65,"gpu group by engine");
            Metrics.AddEngine(counters,"pid_3_luid_a",45);
            Check(counters["luid_a"]==100,"gpu capped");
            string ram;
            var usage=Metrics.Ram(out ram);
            Check(usage>=0 && usage<=100,"live memory");
            var metrics=new Metrics();
            Check(!metrics.Cpu().HasValue,"cpu warmup");
            Thread.Sleep(250);
            var cpu=metrics.Cpu();
            Check(cpu>=0 && cpu<=100,"live cpu");
            Check(Metrics.Drives().Count>0,"live disk");
            Check(Metrics.WindowsName().Length>0 && Metrics.CpuName().Length>0,"system info");
            var gpu=Metrics.Gpu();
            Check(!gpu.HasValue || (gpu>=0 && gpu<=100),"gpu optional");
            Check(TaskRow.AppPath(@"C:\Program Files\Demo\Editor.exe") && !TaskRow.AppPath(@"C:relative.exe"),"local desktop path");
            Check(TaskRow.AppPath(Path.Combine(Environment.SystemDirectory,"notepad.exe")),"classic editor path");
            Check(!TaskRow.AppPath(Path.Combine(Environment.SystemDirectory,"cmd.exe")) &&
                !TaskRow.AppPath(Path.Combine(Environment.SystemDirectory,"other","notepad.exe")),"keep Windows restrictions");
            Check(TaskRow.Load(20,100,2)==10,"process normalized CPU");
            Check(TaskRow.Load(-1,100,2)==null,"counter reset");
            var row=new TaskRow { Id=3,Born=300,FilePath="test",Allowed=true };
            Check(!row.Matches(3,301,"test"),"recycled PID");
            row.Allowed=false;
            Check(!row.Matches(3,300,"test"),"protected row");
            var processes=TaskRow.Read(new System.Collections.Generic.List<TaskRow>());
            Check(processes.Any(t=>t.Id==System.Diagnostics.Process.GetCurrentProcess().Id && !t.Allowed),"own process protected");
            Check(BootRow.Status(null)=="Sin verificar" && BootRow.Status(BitConverter.GetBytes(3))=="Deshabilitado","startup state");
            var startup=Path.Combine(anchor,"FakeStart");
            var backup=Path.Combine(anchor,"Disabled");
            var shortcut=Sample(startup,"Demo.lnk",1);
            BootRow.Move(startup,backup,"Demo.lnk",false);
            Check(!File.Exists(shortcut),"pause synthetic shortcut");
            File.WriteAllText(shortcut,"different");
            try { BootRow.Move(startup,backup,"Demo.lnk",true); Check(false,"collision"); }
            catch(IOException) { Check(File.ReadAllText(shortcut)=="different","no overwrite"); }
            File.Delete(shortcut);
            BootRow.Move(startup,backup,"Demo.lnk",true);
            Check(File.Exists(shortcut),"restore synthetic shortcut");
            Check(Preference.Binary("1")==null && Preference.Binary(3)==null,"unknown values");
            var testPath=@"Software\Brisa-Test-"+Guid.NewGuid().ToString("N");
            var pref=new Preference("Demo","",testPath,"Setting",testPath,"Managed","");
            try {
                using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(testPath)) {
                    string label;
                    Check(!pref.Read(out label).HasValue,"missing preference");
                    key.SetValue("Setting",1);
                    pref.Apply(1,0);
                    Check(pref.Read(out label)==0 && pref.Original==1,"change synthetic preference");
                    try { pref.Apply(1,0); Check(false,"stale state"); } catch(IOException) { Check(true,"stale state"); }
                    pref.Apply(0,1);
                    Check(pref.Original==null && pref.Read(out label)==1,"revert preference");
                    key.SetValue("Neighbor","intact");
                    for(int n=0;n<256;n++) pref.Apply(1-n%2,n%2);
                    Check(pref.Read(out label)==1 && pref.Original==null && (string)key.GetValue("Neighbor")=="intact","256 isolated HKCU changes and rollback");
                    key.SetValue("Setting","1");
                    try { pref.Apply(1,0); Check(false,"string value"); }
                    catch(IOException) { Check((string)key.GetValue("Setting")=="1","preserve wrong registry type"); }
                    key.SetValue("Setting",1);
                    key.SetValue("Managed",1);
                    try { pref.Apply(1,0); Check(false,"managed"); } catch(IOException) { Check(true,"managed"); }
                }
            } finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testPath,false); }
            Check(ProgramInfo.Product("bad /x",true,true)==null,"reject non GUID");
            Check(ProgramInfo.Product(Guid.NewGuid().ToString("B"),true,false)==null,"user MSI fallback");
            Check(ProgramInfo.Product(Guid.NewGuid().ToString("B"),true,true)!=null,"machine MSI");
            Check(ProgramInfo.Estimate(120)==122880 && ProgramInfo.Estimate(-1)==null,"size conversion");
            Check(ProgramInfo.Installed("20260230")=="—" && ProgramInfo.Installed("20261228")=="2026-12-28","dates");
            Check(new ProgramInfo{Name="Demo",Vendor="Brisa"}.Match("rIS"),"publisher search");
            Check(ProgramInfo.SafeIcon(@"\\remote\file.exe")==null,"reject remote icon");
            Check(ProgramInfo.PossibleFolder(anchor,"..")==null && ProgramInfo.PossibleFolder(anchor,"FakeStart")==startup,"leftover exact path");
            Check(ProgramInfo.Read().All(x=>!String.IsNullOrWhiteSpace(x.Name)),"desktop inventory");
            int resource;
            string cmdPath=Path.Combine(Environment.SystemDirectory,"cmd.exe");
            Check(ProgramInfo.SafeIcon("\""+cmdPath+"\",-12",out resource)==cmdPath && resource==-12,"indexed icon");
            Check(ProgramInfo.SafeIcon(cmdPath+" /c run")==null,"skip command line");
            Check(new BootRow{Name="  notas"}.Initial=="N" && new TaskRow{Name=" "}.Initial=="?","badge labels");
            Check(new ProgramInfo{Name="Brisa"}.Tint==new BootRow{Name="Brisa"}.Tint,"consistent badge");
            BrowserTests(Path.Combine(anchor,"Perfil de prueba"));
            var now=DateTime.UtcNow;
            var cutoff=now.AddDays(-7);
            Check(!Cleaner.Inside(root+"2\\a",root),"prefijo");
            Check(!Cleaner.Eligible(FileAttributes.ReparsePoint,now.AddDays(-8),cutoff),"enlace");
            Check(!Cleaner.Eligible(FileAttributes.ReadOnly,now.AddDays(-8),cutoff),"solo lectura");
            Check(!Cleaner.Eligible(FileAttributes.Normal,cutoff,cutoff),"limite");
            var old=Path.Combine(root,"old.tmp");
            var recent=Path.Combine(root,"new.tmp");
            File.WriteAllText(old,"a");
            File.SetLastWriteTimeUtc(old,now.AddDays(-9));
            File.WriteAllText(recent,"b");
            var scan=new Scan();
            Cleaner.Collect(scan,anchor,root,Cleaner.Groups[0],null,cutoff);
            Check(scan.Files.Count==1 && scan.Files[0].FileName==old,"seleccion");
            Check(File.Exists(old),"analisis sin borrado");
            var snapshot=scan.Files[0];
            Thread.Sleep(60);
            File.WriteAllText(old,"z");
            File.SetLastWriteTimeUtc(old,snapshot.Modified);
            Check(!Cleaner.Remove(snapshot,anchor) && File.ReadAllText(old)=="z","same file rewritten and timestamp restored");
            scan=new Scan();
            Cleaner.Collect(scan,anchor,root,Cleaner.Groups[0],null,cutoff);
            File.AppendAllText(old,"c");
            Check(!Cleaner.Remove(scan.Files[0],anchor),"cambio");
            File.SetLastWriteTimeUtc(old,now.AddDays(-9));
            scan=new Scan();
            Cleaner.Collect(scan,anchor,root,Cleaner.Groups[0],null,cutoff);
            using(var handle=File.Open(old,FileMode.Open,FileAccess.Read,FileShare.None))
                Check(!Cleaner.Remove(scan.Files[0],anchor),"bloqueado");
            Check(Cleaner.Remove(scan.Files[0],anchor),"borrado");
            Check(!File.Exists(old) && File.Exists(recent),"alcance");
            Check(!Cleaner.Inside(Path.Combine(root,@"..\outside"),root),"parent traversal");
            Check(!Cleaner.Inside(Path.Combine(root,"file:stream"),root),"alternate stream");
            File.WriteAllText(old,"a");
            File.SetLastWriteTimeUtc(old,now.AddDays(-9));
            scan=new Scan();
            Cleaner.Collect(scan,anchor,root,Cleaner.Groups[0],null,cutoff);
            var original=scan.Files[0];
            File.Move(old,old+".saved");
            File.WriteAllText(old,"z");
            File.SetLastWriteTimeUtc(old,original.Modified);
            Check(!Cleaner.Remove(original,anchor) && File.Exists(old),"replacement with same size and timestamp");
            Check(File.Exists(old+".saved"),"preserve original after rename");
        } finally { Directory.Delete(anchor,true); }
    }
}
