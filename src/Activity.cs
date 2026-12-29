using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Brisa {
    internal sealed class TaskRow : NamedItem, System.ComponentModel.INotifyPropertyChanged {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        void Notify(string property) {
            var handler=PropertyChanged;
            if(handler!=null) handler(this,new System.ComponentModel.PropertyChangedEventArgs(property));
        }
        internal bool SameInstance(TaskRow next) {
            return next!=null && Id==next.Id && Born>0 && Born==next.Born &&
                Name==next.Name && FilePath==next.FilePath;
        }
        internal void UpdateSample(TaskRow next) {
            Allowed=next.Allowed;
            if(Bytes!=next.Bytes) { Bytes=next.Bytes; Notify("Bytes"); Notify("Memory"); }
            if(Cpu!=next.Cpu) { Cpu=next.Cpu; Notify("Cpu"); }
            if(Scope!=next.Scope) { Scope=next.Scope; Notify("Scope"); }
            if(Icon!=next.Icon) { Icon=next.Icon; Notify("Icon"); }
        }
        public int Id {get;set;}
        public double? Cpu {get;set;}
        public long Bytes {get;set;}
        public string Memory {get {return Cleaner.Format(Bytes);}}
        public string Scope {get;set;}
        public string FilePath {get;set;}
        internal long Born,Time,Stamp;
        internal bool Allowed;
        internal static double? Load(long delta,long elapsed,int cores) {
            if (elapsed<=0 || delta<0 || cores<=0) return null;
            return Math.Min(100,100.0*delta/elapsed/cores);
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool IsProcessCritical(IntPtr handle,out bool critical);
        static readonly string Win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        static readonly int Self=Process.GetCurrentProcess().Id;
        static readonly int Session=Process.GetCurrentProcess().SessionId;
        internal static bool AppPath(string path) {
            if(String.IsNullOrWhiteSpace(path) || path.Length<4 || path[1]!=':' || path[2]!='\\' ||
                path.IndexOf(':',2)>=0) return false;
            try { if(Path.GetFullPath(path)!=path) return false; }
            catch(Exception) { return false; }
            if(!path.StartsWith(Win+"\\",StringComparison.OrdinalIgnoreCase)) return true;
            return new[]{Win,Environment.SystemDirectory}.Any(dir=>
                String.Equals(path,Path.Combine(dir,"notepad.exe"),StringComparison.OrdinalIgnoreCase));
        }
        static bool Desktop(Process p,string path) {
            bool critical;
            return p.Id!=Self && p.SessionId==Session && Session!=0 && p.MainWindowHandle!=IntPtr.Zero &&
                AppPath(path) && IsProcessCritical(p.Handle,out critical) && !critical;
        }
        internal static List<TaskRow> Read(List<TaskRow> before) {
            var prev=before.ToDictionary(t=>t.Id);
            var result=new List<TaskRow>();
            foreach(var p in Process.GetProcesses()) using(p) {
                try {
                    if(p.Id==0) continue;
                    var item=new TaskRow { Id=p.Id,Name=p.ProcessName,Bytes=p.WorkingSet64,Scope="Solo lectura" };
                    try {
                        item.Born=p.StartTime.ToUniversalTime().Ticks;
                        item.Time=p.TotalProcessorTime.Ticks;
                        item.Stamp=Stopwatch.GetTimestamp();
                        TaskRow last;
                        if(prev.TryGetValue(item.Id,out last) && last.Stamp!=0 && last.Born==item.Born)
                            item.Cpu=Load(item.Time-last.Time,(long)((item.Stamp-last.Stamp)*(10000000.0/Stopwatch.Frequency)),Environment.ProcessorCount);
                        if(p.SessionId==Session) {
                            item.FilePath=p.MainModule.FileName;
                            item.Allowed=Desktop(p,item.FilePath);
                            if(item.Allowed) item.Scope="Aplicación";
                        }
                    } catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {}
                    result.Add(item);
                } catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {} catch(NotSupportedException) {}
            }
            return result;
        }
        internal bool Matches(int id,long born,string path) {
            return Allowed && Born!=0 && Id==id && Born==born && FilePath!=null && FilePath==path;
        }
        internal string Finish(bool force) {
            using(var p=Process.GetProcessById(Id)) {
                var handle=p.Handle;
                if(!Matches(p.Id,p.StartTime.ToUniversalTime().Ticks,p.MainModule.FileName) || !Desktop(p,FilePath) || p.HasExited)
                    return "Cambió la aplicación o está protegida. Actualizá la lista.";
                if(force) { p.Kill(); return "Se solicitó finalizar la aplicación."; }
                return p.CloseMainWindow() ? "Cierre solicitado. Revisá si hay documentos sin guardar." : "La aplicación no aceptó el cierre.";
            }
        }
    }

    internal sealed class BootRow : NamedItem {
        public string Source {get;set;}
        public string State {get;set;}
        public string Vendor {get;set;}
        internal string Link,IconFile;
        internal bool Paused;
        static string Personal {get {return Environment.GetFolderPath(Environment.SpecialFolder.Startup);}}
        static string Backup {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Brisa","InicioPausado");}}
        static string CommandFile(string command) {
            try {
                if(String.IsNullOrWhiteSpace(command)) return null;
                string s=Environment.ExpandEnvironmentVariables(command.Trim());
                int end=s.StartsWith("\"") ? s.IndexOf('"',1) : s.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
                if(end<1) return null;
                string f=s.StartsWith("\"") ? s.Substring(1,end-1) : s.Substring(0,end+4);
                if(f.Length>3 && f[1]==':' && f[2]=='\\' && Path.GetFullPath(f)==f &&
                   ProgramInfo.SafeIcon(f)!=null)
                    return f;
            } catch(Exception) {}
            return null;
        }
        static string Publisher(string file) {
            try { if(file!=null) return FileVersionInfo.GetVersionInfo(file).CompanyName ?? "—"; } catch(Exception) {}
            return "—";
        }
        static string ShortcutFile(string file) {
            dynamic shell=null,link=null;
            try {
                if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0) return null;
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                link=shell.CreateShortcut(file);
                return ProgramInfo.SafeIcon(link.TargetPath as string);
            } catch(Exception) {return null;}
            finally {
                if(link!=null) Marshal.ReleaseComObject(link);
                if(shell!=null) Marshal.ReleaseComObject(shell);
            }
        }
        internal static string Status(byte[] data) {
            if(data==null || data.Length<4) return "Sin verificar";
            int value=BitConverter.ToInt32(data,0);
            return value==2 || value==6 ? "Habilitado" : value==3 || value==7 ? "Deshabilitado" : "Sin verificar";
        }
        const string BaseKey=@"Software\Microsoft\Windows\CurrentVersion\";
        internal static List<BootRow> Read() {
            var rows=new List<BootRow>();
            foreach(bool user in new[]{true,false})
            foreach(bool x86 in new[]{false,true}) {
                if(x86 && user) continue;
                try {
                    var hive=user ? Registry.CurrentUser : Registry.LocalMachine;
                    using(var key=hive.OpenSubKey(x86 ? @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run" : BaseKey+"Run"))
                    using(var state=hive.OpenSubKey(BaseKey+@"Explorer\StartupApproved\"+(x86 ? "Run32":"Run"))) {
                        if(key==null) continue;
                        foreach(var name in key.GetValueNames()) {
                            var file=CommandFile(key.GetValue(name) as string);
                            rows.Add(new BootRow {Name=name,Source=user ? "Usuario" : x86 ? "Equipo · 32 bits":"Equipo",
                                Vendor=Publisher(file),IconFile=file,State=Status(state==null ? null : state.GetValue(name) as byte[])});
                        }
                    }
                } catch(UnauthorizedAccessException) {} catch(IOException) {} catch(System.Security.SecurityException) {}
            }
            foreach(var dir in new[]{Personal,Backup,Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)}) {
                if(!Directory.Exists(dir)) continue;
                try { CheckFolder(dir); } catch(Exception) { continue; }
                try {
                    foreach(var f in Directory.GetFiles(dir,"*.lnk")) {
                        var name=Path.GetFileName(f);
                        var file=ShortcutFile(f);
                        rows.Add(new BootRow { Name=Path.GetFileNameWithoutExtension(name),IconFile=file,Vendor=Publisher(file),Source=dir==Personal || dir==Backup ? "Inicio personal":"Inicio común",
                            State=dir==Backup ? "Pausado en Brisa":"En carpeta",Paused=dir==Backup,Link=(dir==Personal || dir==Backup) && Movable(f) ? name:null });
                    }
                } catch(UnauthorizedAccessException) {} catch(IOException) {}
            }
            return rows.OrderBy(r=>r.Name).ToList();
        }
        internal void Toggle() { Move(Personal,Backup,Link,Paused); }
        static bool Movable(string path) {
            const FileAttributes blocked=FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Hidden|
                FileAttributes.ReadOnly|FileAttributes.System|FileAttributes.Encrypted|FileAttributes.Offline;
            return (File.GetAttributes(path)&blocked)==0;
        }
        static void CheckFolder(string dir) {
            if(String.IsNullOrWhiteSpace(dir) || Path.GetFullPath(dir)!=dir || dir.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(dir)).DriveType!=DriveType.Fixed) throw new IOException("Ruta no local.");
            for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent)
                if(d.Exists && (d.Attributes & FileAttributes.ReparsePoint)!=0) throw new IOException("Carpeta redirigida.");
        }
        internal static void Move(string folder,string backup,string name,bool restore) {
            if(String.IsNullOrWhiteSpace(name) || Path.GetFileName(name)!=name || name.Contains(":") ||
               !name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) throw new IOException("Acceso directo inválido.");
            CheckFolder(folder);
            CheckFolder(backup);
            if(!Directory.Exists(folder)) throw new DirectoryNotFoundException();
            string from=Path.Combine(restore ? backup : folder,name),to=Path.Combine(restore ? folder : backup,name);
            if(!Movable(from) || File.Exists(to) || Directory.Exists(to))
                throw new IOException("No se puede mover el acceso directo sin riesgo de sobrescritura.");
            if(!restore) Directory.CreateDirectory(backup);
            CheckFolder(backup);
            CheckFolder(folder);
            File.Move(from,to);
        }
    }
}
