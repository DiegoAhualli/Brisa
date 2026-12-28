using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using System.Threading.Tasks;

namespace Brisa {
    partial class App {
        readonly DispatcherTimer taskClock=new DispatcherTimer { Interval=TimeSpan.FromSeconds(3) };
        List<TaskRow> snapshot=new List<TaskRow>();
        bool tasksOpen,freeze,reading;
        int pollId,bootId;
        DataGrid GridBy(string name) {return Find<DataGrid>(name);}
        static void Column(DataGrid grid,string label,string field,double width,string sort=null,string format=null) {
            grid.Columns.Add(new DataGridTextColumn {
                Header=label,SortMemberPath=sort??field,
                Width=width<0 ? new DataGridLength(-width,DataGridLengthUnitType.Star) : new DataGridLength(width),
                MinWidth=80,Binding=new Binding(field){StringFormat=format,TargetNullValue="—"},
                ElementStyle=CellStyle()
            });
        }
        static Style CellStyle() {
            var style=new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(9,0,4,0)));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding("Text"){RelativeSource=RelativeSource.Self}));
            return style;
        }
        void InitActivity() {
            var table=GridBy("Tasks");
            NameColumn(table,"Proceso",2);
            Column(table,"PID","Id",82);
            Column(table,"CPU","Cpu",96,null,"{0:N1} %");
            Column(table,"RAM","Memory",112,"Bytes");
            Column(table,"Acceso","Scope",128);
            var boot=GridBy("BootList");
            NameColumn(boot,"Aplicación",2);
            Column(boot,"Editor","Vendor",-1.5);
            Column(boot,"Origen","Source",142);
            Column(boot,"Estado","State",152);
            Btn("ProcessNav").Click+=delegate { Page(4); };
            Btn("BootNav").Click+=delegate { Page(5); };
            taskClock.Tick+=delegate { Poll(); };
            Btn("Freeze").Click+=delegate { freeze=!freeze; SetPolling(); };
            window.StateChanged+=delegate { SetPolling(); };
            window.Closed+=delegate { tasksOpen=false; taskClock.Stop(); pollId++; bootId++; };
            Find<TextBox>("TaskSearch").TextChanged+=delegate { DisplayTasks(); };
            table.SelectionChanged+=delegate {
                var row=table.SelectedItem as TaskRow;
                Btn("CloseTask").IsEnabled=Btn("KillTask").IsEnabled=changes && row!=null && row.Allowed;
            };
            Btn("CloseTask").Click+=delegate { EndTask(false); };
            Btn("KillTask").Click+=delegate { EndTask(true); };
            Btn("ManageBoot").Click+=delegate { Open("startupapps"); };
            Btn("RefreshBoot").Click+=delegate { LoadBoot(); };
            boot.SelectionChanged+=delegate {
                var row=boot.SelectedItem as BootRow;
                Btn("ToggleBoot").IsEnabled=changes && row!=null && row.Link!=null;
                Btn("ToggleBoot").Content=row!=null && row.Paused ? "Restaurar al inicio" : "Pausar acceso directo";
            };
            Btn("ToggleBoot").Click+=delegate {
                var row=boot.SelectedItem as BootRow;
                if(!changes || row==null || row.Link==null || !Confirm((row.Paused ? "¿Volver a iniciar con Windows? " : "¿Mover a la carpeta de pausa de Brisa? ")+row.Link+"\n\nSe mueve solo el acceso directo de tu usuario.")) return;
                try { row.Toggle(); LoadBoot(); } catch(Exception ex) { Error(ex); }
            };
        }
        void ActivityPage(int index) {
            bootId++;
            tasksOpen=index==4;
            if(tasksOpen) {
                freeze=false;
                snapshot.Clear();
                GridBy("Tasks").ItemsSource=null;
                Label("TaskNote").Text="Buscá por nombre o PID. Solo podés cerrar aplicaciones con ventana de tu sesión.";
                Label("TaskStats").Text="Leyendo procesos…";
            }
            SetPolling();
            if(index==5) LoadBoot();
        }
        void SetPolling() {
            pollId++;
            taskClock.Stop();
            Btn("Freeze").Content=freeze ? "Reanudar" : "Pausar";
            if(!tasksOpen || freeze || window.WindowState==WindowState.Minimized) return;
            taskClock.Start();
            Poll();
        }
        async void Poll() {
            if(reading || !taskClock.IsEnabled) return;
            int id=pollId;
            reading=true;
            var old=snapshot.ToList();
            try {
                var next=await Task.Run(()=> {
                    var rows=TaskRow.Read(old);
                    foreach(var t in rows) if(t.FilePath!=null) t.Icon=FileIcon(t.FilePath);
                    return rows;
                });
                if(id!=pollId) return;
                snapshot=next;
                DisplayTasks();
            } catch(Exception ex) { if(id==pollId) Label("TaskNote").Text=ex.Message; }
            finally { reading=false; }
        }
        void DisplayTasks() {
            var grid=GridBy("Tasks");
            var current=grid.SelectedItem as TaskRow;
            var query=Find<TextBox>("TaskSearch").Text.Trim();
            var rows=snapshot.Where(t=>t.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 || t.Id.ToString().Contains(query)).ToList();
            var sort=grid.Items.SortDescriptions.Count>0 ? grid.Items.SortDescriptions[0] : new SortDescription("Bytes",ListSortDirection.Descending);
            var scroll=ChildScroll(grid);
            double offset=scroll==null ? 0 : scroll.VerticalOffset;
            grid.ItemsSource=rows;
            grid.Items.SortDescriptions.Clear();
            grid.Items.SortDescriptions.Add(sort);
            foreach(var c in grid.Columns) c.SortDirection=c.SortMemberPath==sort.PropertyName ? (ListSortDirection?)sort.Direction : null;
            if(current!=null) grid.SelectedItem=rows.FirstOrDefault(t=>t.Id==current.Id && t.Born==current.Born);
            if(scroll!=null) scroll.ScrollToVerticalOffset(offset);
            Label("TaskStats").Text=rows.Count+" de "+snapshot.Count+" procesos    ·    CPU cada 3 s    ·    RAM en uso por proceso";
        }
        static ScrollViewer ChildScroll(DependencyObject o) {
            for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(o);i++) {
                var child=System.Windows.Media.VisualTreeHelper.GetChild(o,i);
                var scroll=child as ScrollViewer ?? ChildScroll(child);
                if(scroll!=null) return scroll;
            }
            return null;
        }
        void EndTask(bool force) {
            var item=GridBy("Tasks").SelectedItem as TaskRow;
            if(!changes || item==null || !item.Allowed) return;
            if(!Confirm((force ? "¿Forzar el cierre? Se perderán los cambios sin guardar." : "¿Solicitar el cierre de la aplicación?")+
                "\n\n"+item.Name+" · PID "+item.Id+"\n"+item.FilePath)) return;
            try { Label("TaskNote").Text=item.Finish(force); }
            catch(Exception) { Label("TaskNote").Text="La aplicación terminó, cambió o denegó el acceso."; }
            Poll();
        }
        async void LoadBoot() {
            int id=++bootId;
            GridBy("BootList").ItemsSource=null;
            Label("BootNote").Text="Leyendo entradas locales…";
            try {
                var rows=await Task.Run(()=> {
                    var data=BootRow.Read();
                    foreach(var row in data) row.Icon=FileIcon(row.IconFile);
                    return data;
                });
                if(id!=bootId) return;
                GridBy("BootList").ItemsSource=rows;
                Label("BootNote").Text=rows.Count+" entradas visibles. «En carpeta» indica presencia, no confirma ejecución.";
            } catch(Exception ex) { if(id==bootId) Label("BootNote").Text=ex.Message; }
        }
    }
}
