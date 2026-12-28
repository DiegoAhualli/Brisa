using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace Brisa {
    partial class App {
        partial void Preview() {
            if(Environment.GetEnvironmentVariable("BRISA_PREVIEW")!="1") return;
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("es-AR");
            timer.Stop();
            epoch++;
            Label("Machine").Text="EQUIPO-DEMO";
            Label("SystemName").Text="Windows 11 Pro  ·  24H2  ·  Compilación 26100";
            Label("Chip").Text="AMD Ryzen 7 5700X 8-Core Processor";
            Label("Live").Text="Simulación   ·   últimos 60 s";
            processor.Reset(); memory.Reset(); graphics.Reset();
            var random=new Random(14);
            for(int i=0;i<=30;i++) {
                processor.Sample(i*2,15+random.Next(19)+(i%7==0 ? 36 : 0),"16 procesadores lógicos");
                memory.Sample(i*2,41+Math.Cos(i/3.0)*5+random.Next(3),"6,2 GB de 16 GB");
                graphics.Sample(i*2,5+random.Next(15)+(i>7 && i<16 ? 30 : 0),"Motor más activo");
            }
            ShowVolumes(new List<Volume>{new Volume {Name=@"C:\",Total=512L<<30,Free=172L<<30}});
            Label("Estimate").Text="2,4 GB en 1.284 archivos  ·  Último análisis de esta sesión";
            window.Width=1120;
            window.Height=800;
            window.UpdateLayout();
            var root=(FrameworkElement)window.Content;
            var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Brisa-0.2.0.png"))) png.Save(f);
        }
    }
}
