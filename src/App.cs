using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Brisa {
    class App {
        Window window;
        Scan scan = new Scan();
        List<CheckBox> checks = new List<CheckBox>();
        List<ProgramInfo> programs = new List<ProgramInfo>();
        bool busy;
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
            if (!Environment.GetCommandLineArgs().Contains("--test-ui")) app.Run(ui.window);
        }
        void Setup() {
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
            window.Closing += (s,e) => { if (busy) e.Cancel=true; };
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
            Page(0);
            Draw(false);
        }
        void Page(int index) {
            string[] pages={"Main","Options","Apps"}, buttons={"Home","Privacy","Programs"};
            for(int i=0;i<3;i++) {
                Find<UIElement>(pages[i]).Visibility=i==index ? Visibility.Visible : Visibility.Collapsed;
                Btn(buttons[i]).Background=i==index ? ColorOf("#295063") : Brushes.Transparent;
            }
            Label("TitleText").Text=new[]{"Limpieza","Privacidad y sistema","Aplicaciones"}[index];
            if(index==2) {
                programs=ProgramInfo.Read();
                Filter();
            }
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
            var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            Label("Disk").Text=drive.Name+"    "+Cleaner.Format(drive.AvailableFreeSpace)+" libres de "+Cleaner.Format(drive.TotalSize);
            if(done) Update();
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
            window.IsEnabled=false;
            Find<ProgressBar>("Progress").Visibility=Visibility.Visible;
            Label("Status").Text=clean ? "Limpiando y verificando…" : "Analizando archivos locales…";
            string result="";
            try {
                if(clean) {
                    int deleted=await Task.Run(()=>Cleaner.Clean(files));
                    result=deleted+" eliminados, "+(files.Count-deleted)+" omitidos. ";
                }
                scan=await Task.Run(()=>Cleaner.Analyze());
                Draw(true);
                Label("Status").Text=result+scan.Files.Count+" disponibles ("+Cleaner.Format(scan.Files.Sum(f=>f.Length))+"). "+scan.Skipped+" rutas omitidas. Cerrá los navegadores para limpiar sus cachés.";
            } catch(Exception ex) {
                Label("Status").Text=result+"No se pudo completar la operación. Volvé a analizar.";
                Btn("Review").IsEnabled=Btn("Delete").IsEnabled=false;
                Find<StackPanel>("Rows").Children.Clear();
                Label("Total").Text="—";
                Error(ex);
            } finally {
                Find<ProgressBar>("Progress").Visibility=Visibility.Hidden;
                window.IsEnabled=true;
                busy=false;
            }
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
