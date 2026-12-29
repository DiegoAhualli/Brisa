using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Brisa {
    internal sealed class Entry {
        internal string FileName, Root, Group, ProcessName;
        internal DateTime Modified;
        internal long Length,ChangeStamp;
        internal uint Volume, IndexHi, IndexLo;
        public string PathLabel { get { return FileName; } }
        public string Size { get { return Cleaner.Format(Length); } }
    }

    internal sealed class Scan {
        internal readonly List<Entry> Files = new List<Entry>();
        internal int Skipped;
    }

    internal static class Cleaner {
        internal static readonly string[] Groups = {
            "Temporales", "DirectX", "Chrome", "Edge", "Firefox"
        };
        static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static string Format(long bytes) {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double n = bytes;
            int i = 0;
            while (n >= 1024 && i < units.Length - 1) { n /= 1024; i++; }
            return n.ToString(i == 0 ? "N0" : "N1") + " " + units[i];
        }
        internal static bool Inside(string path, string root) {
            if (String.IsNullOrWhiteSpace(path) || String.IsNullOrWhiteSpace(root) ||
                path.Length<4 || path[1]!=':' || path[2]!='\\' || !Char.IsLetter(path[0]) ||
                path.IndexOf(':',2)>=0 || path.IndexOf('/')>=0) return false;
            try {
                return path.StartsWith(root.TrimEnd('\\')+"\\", StringComparison.Ordinal) &&
                    Path.GetFullPath(path)==path && Path.GetFullPath(root)==root;
            } catch (Exception e) { if (!Recoverable(e)) throw; return false; }
        }
        internal static bool Eligible(FileAttributes flags, DateTime modified, DateTime cutoff) {
            return (flags & (FileAttributes.ReparsePoint | FileAttributes.System |
                FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.Encrypted | FileAttributes.ReadOnly | FileAttributes.Offline)) == 0 && modified < cutoff;
        }
        static bool Ordinary(string path, string anchor) {
            if (!Inside(path, anchor)) return false;
            for (var d = new DirectoryInfo(path); d != null; d = d.Parent) {
                if ((d.Attributes & (FileAttributes.ReparsePoint|FileAttributes.Offline)) != 0) return false;
                if (d.FullName == anchor) return true;
            }
            return false;
        }
        static bool Recoverable(Exception e) {
            return e is IOException || e is UnauthorizedAccessException ||
                e is System.Security.SecurityException || e is ArgumentException || e is NotSupportedException;
        }
        internal static void Collect(Scan scan, string anchor, string root, string group, string process, DateTime cutoff, CancellationToken token=default(CancellationToken)) {
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(root)) return;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0) {
                token.ThrowIfCancellationRequested();
                string dir = stack.Pop();
                try {
                    if (!Ordinary(dir, anchor)) { scan.Skipped++; continue; }
                    foreach (var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
                        try {
                            token.ThrowIfCancellationRequested();
                            var flags = item.Attributes;
                            if ((flags & (FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden | FileAttributes.Encrypted | FileAttributes.Offline)) != 0) {
                                scan.Skipped++; continue;
                            }
                            if (item is DirectoryInfo) { stack.Push(item.FullName); continue; }
                            if (!Eligible(flags, item.LastWriteTimeUtc, cutoff)) continue;
                            var file=new Entry { Root=root, Group=group, ProcessName=process,
                                FileName=item.FullName, Modified=item.LastWriteTimeUtc, Length=((FileInfo)item).Length };
                            if (!Inside(file.FileName,root) || !Validate(file,false)) { scan.Skipped++; continue; }
                            scan.Files.Add(file);
                        } catch (Exception ex) { if (!Recoverable(ex)) throw; scan.Skipped++; }
                    }
                } catch (Exception ex) { if (!Recoverable(ex)) throw; scan.Skipped++; }
            }
        }
        internal static Scan Analyze(CancellationToken token) {
            return AnalyzeProfile(Local,token);
        }
        internal static Scan AnalyzeProfile(string location, CancellationToken token) {
            token.ThrowIfCancellationRequested();
            if (String.IsNullOrWhiteSpace(location) || !Path.IsPathRooted(location) ||
                location.StartsWith(@"\\") || Path.GetPathRoot(location).Length != 3 ||
                Path.GetFullPath(location)!=location || location.Length<=3 ||
                new DriveInfo(Path.GetPathRoot(location)).DriveType!=DriveType.Fixed)
                throw new IOException("Se necesita un perfil local.");
            var result = new Scan();
            var now = DateTime.UtcNow;
            Collect(result, location, Path.Combine(location,"Temp"), Groups[0], null, now.AddDays(-7),token);
            Collect(result, location, Path.Combine(location,"D3DSCache"), Groups[1], null, now.AddDays(-1),token);
            string[] profiles = { @"Google\Chrome\User Data", @"Microsoft\Edge\User Data", @"Mozilla\Firefox\Profiles" };
            string[] names = { "chrome", "msedge", "firefox" };
            for (int i=0; i<profiles.Length; i++) {
                var parent = Path.Combine(location, profiles[i]);
                try {
                    if (!Directory.Exists(parent) || !Ordinary(parent, location)) continue;
                    foreach (var profile in Directory.GetDirectories(parent)) {
                        var name = Path.GetFileName(profile);
                        if (i!=2 && name!="Default" && !System.Text.RegularExpressions.Regex.IsMatch(name,@"^Profile [0-9]+$")) continue;
                        if (!Ordinary(profile, location)) { result.Skipped++; continue; }
                        var dirs = i==2 ? new[]{@"cache2\entries"} : new[]{@"Cache\Cache_Data","Code Cache","GPUCache"};
                        foreach (string sub in dirs)
                            Collect(result, location, Path.Combine(profile,sub), Groups[i+2], names[i], now.AddDays(-1),token);
                    }
                } catch (Exception ex) { if (!Recoverable(ex)) throw; result.Skipped++; }
            }
            return result;
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sa,
            uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder path, uint count, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        struct Info {
            public uint Attributes, CreatedLo, CreatedHi, AccessLo, AccessHi, WriteLo, WriteHi,
                Volume, SizeHi, SizeLo, Links, IndexHi, IndexLo;
        }
        [DllImport("kernel32.dll")]
        static extern bool GetFileInformationByHandle(SafeFileHandle h, out Info info);
        [DllImport("kernel32.dll")]
        static extern bool SetFileInformationByHandle(SafeFileHandle h, int kind, ref int delete, uint size);

        [StructLayout(LayoutKind.Sequential)]
        struct Basic {
            public long Created,Accessed,Written,Changed;
            public uint Flags;
        }
        [DllImport("kernel32.dll")]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle handle,int kind,out Basic data,uint length);

        // Check and mark the same exclusive handle. Never follow a final symlink.
        internal static bool Remove(Entry file, string anchor) {
            try {
                if (!Inside(file.FileName,file.Root) || !Ordinary(file.Root,anchor) ||
                    !Ordinary(Path.GetDirectoryName(file.FileName),anchor)) return false;
                return Validate(file,true);
            } catch (Exception ex) { if (!Recoverable(ex)) throw; return false; }
        }

        // Capture identity during preview. Refuse replacements even with identical metadata.
        static bool Validate(Entry file, bool deleting) {
            using (var h = CreateFile(file.FileName,deleting ? 0x10080u : 0x80u,
                    deleting ? 0u : 7u,IntPtr.Zero,3,0x00200000,IntPtr.Zero)) {
                if (h.IsInvalid) return false;
                Basic basic;
                if(!GetFileInformationByHandleEx(h,0,out basic,(uint)Marshal.SizeOf(typeof(Basic))) ||
                    basic.Changed<=0 || (deleting && file.ChangeStamp!=basic.Changed)) return false;
                Info info;
                if (!GetFileInformationByHandle(h,out info) || info.Links!=1 ||
                    (info.IndexHi==0 && info.IndexLo==0) ||
                    !Eligible((FileAttributes)info.Attributes,file.Modified,DateTime.UtcNow.AddDays(file.Group==Groups[0]?-7:-1)) ||
                    (((long)info.SizeHi<<32)|info.SizeLo)!=file.Length ||
                    (((long)info.WriteHi<<32)|info.WriteLo)!=file.Modified.ToFileTimeUtc()) return false;
                var path = new StringBuilder(512);
                uint n = GetFinalPathNameByHandle(h,path,(uint)path.Capacity,0);
                if (n==0 || n>=path.Capacity || path.ToString()!=@"\\?\"+file.FileName) return false;
                if (!deleting) {
                    file.ChangeStamp=basic.Changed;
                    file.Volume=info.Volume;
                    file.IndexHi=info.IndexHi;
                    file.IndexLo=info.IndexLo;
                    return true;
                }
                if (file.Volume!=info.Volume || file.IndexHi!=info.IndexHi || file.IndexLo!=info.IndexLo) return false;
                int yes=1;
                return SetFileInformationByHandle(h,4,ref yes,4);
            }
        }
        static bool Running(string name) {
            try {
                var apps=Process.GetProcessesByName(name);
                foreach(var app in apps) app.Dispose();
                return apps.Length>0;
            } catch (System.ComponentModel.Win32Exception) { return true; }
              catch (InvalidOperationException) { return true; }
        }
        internal static int Clean(List<Entry> files, CancellationToken token) {
            int count=0;
            string last=null;
            bool busy=false;
            var age=Stopwatch.StartNew();
            foreach (var f in files) {
                if (token.IsCancellationRequested) break;
                if (last!=f.ProcessName || age.ElapsedMilliseconds>=500) {
                    last=f.ProcessName;
                    busy=last!=null && Running(last);
                    age.Restart();
                }
                if (!busy && Remove(f,Local)) count++;
            }
            return count;
        }
    }
}
