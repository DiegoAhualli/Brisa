using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Brisa {
    partial class App {
        sealed class Chart {
            readonly TextBlock value,detail;
            readonly Canvas plot;
            readonly Brush accent;
            readonly Queue<Tuple<double,double?>> points=new Queue<Tuple<double,double?>>();
            public Chart(Panel panel,string title,string hex) {
                accent=ColorOf(hex);
                var content=new StackPanel();
                var header=new StackPanel { Orientation=Orientation.Horizontal };
                header.Children.Add(new System.Windows.Shapes.Ellipse { Width=9,Height=9,Fill=accent,Margin=new Thickness(0,1,8,0) });
                header.Children.Add(new TextBlock { Text=title,FontWeight=FontWeights.SemiBold,Foreground=ColorOf("#334D60") });
                content.Children.Add(header);
                value=new TextBlock { FontSize=28,FontWeight=FontWeights.SemiBold,Text="—" };
                detail=new TextBlock { FontSize=12,Text="Midiendo…",Foreground=ColorOf("#516879"),TextTrimming=TextTrimming.CharacterEllipsis };
                content.Children.Add(value);
                content.Children.Add(detail);
                plot=new Canvas { Height=54,ClipToBounds=true,Margin=new Thickness(0,12,0,0) };
                content.Children.Add(plot);
                panel.Children.Add(new Border { Background=Brushes.White,CornerRadius=new CornerRadius(16),
                    Padding=new Thickness(16,14,16,13),Margin=new Thickness(6,0,6,0),Child=content });
                plot.SizeChanged+=delegate { Paint(); };
            }
            internal void Sample(double seconds,double? percent,string note) {
                if(percent.HasValue && (percent.Value<0 || percent.Value>100 || Double.IsNaN(percent.Value))) percent=null;
                points.Enqueue(Tuple.Create(seconds,percent));
                while(points.Count>31 || points.Peek().Item1<seconds-60) points.Dequeue();
                value.Text=percent.HasValue ? percent.Value.ToString("N0")+" %" : "—";
                detail.Text=note;
                detail.ToolTip=note;
                Paint();
            }
            internal void Reset() {
                points.Clear();
                value.Text="—";
                detail.Text="Midiendo…";
                Paint();
            }
            void Paint() {
                double w=plot.ActualWidth,h=plot.Height-6;
                if(w<10) return;
                plot.Children.Clear();
                for(int i=0;i<3;i++) plot.Children.Add(new System.Windows.Shapes.Line {
                    X2=w,Y1=3+i*h/2,Y2=3+i*h/2,Stroke=ColorOf("#E5EDF2"),StrokeDashArray=new DoubleCollection {3,3} });
                if(points.Count==0) return;
                double now=points.Last().Item1;
                Point? prev=null;
                foreach(var pair in points) {
                    if(!pair.Item2.HasValue) { prev=null; continue; }
                    var p=new Point(3+(w-6)*(1-(now-pair.Item1)/60),3+h*(1-pair.Item2.Value/100));
                    if(prev.HasValue) {
                        var q=prev.Value;
                        plot.Children.Add(new System.Windows.Shapes.Polygon { Points=new PointCollection {q,p,new Point(p.X,h+4),new Point(q.X,h+4)},Fill=accent,Opacity=.11 });
                        plot.Children.Add(new System.Windows.Shapes.Line { X1=q.X,Y1=q.Y,X2=p.X,Y2=p.Y,Stroke=accent,StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round });
                    }
                    prev=p;
                }
                if(prev.HasValue) {
                    var dot=new System.Windows.Shapes.Ellipse { Width=6,Height=6,Fill=accent };
                    Canvas.SetLeft(dot,prev.Value.X-3);
                    Canvas.SetTop(dot,prev.Value.Y-3);
                    plot.Children.Add(dot);
                }
            }
        }
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
        readonly Stopwatch clock=Stopwatch.StartNew();
        Chart processor,memory,graphics;
        Metrics metrics;
        bool onDashboard,paused,gpuBusy,diskBusy,closed;
        int epoch,ticks;
        void InitDashboard() {
            var panel=Find<Panel>("Charts");
            processor=new Chart(panel,"CPU","#047D6D");
            memory=new Chart(panel,"RAM","#4265CA");
            graphics=new Chart(panel,"GPU","#9151BA");
            Label("Machine").Text=Environment.MachineName;
            Label("SystemName").Text=Metrics.WindowsName();
            Label("Chip").Text=Metrics.CpuName();
            foreach(string name in new[]{"Machine","SystemName","Chip"}) Label(name).ToolTip=Label(name).Text;
            Btn("Overview").Click+=delegate { Page(3); };
            Btn("ToClean").Click+=delegate { Page(0); };
            Btn("QuickScan").Click+=async delegate { Page(0); await Run(false); };
            Btn("Pause").Click+=delegate { paused=!paused; SyncTimer(); };
            timer.Tick+=delegate { Tick(); };
            window.StateChanged+=delegate { SyncTimer(); };
            window.Closed+=delegate { closed=true; epoch++; timer.Stop(); };
        }
        void SyncTimer() {
            epoch++;
            timer.Stop();
            Btn("Pause").Content=paused ? "Reanudar" : "Pausar";
            Label("Live").Text=paused ? "En pausa" : "En vivo   ·   últimos 60 s";
            if(!onDashboard || paused || closed || window.WindowState==WindowState.Minimized) return;
            processor.Reset();
            memory.Reset();
            graphics.Reset();
            metrics=new Metrics();
            ticks=0;
            Tick();
            timer.Start();
        }
        void Tick() {
            var seconds=clock.Elapsed.TotalSeconds;
            var cpu=metrics.Cpu();
            processor.Sample(seconds,cpu,cpu.HasValue ? Environment.ProcessorCount+" procesadores lógicos" : "Midiendo…");
            string detail;
            var ram=Metrics.Ram(out detail);
            memory.Sample(seconds,ram,detail);
            if(!gpuBusy) SampleGpu(epoch);
            if(ticks++%5==0 && !diskBusy) SampleDisks(epoch);
        }
        async void SampleGpu(int id) {
            gpuBusy=true;
            try {
                double? gpu=await Task.Run(()=>Metrics.Gpu());
                if(id==epoch) graphics.Sample(clock.Elapsed.TotalSeconds,gpu,gpu.HasValue ? "Motor más activo" : "Sin lectura");
            } finally { gpuBusy=false; }
        }
        async void SampleDisks(int id) {
            diskBusy=true;
            try {
                List<Volume> drives;
                try { drives=await Task.Run(()=>Metrics.Drives()); }
                catch(Exception) { drives=new List<Volume>(); }
                if(id==epoch) ShowVolumes(drives);
            } finally { diskBusy=false; }
        }
        void ShowVolumes(List<Volume> drives) {
            var panel=Find<StackPanel>("Volumes");
            panel.Children.Clear();
            if(drives.Count==0) panel.Children.Add(new TextBlock { Text="Sin unidades fijas disponibles." });
            foreach(var drive in drives) {
                double used=100.0*(drive.Total-drive.Free)/drive.Total;
                var header=new DockPanel { Margin=new Thickness(0,12,0,7) };
                header.Children.Add(new TextBlock { Text=drive.Name+"     "+used.ToString("N0")+" % usado",FontWeight=FontWeights.SemiBold });
                header.Children.Add(new TextBlock { HorizontalAlignment=HorizontalAlignment.Right,Foreground=ColorOf("#425C6B"),
                    Text=Cleaner.Format(drive.Free)+" libres de "+Cleaner.Format(drive.Total) });
                panel.Children.Add(header);
                var bar=new Grid { Height=8 };
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(used,GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(100-used,GridUnitType.Star) });
                var track=new Border { CornerRadius=new CornerRadius(4),Background=ColorOf("#E7EEF1") };
                Grid.SetColumnSpan(track,2);
                bar.Children.Add(track);
                bar.Children.Add(new Border { CornerRadius=new CornerRadius(4),Background=ColorOf(used>=90 ? "#C27525":"#118775") });
                panel.Children.Add(bar);
            }
        }
    }
}
