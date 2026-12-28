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
            Capture("Resumen");
            Page(4);
            taskClock.Stop();
            pollId++;
            snapshot=new List<TaskRow>();
            var names=new[]{"Editor de video","Navegador","Biblioteca de música","Explorador","Terminal","Brisa","Calculadora","Fotos","Notas"};
            for(int i=0;i<names.Length;i++) snapshot.Add(new TaskRow { Name=names[i],Id=3000+i*42,Cpu=24.0/(1+i*2),Bytes=(1600L<<20)/(i+1),Scope=i==5 ? "Solo lectura":"Aplicación",Allowed=i!=5 });
            DisplayTasks();
            Label("TaskNote").Text="Simulación con datos de prueba";
            GridBy("Tasks").SelectedIndex=0;
            Capture("Procesos");
            Page(5);
            bootId++;
            GridBy("BootList").ItemsSource=new List<BootRow> {
                new BootRow { Name="Biblioteca de música",Source="Inicio personal",Vendor="—",State="En carpeta",Link="Demo.lnk" },
                new BootRow { Name="Notas",Source="Inicio personal",Vendor="—",State="Pausado en Brisa",Link="Notas.lnk",Paused=true },
                new BootRow { Name="Editor de video",Source="Usuario",Vendor="Estudio",State="Deshabilitado" }
            };
            GridBy("BootList").SelectedIndex=1;
            Label("BootNote").Text="Simulación con datos de prueba";
            Capture("Arranque");
            Page(1);
            Capture("Privacidad");
            Page(2);
            generation++;
            programs=new List<ProgramInfo>();
            for(int i=0;i<names.Length;i++) programs.Add(new ProgramInfo{Name=names[i],Kind=i%3==0 ? "MSI":i%3==1 ? "Escritorio":"Paquete",Vendor="Ejemplo",Bytes=(800L<<20)/(1+i),Date="2026-12-28",Version="1.0"});
            packages="Datos simulados.";
            Filter();
            Capture("Aplicaciones");
            programs.Clear();
            Filter();
        }
        void Capture(string section) {
            window.UpdateLayout();
            var root=(FrameworkElement)window.Content;
            var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Brisa-0.5.0-"+section+".png"))) png.Save(f);
        }
    }
}
