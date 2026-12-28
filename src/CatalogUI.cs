using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Threading.Tasks;

namespace Brisa {
    partial class App {
        readonly Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> reviewed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool uninstalling;
        string packages="Consultando paquetes…";
        ImageSource FileIcon(string file) {
            if(file==null) return null;
            lock(icons) {
                ImageSource cached;
                if(icons.TryGetValue(file,out cached)) return cached;
                if(icons.Count>=400) return null;
                try {
                    using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(file)) {
                        if(ico!=null) {
                            cached=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,
                                System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(20,20));
                            cached.Freeze();
                        }
                    }
                } catch(Exception) {cached=null;}
                icons[file]=cached;
                return cached;
            }
        }
        static void IconColumn(DataGrid grid) {
            var icon=new FrameworkElementFactory(typeof(Image));
            icon.SetValue(FrameworkElement.WidthProperty,20.0);
            icon.SetValue(FrameworkElement.HeightProperty,20.0);
            icon.SetBinding(Image.SourceProperty,new Binding("Icon"));
            grid.Columns.Add(new DataGridTemplateColumn { Width=34,CanUserSort=false,CellTemplate=new DataTemplate { VisualTree=icon } });
        }
        void InitApps() {
            IconColumn(List);
            Column(List,"Aplicación","Name",-2.4);
            List.Columns[1].MinWidth=156;
            Column(List,"Tamaño","Size",111,"Bytes");
            Column(List,"Editor","Vendor",-1.6);
            List.Columns[3].MinWidth=124;
            Column(List,"Versión","Version",110);
            Column(List,"Tipo","Kind",99);
            Column(List,"Instalada","Date",116);
            Btn("All").Click+=delegate { Open("appsfeatures"); };
            Btn("RefreshApps").Click+=delegate { RefreshPrograms(++generation); };
            Btn("Leftovers").Click+=delegate { ReviewFolders(); };
            Find<TextBox>("Filter").TextChanged+=delegate { Filter(); };
            Find<ComboBox>("TypeFilter").SelectionChanged+=delegate { Filter(); };
            List.SelectionChanged+=delegate {
                int n=List.SelectedItems.Count;
                Btn("Uninstall").IsEnabled=n!=0 && !uninstalling;
                Btn("Uninstall").Content=n>1 ? "Revisar "+n+" aplicaciones" : "Desinstalar";
            };
            Btn("Uninstall").Click+=async delegate { await UninstallQueue(); };
        }
        async void RefreshPrograms(int id) {
            programs.Clear();
            List.ItemsSource=null;
            packages="Leyendo programas…";
            Label("Inventory").Text=packages;
            try {
                var result=await Task.Run(()=> {
                    var classic=ProgramInfo.Read();
                    foreach(var p in classic) p.Icon=FileIcon(p.IconFile);
                    return classic;
                });
                if(id!=generation || closed) return;
                programs=result;
                packages="Buscando aplicaciones empaquetadas…";
                Filter();
                try {
                    var extra=await Task.Run(()=>ProgramInfo.Packaged());
                    if(id!=generation || closed) return;
                    programs.AddRange(extra);
                    packages=extra.Count==0 ? "Sin paquetes visibles. Consultá Windows para la lista completa." : "Incluye paquetes visibles en Inicio.";
                } catch(Exception) {
                    if(id!=generation || closed) return;
                    packages="No se pudieron leer los paquetes. Consultá Windows.";
                }
                if(!uninstalling) Filter();
            } catch(Exception ex) {
                if(id==generation && !closed) Label("Inventory").Text="No se pudo leer el inventario. "+ex.Message;
            }
        }
        void Filter() {
            var selected=List.SelectedItems.Cast<ProgramInfo>().ToList();
            var query=Find<TextBox>("Filter").Text.Trim();
            var combo=Find<ComboBox>("TypeFilter");
            string kind=combo.SelectedIndex<=0 ? null : (string)((ComboBoxItem)combo.SelectedItem).Content;
            var rows=programs.Where(p=>p.Match(query) && (kind==null || p.Kind==kind)).OrderBy(p=>p.Name).ToList();
            List.ItemsSource=rows;
            foreach(var p in selected.Where(rows.Contains)) List.SelectedItems.Add(p);
            Label("Inventory").Text=rows.Count+" aplicaciones · Buscá nombre o editor. Tamaños estimados. "+packages;
        }
        async Task UninstallQueue() {
            if(uninstalling) return;
            var queue=List.SelectedItems.Cast<ProgramInfo>().ToList();
            if(queue.Count==0) return;
            uninstalling=true;
            Btn("Leftovers").IsEnabled=false;
            Btn("Uninstall").IsEnabled=false;
            Btn("RefreshApps").IsEnabled=false;
            int ok=0,manual=0,failed=0,index=0;
            try {
                foreach(var p in queue) {
                    if(closed) return;
                    var choice=MessageBox.Show(window,p.Name+"   ·   "+p.Vendor+"   ·   "+p.Version+
                        (p.Code==null ? "\n\n¿Copiar el nombre al portapapeles y abrir Aplicaciones instaladas? Buscá y verificá la aplicación en Windows." :
                        "\n\n¿Iniciar Windows Installer? Comprobá el producto antes de confirmar. Podés perder datos de la aplicación.")+
                        "\n\nElegí «No» para omitirla o «Cancelar» para detener la cola.",
                        "Brisa   ·   "+(++index)+" de "+queue.Count,MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel);
                    if(choice==MessageBoxResult.Cancel) break;
                    if(choice!=MessageBoxResult.Yes) continue;
                    try {
                        if(p.Code!=null) {
                            if(ProgramInfo.Product(p.Code,true,true)!=p.Code) throw new InvalidOperationException("Identificador MSI inválido.");
                            using(var child=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),
                                    "/x "+p.Code+" /norestart") {UseShellExecute=false})) {
                                Label("AppNote").Text="Esperando a Windows Installer…";
                                await Task.Run(()=>child.WaitForExit());
                                if(closed) return;
                                if(child.ExitCode==0 || child.ExitCode==3010) { ok++; reviewed.Add(p.Name); }
                                else { failed++; MessageBox.Show(window,"Instalación cancelada o con error. Código "+child.ExitCode+".","Brisa"); }
                                if(child.ExitCode==3010) MessageBox.Show(window,"Windows indica que hace falta reiniciar para finalizar.","Brisa");
                            }
                        } else {
                            Clipboard.SetText(p.Name);
                            Process.Start(new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true});
                            manual++;
                            reviewed.Add(p.Name);
                            if(index<queue.Count && !Confirm("Terminá la gestión de "+p.Name+" en Windows. ¿Continuar con la siguiente?")) break;
                        }
                    } catch(Exception ex) { failed++; Error(ex); }
                }
            } finally {
                uninstalling=false;
                if(!closed) {
                    Btn("RefreshApps").IsEnabled=true;
                    Btn("Leftovers").IsEnabled=true;
                    Label("AppNote").Text=ok+" MSI completados · "+manual+" derivados a Windows sin verificar · "+failed+" cancelados o con error.";
                    RefreshPrograms(++generation);
                }
            }
        }
        void ReviewFolders() {
            if(packages.Contains("…")) {
                MessageBox.Show(window,"Esperá a que termine de cargar la lista de aplicaciones.","Brisa");
                return;
            }
            var matches=new List<string>();
            foreach(var name in reviewed) {
                if(programs.Any(p=>String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))) continue;
                foreach(var folder in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData}) {
                    var path=ProgramInfo.PossibleFolder(Environment.GetFolderPath(folder),name);
                    if(path!=null) matches.Add(path);
                }
            }
            string title="Restos posibles · Brisa";
            if(matches.Count==0) {
                MessageBox.Show(window,"No hay coincidencias. Actualizá el inventario después de desinstalar. Solo se revisan nombres exactos en AppData de aplicaciones gestionadas en esta sesión.",title);
                return;
            }
            new Window { Title=title,Owner=window,Width=660,Height=360,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=new TextBox { IsReadOnly=true,Padding=new Thickness(16),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                  TextWrapping=TextWrapping.Wrap,Text="Solo lectura. Estas carpetas pueden contener documentos, preferencias o datos compartidos. Una coincidencia no confirma que se puedan borrar.\n\n"+String.Join("\n\n",matches) } }.ShowDialog();
        }
    }
}
