using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("Brisa")]
[assembly: AssemblyProduct("Brisa")]
[assembly: AssemblyVersion("0.5.4.0")]
[assembly: AssemblyFileVersion("0.5.4.0")]

namespace Brisa {
    partial class App {
        partial void Preview();
        Window window;
        Scan scan = new Scan();
        List<CheckBox> checks = new List<CheckBox>();
        List<ProgramInfo> programs = new List<ProgramInfo>();
        bool busy, closeAfter;
        CancellationTokenSource cancel;
        int generation;
        T Find<T>(string name) where T:class { return (T)window.FindName(name); }
        Button Btn(string name) { return Find<Button>(name); }
        TextBlock Label(string name) { return Find<TextBlock>(name); }
        DataGrid List { get { return GridBy("List"); } }
        static Brush ColorOf(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        [STAThread]
        public static void Main() {
            var app = new Application();
            var ui = new App();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                ui.window = (Window)System.Windows.Markup.XamlReader.Load(stream);
            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("Brisa.ico")) {
                var frames = new System.Windows.Media.Imaging.IconBitmapDecoder(icon,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
                ui.window.Icon = frames.First(f => f.PixelWidth == 32);
            }
            ui.Setup();
            if (Environment.GetCommandLineArgs().Contains("--test-ui")) {
                ui.window.Loaded+=async delegate {
                    await Task.Delay(3000);
                    try {
                        if(ui.ticks<2 || ui.Find<StackPanel>("Volumes").Children.Count==0) throw new Exception("live samples");
                        ui.Smoke();
                    } catch(Exception ex) {
                        Console.Error.WriteLine(ex);
                        Environment.Exit(1);
                    }
                };
            }
            app.Run(ui.window);
        }
        bool changes;
        void AccessMode(bool enabled) {
            changes=enabled;
            Btn("Access").Content=changes ? "Cambios habilitados  ·  Bloquear" : "Solo lectura  ·  Habilitar cambios";
            Btn("Access").Background=ColorOf(changes ? "#FFE5BF" : "#D7EFE9");
            Btn("Access").ToolTip=changes ? "Volver al modo de solo lectura" : "Permitir cambios hasta cerrar o volver a bloquear";
            Btn("Delete").IsEnabled=changes && Selected().Count>0;
            TaskActions(true);
            var boot=GridBy("BootList").SelectedItem as BootRow;
            Btn("ToggleBoot").IsEnabled=changes && boot!=null && boot.Link!=null;
            Btn("Uninstall").IsEnabled=changes && List.SelectedItems.Count!=0 && !uninstalling;
            if(Find<UIElement>("Options").IsVisible) ShowPrivacy();
        }
        void Setup() {
            Btn("Access").Click+=delegate {
                if(busy || uninstalling) return;
                if(changes) { AccessMode(false); return; }
                if(Confirm("¿Permitir cambios durante esta sesión?\n\nPodrás limpiar archivos, cerrar aplicaciones, gestionar el arranque, ajustar preferencias y desinstalar. Cada acción requiere confirmación. El bloqueo no deshace cambios previos.")) AccessMode(true);
            };
            window.Height=Math.Min(window.Height,SystemParameters.WorkArea.Height);
            window.Width=Math.Min(window.Width,SystemParameters.WorkArea.Width);
            Btn("Cancel").Click+=delegate {
                if (cancel!=null) cancel.Cancel();
                Btn("Cancel").IsEnabled=false;
                Label("Status").Text="Cancelando… Los archivos ya eliminados no se recuperan.";
            };
            Btn("Home").Click += delegate { Page(0); };
            Btn("Privacy").Click += delegate { Page(1); };
            Btn("Programs").Click += delegate { Page(2); };
            Btn("Analyze").Click += async delegate { await Run(false); };
            Btn("Delete").Click += async delegate { await Run(true); };
            Btn("Review").Click += delegate {
                var table = new DataGrid { IsReadOnly=true, AutoGenerateColumns=false, ItemsSource=Selected(),
                    HeadersVisibility=DataGridHeadersVisibility.Column, GridLinesVisibility=DataGridGridLinesVisibility.None,
                    RowHeight=30, AlternatingRowBackground=ColorOf("#F1F5F7") };
                table.Columns.Add(new DataGridTextColumn { Header="Tamaño", Width=110, Binding=new System.Windows.Data.Binding("Size") });
                table.Columns.Add(new DataGridTextColumn { Header="Ruta completa", Binding=new System.Windows.Data.Binding("PathLabel") });
                new Window { Owner=window, Title="Selección • Brisa", Width=850, Height=500,
                    WindowStartupLocation=WindowStartupLocation.CenterOwner, Content=table }.ShowDialog();
            };
            window.Closing += (s,e) => { if (busy) { e.Cancel=true; closeAfter=true; cancel.Cancel(); } };
            InitApps();
            InitActivity();
            InitDashboard();
            Draw(false);
            AccessMode(false);
            window.Loaded+=delegate { Page(3); };
        }
        void Page(int index) {
            string[] pages={"Main","Options","Apps","Dashboard","TaskPage","BootPage"}, buttons={"Home","Privacy","Programs","Overview","ProcessNav","BootNav"};
            for(int i=0;i<pages.Length;i++) {
                Find<UIElement>(pages[i]).Visibility=i==index ? Visibility.Visible : Visibility.Collapsed;
                Btn(buttons[i]).Background=i==index ? ColorOf("#295063") : Brushes.Transparent;
            }
            Label("TitleText").Text=new[]{"Limpieza","Privacidad y sistema","Aplicaciones","Resumen","Procesos","Arranque"}[index];
            if(index==1) ShowPrivacy();
            ActivityPage(index);
            onDashboard=index==3;
            SyncTimer();
            if(index==2) {
                RefreshPrograms(++generation);
            }
        }
        void Open(string page) {
            try { Process.Start(new ProcessStartInfo("ms-settings:"+page) { UseShellExecute=true }); }
            catch(Exception ex) { Error(ex); }
        }
        void Card(string title,string description,string caption,string page) {
            var box=new StackPanel();
            box.Children.Add(new TextBlock { Text=title, Style=(Style)window.Resources["Heading"] });
            box.Children.Add(new TextBlock { Text=description, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,6,0,12) });
            var b=new Button { Content=caption, HorizontalAlignment=HorizontalAlignment.Left };
            b.Click+=delegate { Open(page); };
            box.Children.Add(b);
            Find<StackPanel>("Settings").Children.Add(new Border { Style=(Style)window.Resources["Card"], Child=box });
        }
        void Draw(bool done) {
            checks.Clear();
            var rows=Find<StackPanel>("Rows");
            rows.Children.Clear();
            string[] notes={"Perfil de usuario · más de 7 días","Caché de sombreadores · más de 24 h","Caché web · más de 24 h","Caché web · más de 24 h","Caché web · más de 24 h"};
            for (int i=0;i<Cleaner.Groups.Length;i++) {
                string group=Cleaner.Groups[i];
                var files=scan.Files.Where(f=>f.Group==group).ToList();
                var row=new DockPanel { Margin=new Thickness(0,7,8,7) };
                var size=new TextBlock { Text=done ? Cleaner.Format(files.Sum(f=>f.Length)) : "—", VerticalAlignment=VerticalAlignment.Center, FontWeight=FontWeights.SemiBold };
                DockPanel.SetDock(size,Dock.Right);
                row.Children.Add(size);
                var text=new StackPanel { Margin=new Thickness(8,0,0,0) };
                text.Children.Add(new TextBlock { Text=group, FontWeight=FontWeights.SemiBold });
                text.Children.Add(new TextBlock { Text=notes[i], FontSize=12, Foreground=ColorOf("#546B79") });
                var check=new CheckBox { Content=text, Tag=group, IsEnabled=files.Count>0, VerticalContentAlignment=VerticalAlignment.Center };
                check.Checked+=delegate { Update(); };
                check.Unchecked+=delegate { Update(); };
                checks.Add(check);
                row.Children.Add(check);
                rows.Children.Add(row);
            }
            try {
            var drive=new DriveInfo(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
            Label("Disk").Text=drive.Name+"    "+Cleaner.Format(drive.AvailableFreeSpace)+" libres de "+Cleaner.Format(drive.TotalSize);
            } catch (Exception ex) {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)) throw;
                Label("Disk").Text="Espacio no disponible";
            }
            if(done) Update();
            Label("Estimate").Text=done ? Cleaner.Format(scan.Files.Sum(f=>f.Length))+" en "+scan.Files.Count.ToString("N0")+" archivos  ·  Último análisis de esta sesión" : "Analizá el equipo para calcularlo.";
        }
        List<Entry> Selected() {
            var groups=checks.Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToList();
            return scan.Files.Where(f=>groups.Contains(f.Group)).ToList();
        }
        void Update() {
            var files=Selected();
            Label("Total").Text=Cleaner.Format(files.Sum(f=>f.Length));
            Btn("Review").IsEnabled=files.Count>0;
            Btn("Delete").IsEnabled=changes && files.Count>0;
        }
        bool Confirm(string message) {
            return MessageBox.Show(window,message,"Brisa",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        void Error(Exception ex) { MessageBox.Show(window,ex.Message,"Brisa",MessageBoxButton.OK,MessageBoxImage.Error); }
        async Task Run(bool clean) {
            var files=Selected();
            if(busy || (clean && (uninstalling || !changes || files.Count==0))) return;
            if(clean && !Confirm("¿Borrar definitivamente "+files.Count+" archivos ("+Cleaner.Format(files.Sum(f=>f.Length))+")?\n\n"+String.Join(", ",files.Select(f=>f.Group).Distinct())+"\n\nNo pasan por la Papelera. Cerrá los navegadores antes de continuar.")) return;
            busy=true;
            cancel=new CancellationTokenSource();
            var token=cancel.Token;
            SetBusy(true);
            Label("Status").Text=clean ? "Limpiando y verificando…" : "Analizando archivos locales…";
            string result="";
            try {
                if(clean) {
                    int deleted=await Task.Run(()=>Cleaner.Clean(files,token));
                    result=deleted+" eliminados, "+(files.Count-deleted)+" omitidos. ";
                }
                token.ThrowIfCancellationRequested();
                var next=await Task.Run(()=>Cleaner.Analyze(token));
                token.ThrowIfCancellationRequested();
                scan=next;
                Draw(true);
                Label("Status").Text=result+scan.Files.Count+" disponibles ("+Cleaner.Format(scan.Files.Sum(f=>f.Length))+"). "+scan.Skipped+" rutas omitidas. Cerrá los navegadores para limpiar sus cachés.";
            } catch(OperationCanceledException) {
                Reset(result+"Operación cancelada. Volvé a analizar antes de limpiar.");
            } catch(Exception ex) {
                Reset(result+"No se pudo completar la operación. Volvé a analizar.");
                if (!closeAfter) Error(ex);
            } finally {
                busy=false;
                cancel.Dispose();
                cancel=null;
                SetBusy(false);
                if (closeAfter) window.Close();
            }
        }
        void Reset(string message) {
            scan=new Scan();
            Draw(true);
            Label("Estimate").Text="Volvé a analizar para calcularlo.";
            Label("Status").Text=message;
            Label("Total").Text="—";
        }
        void SetBusy(bool value) {
            Btn("Access").IsEnabled=!value && !uninstalling;
            foreach(var name in new[]{"Home","Privacy","Programs","Overview","ProcessNav","BootNav","Analyze"}) Btn(name).IsEnabled=!value;
            Find<StackPanel>("Rows").IsEnabled=!value;
            Btn("Cancel").Visibility=value ? Visibility.Visible : Visibility.Collapsed;
            Btn("Cancel").IsEnabled=value;
            Btn("Delete").Visibility=value ? Visibility.Collapsed : Visibility.Visible;
            Btn("Review").Visibility=value ? Visibility.Collapsed : Visibility.Visible;
            Find<ProgressBar>("Progress").Visibility=value ? Visibility.Visible : Visibility.Hidden;
        }

        // Exercise WPF in memory. No installer, clipboard, real profile scan or deletion.
        void Smoke() {

            window.UpdateLayout();
            if (!timer.IsEnabled || !Find<UIElement>("Dashboard").IsVisible) throw new Exception("dashboard");
            Btn("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(timer.IsEnabled) throw new Exception("pause");
            Btn("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!timer.IsEnabled) throw new Exception("resume");
            Preview();
            Page(0);
            if(timer.IsEnabled || !Btn("Analyze").IsVisible) throw new Exception("leave dashboard");
            if (checks.Count!=5 || Btn("Delete").IsEnabled) throw new Exception("initial state");
            scan.Files.Add(new Entry { Group=Cleaner.Groups[0],Length=1024 });
            scan.Files.Add(new Entry { Group=Cleaner.Groups[1],Length=2048 });
            Draw(true);
            checks[0].IsChecked=true;
            if (Selected().Count!=1 || !Btn("Review").IsEnabled || Label("Total").Text!=Cleaner.Format(1024)) throw new Exception("selection");
            checks[1].IsChecked=true;
            if(changes || Btn("Delete").IsEnabled || !Btn("Review").IsEnabled) throw new Exception("read-only startup");
            AccessMode(true);
            if (Selected().Count!=2 || !Btn("Delete").IsEnabled) throw new Exception("multiple selection");
            AccessMode(false);
            if(Btn("Delete").IsEnabled) throw new Exception("relock delete");
            SetBusy(true);
            if (Btn("Analyze").IsEnabled || !Btn("Cancel").IsVisible) throw new Exception("busy");
            SetBusy(false);
            Reset("test");
            if (Btn("Delete").IsEnabled || Btn("Review").IsEnabled || Selected().Count!=0) throw new Exception("reset");
            Page(1);
            if (!Find<UIElement>("Options").IsVisible) throw new Exception("privacy");
            if(Find<StackPanel>("Settings").Children.Count<14) throw new Exception("privacy panels");
            Page(4);
            Btn("Freeze").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(taskClock.IsEnabled) throw new Exception("task pause");
            snapshot=new List<TaskRow> {new TaskRow { Id=456,Name="Demo",Scope="Solo lectura",Bytes=1024 },new TaskRow {Id=101,Name="Segundo",Bytes=42}};
            Find<TextBox>("TaskSearch").Text="456";
            if(GridBy("Tasks").Items.Count!=1) throw new Exception("PID search");
            GridBy("Tasks").SelectedIndex=0;
            if(Btn("KillTask").IsEnabled || Btn("CloseTask").IsEnabled) throw new Exception("protected action");
            var tasks=GridBy("Tasks");
            var demo=new TaskRow { Id=456,Name="Demo",Born=100,FilePath="Demo.exe",Allowed=true };
            snapshot=new List<TaskRow>{demo};
            DisplayTasks();
            tasks.SelectedItem=demo;
            if(Btn("CloseTask").IsEnabled) throw new Exception("locked task");
            AccessMode(true);
            for(int tick=1;tick<=20;tick++) {
                snapshot=new List<TaskRow>{new TaskRow { Id=456,Name="Demo",Born=100,FilePath="Demo.exe",Allowed=true,Bytes=tick }};
                DisplayTasks();
                window.UpdateLayout();
                if(tasks.SelectedItem!=demo || demo.Bytes!=tick || !Btn("CloseTask").IsEnabled || !Btn("KillTask").IsEnabled)
                    throw new Exception("lost selection during refresh");
            }
            snapshot[0].Allowed=false;
            DisplayTasks();
            if(Btn("KillTask").IsEnabled || Btn("CloseTask").IsEnabled) throw new Exception("permission change");
            snapshot[0].Born++;
            DisplayTasks();
            if(tasks.SelectedItem!=null) throw new Exception("recycled PID selected");
            tasks.SelectedIndex=0;
            Find<TextBox>("TaskSearch").Text="absent";
            if(tasks.SelectedItem!=null) throw new Exception("hidden selection");
            Find<TextBox>("TaskSearch").Text="";
            AccessMode(false);
            Console.WriteLine("PASS QA-08 selection across 20 refreshes, lock, rights, PID reuse and filter");
            Page(5);
            bootId++;
            GridBy("BootList").ItemsSource=new[]{new BootRow{Name="Registro"},new BootRow{Name="Atajo",Link="Demo.lnk"}};
            GridBy("BootList").SelectedIndex=0;
            if(Btn("ToggleBoot").IsEnabled) throw new Exception("read-only boot item");
            GridBy("BootList").SelectedIndex=1;
            if(Btn("ToggleBoot").IsEnabled) throw new Exception("startup locked");
            AccessMode(true);
            if(!Btn("ToggleBoot").IsEnabled) throw new Exception("shortcut action");
            Page(2);
            generation++;
            programs.Add(new ProgramInfo {Name="Prueba",Kind="MSI"});
            programs.Add(new ProgramInfo {Name="Otro"});
            Find<TextBox>("Filter").Text="PRUE";
            if (List.Items.Count!=1) throw new Exception("filter");
            List.SelectedIndex=0;
            if(!Btn("Uninstall").IsEnabled) throw new Exception("uninstall");
            AccessMode(false);
            if(Btn("Uninstall").IsEnabled || Btn("ToggleBoot").IsEnabled) throw new Exception("relock changes");
            Console.WriteLine("PASS default read-only, unlock and relock");
            List.SelectedIndex=-1;
            if(Btn("Uninstall").IsEnabled) throw new Exception("deselect");
            Find<TextBox>("Filter").Text="";
            List.SelectAll();
            if(List.SelectedItems.Count!=2) throw new Exception("batch selection");
            Find<ComboBox>("TypeFilter").SelectedIndex=2;
            if(List.Items.Count!=1 || List.SelectedItems.Count!=1) throw new Exception("filter selection");
            Console.WriteLine("PASS WPF navigation, filters, protection and selection");
            window.Close();
        }
    }

}
