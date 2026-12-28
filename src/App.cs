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
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]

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
        ListBox List { get { return Find<ListBox>("List"); } }
        static Brush ColorOf(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        [STAThread]
        public static void Main() {
            var app = new Application();
            var ui = new App();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                ui.window = (Window)System.Windows.Markup.XamlReader.Load(stream);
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
        void Setup() {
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
            Card("Diagnóstico opcional","En Diagnósticos y comentarios, desactivá el envío de datos opcionales. Windows sigue recopilando los datos requeridos.","Revisar diagnóstico","privacy-feedback");
            Card("Datos de diagnóstico guardados","Buscá «Eliminar datos de diagnóstico» y confirmá en Windows. Esta acción no cambia la recopilación futura.","Gestionar datos","privacy-feedback");
            Card("Publicidad y recomendaciones","Revisá el identificador de publicidad y las recomendaciones personalizadas. Las opciones disponibles dependen de la versión de Windows.","Revisar preferencias","privacy-general");
            Card("Archivos temporales del sistema","Windows permite revisar más categorías. Verificá Descargas y la Papelera antes de confirmar.","Abrir almacenamiento","storagesense");
            Btn("All").Click += delegate { Open("appsfeatures"); };
            Find<TextBox>("Filter").TextChanged += delegate { Filter(); };
            List.SelectionChanged += delegate {
                var p=List.SelectedItem as ProgramInfo;
                Btn("Uninstall").IsEnabled=p!=null;
                Btn("Uninstall").Content=p!=null && p.Code!=null ? "Desinstalar con Windows Installer" : "Copiar nombre y abrir Windows";
            };
            Btn("Uninstall").Click += delegate {
                var p=List.SelectedItem as ProgramInfo;
                if (p==null) return;
                try {
                    if (p.Code!=null) {
                        if (!Confirm("¿Abrir el desinstalador de "+p.Name+"?\n\nVerificá el producto en Windows Installer antes de continuar.")) return;
                        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x "+p.Code) { UseShellExecute=false });
                    } else { Clipboard.SetText(p.Name); Open("appsfeatures"); }
                } catch (Exception ex) { Error(ex); }
            };
            InitActivity();
            InitDashboard();
            Draw(false);
            window.Loaded+=delegate { Page(3); };
        }
        void Page(int index) {
            string[] pages={"Main","Options","Apps","Dashboard","TaskPage","BootPage"}, buttons={"Home","Privacy","Programs","Overview","ProcessNav","BootNav"};
            for(int i=0;i<pages.Length;i++) {
                Find<UIElement>(pages[i]).Visibility=i==index ? Visibility.Visible : Visibility.Collapsed;
                Btn(buttons[i]).Background=i==index ? ColorOf("#295063") : Brushes.Transparent;
            }
            Label("TitleText").Text=new[]{"Limpieza","Privacidad y sistema","Aplicaciones","Resumen","Procesos","Arranque"}[index];
            ActivityPage(index);
            onDashboard=index==3;
            SyncTimer();
            if(index==2) {
                RefreshPrograms(++generation);
            }
        }
        async void RefreshPrograms(int id) {
            programs.Clear();
            List.ItemsSource=null;
            try {
                var result=await Task.Run(()=>ProgramInfo.Read());
                if (id!=generation) return;
                programs=result;
                Filter();
            } catch(Exception ex) { if (id==generation && window.IsVisible) Error(ex); }
        }
        void Filter() {
            var query=Find<TextBox>("Filter").Text.Trim();
            List.ItemsSource=programs.Where(p=>p.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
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
            Btn("Review").IsEnabled=Btn("Delete").IsEnabled=files.Count>0;
        }
        bool Confirm(string message) {
            return MessageBox.Show(window,message,"Brisa",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        void Error(Exception ex) { MessageBox.Show(window,ex.Message,"Brisa",MessageBoxButton.OK,MessageBoxImage.Error); }
        async Task Run(bool clean) {
            var files=Selected();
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
            if (Selected().Count!=2 || !Btn("Delete").IsEnabled) throw new Exception("multiple selection");
            SetBusy(true);
            if (Btn("Analyze").IsEnabled || !Btn("Cancel").IsVisible) throw new Exception("busy");
            SetBusy(false);
            Reset("test");
            if (Btn("Delete").IsEnabled || Btn("Review").IsEnabled || Selected().Count!=0) throw new Exception("reset");
            Page(1);
            if (!Find<UIElement>("Options").IsVisible) throw new Exception("privacy");
            programs.Add(new ProgramInfo {Name="Prueba"});
            programs.Add(new ProgramInfo {Name="Otro"});
            Find<TextBox>("Filter").Text="PRUE";
            if (List.Items.Count!=1) throw new Exception("filter");
            List.SelectedIndex=0;
            if(!Btn("Uninstall").IsEnabled) throw new Exception("uninstall");
            List.SelectedIndex=-1;
            if(Btn("Uninstall").IsEnabled) throw new Exception("deselect");
            window.Close();
        }
    }

    class ProgramInfo {
        public string Name, Code;
        public override string ToString() { return Name; }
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
                                    Guid guid;
                                    string code=hive==RegistryHive.LocalMachine && Equals(item.GetValue("WindowsInstaller"),1) &&
                                        Guid.TryParseExact(id,"B",out guid) ? guid.ToString("B") : null;
                                    entries.Add(new ProgramInfo { Name=name,Code=code });
                                }
                            } catch(UnauthorizedAccessException) {} catch(IOException) {} catch(System.Security.SecurityException) {}
                        }
                    }
                } catch(UnauthorizedAccessException) {} catch(IOException) {} catch(System.Security.SecurityException) {}
            }
            return entries.GroupBy(p=>new{p.Name,p.Code}).Select(g=>g.First()).OrderBy(p=>p.Name).ToList();
        }
    }
}
