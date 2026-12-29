using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace Brisa {
    internal abstract class NamedItem {
        public object Icon {get;set;}
        public string Name {get;set;}
        static readonly string[] Colors={"#117769","#405DB1","#864BA6","#AE5328","#316F92","#AD4368"};
        public string Initial { get { return String.IsNullOrWhiteSpace(Name) ? "?" : StringInfo.GetNextTextElement(Name.Trim()).ToUpperInvariant(); } }
        public string Tint { get { return Colors[(Name??"").Aggregate(0,(h,c)=>(h*31+c)%65536)%Colors.Length]; } }
    }
    internal sealed class ProgramInfo : NamedItem {
        public string Vendor {get;set;}
        public string Version {get;set;}
        public string Date {get;set;}
        public string Kind {get;set;}
        public long? Bytes {get;set;}
        public string Size {get {return Bytes.HasValue ? Cleaner.Format(Bytes.Value) : "—";}}
        internal string Code,IconFile,PackageId;
        internal int IconIndex;
        internal static string Product(string name,bool msi,bool machine) {
            Guid value;
            return machine && msi && name!=null && name.Length==38 &&
                Guid.TryParseExact(name,"B",out value) && value!=Guid.Empty &&
                String.Equals(name,value.ToString("B"),StringComparison.OrdinalIgnoreCase) ? value.ToString("B") : null;
        }
        internal static long? Estimate(object n) {
            long kb;
            return Int64.TryParse(Convert.ToString(n),NumberStyles.None,CultureInfo.InvariantCulture,out kb) && kb>0 && kb<=Int64.MaxValue/1024 ? (long?)(kb*1024) : null;
        }
        internal static string Installed(string value) {
            DateTime d;
            return DateTime.TryParseExact(value,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d) ? d.ToString("yyyy-MM-dd") : "—";
        }
        internal bool Match(string query) {
            return (Name??"").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0 ||
                (Vendor??"").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
        }
        internal static string SafeIcon(string value) {
            int index;
            return SafeIcon(value,out index);
        }
        internal static string SafeIcon(string value,out int index) {
            index=0;
            if(String.IsNullOrWhiteSpace(value)) return null;
            try {
                string path=Environment.ExpandEnvironmentVariables(value.Trim());
                int comma=path.LastIndexOf(',');
                int resource;
                if(comma>0 && Int32.TryParse(path.Substring(comma+1).Trim(),out resource)) {
                    index=resource;
                    path=path.Substring(0,comma).Trim();
                }
                path=path.Trim('"');
                string ext=Path.GetExtension(path).ToLowerInvariant();
                if(ext!=".exe" && ext!=".ico" && ext!=".dll") return null;
                if(path.Length<4 || path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0 || Path.GetFullPath(path)!=path ||
                   new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed) return null;
                for(var d=new FileInfo(path).Directory;d!=null;d=d.Parent)
                    if((d.Attributes&FileAttributes.ReparsePoint)!=0) return null;
                return (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Directory))==0 ? path:null;
            } catch(Exception) { return null; }
        }
        internal static List<ProgramInfo> Read() {
            var entries=new List<ProgramInfo>();
            foreach(var hive in new[]{ RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach(var view in new[]{ RegistryView.Registry64, RegistryView.Registry32 }) {
                try {
                    using(var key=RegistryKey.OpenBaseKey(hive,view))
                    using(var folder=key.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) {
                        if(folder==null) continue;
                        foreach(string id in folder.GetSubKeyNames()) {
                            try {
                                using(var item=folder.OpenSubKey(id)) {
                                    if(item==null || Equals(item.GetValue("SystemComponent"),1) || Equals(item.GetValue("NoRemove"),1)) continue;
                                    var name=item.GetValue("DisplayName") as string;
                                    if(String.IsNullOrWhiteSpace(name)) continue;
                                    bool msi=Equals(item.GetValue("WindowsInstaller"),1);
                                    int index;
                                    string iconFile=SafeIcon(item.GetValue("DisplayIcon") as string,out index);
                                    entries.Add(new ProgramInfo { Name=name.Trim(),Code=Product(id,msi,hive==RegistryHive.LocalMachine),
                                        Vendor=item.GetValue("Publisher") as string ?? "—",Version=item.GetValue("DisplayVersion") as string ?? "—",
                                        Date=Installed(item.GetValue("InstallDate") as string),Kind=msi ? "MSI":"Escritorio",
                                        IconFile=iconFile,IconIndex=index,Bytes=Estimate(item.GetValue("EstimatedSize")) });
                                }
                            } catch(UnauthorizedAccessException) {} catch(IOException) {} catch(System.Security.SecurityException) {}
                        }
                    }
                } catch(UnauthorizedAccessException) {} catch(IOException) {} catch(System.Security.SecurityException) {}
            }
            return entries.GroupBy(p=>new{p.Name,p.Code,p.Version,p.Vendor}).Select(g=>g.First()).OrderBy(p=>p.Name).ToList();
        }
        // AppsFolder exposes launchable packaged apps for the current session.
        internal static List<ProgramInfo> Packaged() {
            var list=new List<ProgramInfo>();
            dynamic shell=null,folder=null,items=null;
            try {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
                folder=shell.NameSpace("shell:AppsFolder");
                if(folder==null) throw new InvalidOperationException();
                items=folder.Items();
                int count=items.Count;
                for(int i=0;i<count;i++) {
                    dynamic item=items.Item(i);
                    try {
                        string family=item.ExtendedProperty("System.AppUserModel.PackageFamilyName") as string;
                        string name=item.Name as string;
                        if(String.IsNullOrEmpty(family) || String.IsNullOrWhiteSpace(name)) continue;
                        string full=item.ExtendedProperty("System.AppUserModel.PackageFullName") as string;
                        string[] pieces=(full??"").Split('_');
                        list.Add(new ProgramInfo { Name=name,PackageId=item.Path as string,Kind="Paquete",Vendor=item.ExtendedProperty("System.Company") as string ?? "—",
                            Version=pieces.Length>1 ? pieces[1] : "—",Date="—" });
                    } catch(COMException) {} finally { Release(item); }
                }
            } finally { Release(items);Release(folder);Release(shell); }
            return list;
        }
        static void Release(object value) { if(value!=null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
        internal static string PossibleFolder(string parent,string name) {
            if(String.IsNullOrEmpty(parent) || String.IsNullOrWhiteSpace(name) || name.Length<3 ||
                name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name.Trim(' ','.')!=name ||
                new[]{"Microsoft","Windows","Packages","Programs","Temp","Common Files","Google","Brisa"}.Contains(name,StringComparer.OrdinalIgnoreCase)) return null;
            try {
                string path=Path.Combine(parent,name);
                if(!Directory.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return null;
                return path;
            } catch(Exception) {return null;}
        }
    }
}
