using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Brisa {
    internal sealed class Entry {
        internal string FileName, Root, Group, ProcessName;
        internal DateTime Modified;
        internal long Length;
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
            return path.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.Ordinal);
        }
        internal static bool Eligible(FileAttributes flags, DateTime modified, DateTime cutoff) {
            return (flags & (FileAttributes.ReparsePoint | FileAttributes.System |
                FileAttributes.Directory | FileAttributes.ReadOnly | FileAttributes.Offline)) == 0 && modified < cutoff;
        }
        static bool Ordinary(string path, string anchor) {
            if (!Inside(path, anchor)) return false;
            for (var d = new DirectoryInfo(path); d != null; d = d.Parent) {
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                if (d.FullName == anchor) return true;
            }
            return false;
        }
        static bool Recoverable(Exception e) {
            return e is IOException || e is UnauthorizedAccessException ||
                e is System.Security.SecurityException || e is ArgumentException || e is NotSupportedException;
        }
        internal static void Collect(Scan scan, string anchor, string root, string group, string process, DateTime cutoff) {
            if (!Directory.Exists(root)) return;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0) {
                string dir = stack.Pop();
                try {
                    if (!Ordinary(dir, anchor)) { scan.Skipped++; continue; }
                    foreach (var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
                        try {
                            var flags = item.Attributes;
                            if ((flags & (FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Offline)) != 0) {
                                scan.Skipped++; continue;
                            }
                            if (item is DirectoryInfo) { stack.Push(item.FullName); continue; }
                            if (!Eligible(flags, item.LastWriteTimeUtc, cutoff)) continue;
                            scan.Files.Add(new Entry { Root=root, Group=group, ProcessName=process,
                                FileName=item.FullName, Modified=item.LastWriteTimeUtc, Length=((FileInfo)item).Length });
                        } catch (Exception ex) { if (!Recoverable(ex)) throw; scan.Skipped++; }
                    }
                } catch (Exception ex) { if (!Recoverable(ex)) throw; scan.Skipped++; }
            }
        }
        internal static Scan Analyze() {
            if (String.IsNullOrWhiteSpace(Local) || Path.GetPathRoot(Local).Length != 3)
                throw new IOException("Se necesita un perfil local.");
            var result = new Scan();
            var now = DateTime.UtcNow;
            Collect(result, Local, Path.Combine(Local,"Temp"), Groups[0], null, now.AddDays(-7));
            Collect(result, Local, Path.Combine(Local,"D3DSCache"), Groups[1], null, now.AddDays(-1));
            string[] profiles = { @"Google\Chrome\User Data", @"Microsoft\Edge\User Data", @"Mozilla\Firefox\Profiles" };
            string[] names = { "chrome", "msedge", "firefox" };
            for (int i=0; i<profiles.Length; i++) {
                var parent = Path.Combine(Local, profiles[i]);
                try {
                    if (!Directory.Exists(parent) || !Ordinary(parent, Local)) continue;
                    foreach (var profile in Directory.GetDirectories(parent)) {
                        var name = Path.GetFileName(profile);
                        if (i!=2 && name!="Default" && !name.StartsWith("Profile ")) continue;
                        var dirs = i==2 ? new[]{@"cache2\entries"} : new[]{@"Cache\Cache_Data","Code Cache","GPUCache"};
                        foreach (string sub in dirs)
                            Collect(result, Local, Path.Combine(profile,sub), Groups[i+2], names[i], now.AddDays(-1));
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

        // Check and mark the same exclusive handle. Never follow a final symlink.
        internal static bool Remove(Entry file, string anchor) {
            try {
                if (!Inside(file.FileName,file.Root) || !Ordinary(file.Root,anchor) ||
                    !Ordinary(Path.GetDirectoryName(file.FileName),anchor)) return false;
                using (var h = CreateFile(file.FileName,0x10080,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero)) {
                    if (h.IsInvalid) return false;
                    var path = new StringBuilder(32768);
                    uint n = GetFinalPathNameByHandle(h,path,(uint)path.Capacity,0);
                    if (n==0 || n>=path.Capacity || path.ToString()!=@"\\?\"+file.FileName) return false;
                    Info info;
                    if (!GetFileInformationByHandle(h,out info) || info.Links!=1 ||
                        !Eligible((FileAttributes)info.Attributes,file.Modified,DateTime.UtcNow.AddDays(file.Group==Groups[0]?-7:-1)) ||
                        (((long)info.SizeHi<<32)|info.SizeLo)!=file.Length ||
                        (((long)info.WriteHi<<32)|info.WriteLo)!=file.Modified.ToFileTimeUtc()) return false;
                    int yes=1;
                    return SetFileInformationByHandle(h,4,ref yes,4);
                }
            } catch (Exception ex) { if (!Recoverable(ex)) throw; return false; }
        }
        internal static int Clean(List<Entry> files) {
            int count=0;
            var busy = new HashSet<string>();
            foreach (var p in Process.GetProcesses()) {
                using (p) {
                    try { busy.Add(p.ProcessName.ToLowerInvariant()); }
                    catch (InvalidOperationException) { }
                }
            }
            foreach (var f in files)
                if (!busy.Contains(f.ProcessName) && Remove(f,Local)) count++;
            return count;
        }
    }
}
