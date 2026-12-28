using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Brisa {
    internal struct Volume {
        public string Name;
        public long Free, Total;
    }

    internal sealed class Metrics {
        [DllImport("kernel32.dll")]
        static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        [StructLayout(LayoutKind.Sequential)]
        struct Memory {
            public uint Length, Load;
            public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref Memory data);
        ulong previousIdle, previousTotal;
        bool ready;

        internal static double? CpuUsage(ulong idle, ulong total, ulong oldIdle, ulong oldTotal) {
            if (total<=oldTotal || idle<oldIdle || idle-oldIdle>total-oldTotal) return null;
            return 100.0*(total-oldTotal-(idle-oldIdle))/(total-oldTotal);
        }
        internal double? Cpu() {
            ulong idle,kernel,user;
            if (!GetSystemTimes(out idle,out kernel,out user)) { ready=false; return null; }
            var value=ready ? CpuUsage(idle,kernel+user,previousIdle,previousTotal) : null;
            previousIdle=idle;
            previousTotal=kernel+user;
            ready=true;
            return value;
        }
        internal static double? Ram(out string description) {
            var data=new Memory { Length=(uint)Marshal.SizeOf(typeof(Memory)) };
            description="Sin lectura";
            if (!GlobalMemoryStatusEx(ref data) || data.Total==0 || data.Free>data.Total) return null;
            var used=data.Total-data.Free;
            description=Cleaner.Format((long)used)+" de "+Cleaner.Format((long)data.Total);
            return used*100.0/data.Total;
        }
        internal static string CpuName() {
            try {
                var name=Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null) as string;
                return String.IsNullOrWhiteSpace(name) ? "Procesador" : name.Trim();
            } catch (Exception) { return "Procesador"; }
        }
        internal static string WindowsName() {
            try {
                using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) {
                    int build;
                    if (k==null || !Int32.TryParse(k.GetValue("CurrentBuildNumber") as string,out build)) return "Windows";
                    string product=k.GetValue("ProductName","Windows").ToString();
                    if(build>=22000) product=product.Replace("Windows 10","Windows 11");
                    return product+"  ·  "+k.GetValue("DisplayVersion","")+"  ·  Compilación "+build;
                }
            } catch(Exception) { return "Windows"; }
        }
        internal static List<Volume> Drives() {
            var list=new List<Volume>();
            foreach(var disk in DriveInfo.GetDrives()) {
                try {
                    if(disk.DriveType!=DriveType.Fixed || !disk.IsReady) continue;
                    var v=new Volume {Name=disk.Name,Free=disk.AvailableFreeSpace,Total=disk.TotalSize};
                    if(v.Total>0 && v.Free>=0 && v.Free<=v.Total) list.Add(v);
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            return list;
        }
        // Group per-process counters by adapter and physical engine.
        internal static void AddEngine(Dictionary<string,double> totals,string name,double value) {
            int start=name.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
            if(start<0 || value<0 || Double.IsNaN(value) || Double.IsInfinity(value)) return;
            string engine=name.Substring(start);
            double old;
            totals.TryGetValue(engine,out old);
            totals[engine]=Math.Min(100,old+value);
        }
        internal static double? Gpu() {
            var totals=new Dictionary<string,double>();
            try {
                using(var query=new ManagementObjectSearcher("SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine")) {
                    query.Options.Timeout=TimeSpan.FromSeconds(3);
                    using(var rows=query.Get()) {
                        foreach(ManagementObject row in rows) using(row) {
                            if(row["Name"]!=null && row["UtilizationPercentage"]!=null)
                                AddEngine(totals,row["Name"].ToString(),Convert.ToDouble(row["UtilizationPercentage"]));
                        }
                    }
                }
            } catch(Exception) { return null; }
            return totals.Count==0 ? (double?)null : totals.Values.Max();
        }
    }
}
