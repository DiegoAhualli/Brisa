using System;
using System.IO;
using Brisa;
class Tests {
    static void Check(bool ok,string message) {
        Console.WriteLine((ok ? "PASS " : "FAIL ")+message);
        if(!ok) Environment.ExitCode=1;
    }
    static void Main() {
        var anchor=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        var root=Path.Combine(anchor,"Temp");
        Directory.CreateDirectory(root);
        try {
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
