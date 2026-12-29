using System;
using System.Windows;
using System.Windows.Controls;

namespace Brisa {
    partial class App {
        readonly Preference[] preferences=Preference.Defaults();
        void ShowPrivacy() {
            var rows=Find<StackPanel>("Settings");
            rows.Children.Clear();
            var top=new DockPanel { Margin=new Thickness(0,0,0,14) };
            var refresh=new Button { Content="Actualizar", VerticalAlignment=VerticalAlignment.Center };
            refresh.Click+=delegate { ShowPrivacy(); };
            DockPanel.SetDock(refresh,Dock.Right);
            top.Children.Add(refresh);
            top.Children.Add(new TextBlock { Text="Podés restaurar los cambios durante esta sesión. «Sin verificar» indica que Brisa no pudo leer un valor local. Revisalo en Windows.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,18,0),VerticalAlignment=VerticalAlignment.Center });
            rows.Children.Add(top);
            var info=new StackPanel();
            info.Children.Add(new TextBlock { Text="Qué hace Brisa en este equipo",Style=(Style)window.Resources["Heading"] });
            info.Children.Add(new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0),
                Text="Consulta archivos, procesos, programas e inicio. Sin cuenta, anuncios ni telemetría propia. Windows y los desinstaladores pueden usar la red." });
            info.Children.Add(new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0),
                Text=(changes ? "Cambios habilitados. " : "Solo lectura. ")+"Al habilitar y confirmar podés cambiar preferencias del usuario, mover accesos de inicio, cerrar procesos, desinstalar o borrar sin Papelera. Bloquear no deshace cambios." });
            rows.Children.Add(new Border { Style=(Style)window.Resources["Card"],Child=info });
            foreach(var pref in preferences) {
                string state;
                int? value=pref.Read(out state);
                var stack=new StackPanel();
                var header=new DockPanel();
                var badge=new TextBlock { Text=state,Foreground=ColorOf(value==0 ? "#11655E":"#485E71"),VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold };
                DockPanel.SetDock(badge,Dock.Right);
                header.Children.Add(badge);
                header.Children.Add(new TextBlock { Text=pref.Title,Style=(Style)window.Resources["Heading"],TextWrapping=TextWrapping.Wrap });
                stack.Children.Add(header);
                stack.Children.Add(new TextBlock { Text=pref.Description,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,12) });
                var actions=new WrapPanel();
                if(value.HasValue) {
                    bool restore=pref.Original.HasValue && pref.Original!=value;
                    int target=restore ? pref.Original.Value : 1-value.Value;
                    var change=new Button { IsEnabled=changes,Content=restore ? "Restaurar valor inicial" : target==1 ? "Activar" : "Desactivar", Margin=new Thickness(0,0,10,0) };
                    change.Click+=delegate {
                        if(!changes || !Confirm("¿"+(target==1 ? "Activar" : "Desactivar")+" «"+pref.Title+"»?\n\n"+pref.Description+"\n\nSolo cambia tu usuario. Puede requerir volver a iniciar sesión.")) return;
                        try { pref.Apply(value.Value,target); } catch(Exception ex) { Error(ex); }
                        ShowPrivacy();
                    };
                    actions.Children.Add(change);
                }
                var open=new Button { Content="Revisar en Windows",Background=ColorOf("#DFE9EF") };
                open.Click+=delegate { Open(pref.Page); };
                actions.Children.Add(open);
                stack.Children.Add(actions);
                rows.Children.Add(new Border { Style=(Style)window.Resources["Card"],Child=stack });
            }
            Card("Diagnóstico y errores","Revisá el envío opcional y la eliminación de datos de diagnóstico. Windows conserva la recopilación obligatoria.","Diagnósticos y comentarios","privacy-feedback");
            Card("Historial de actividad","Las opciones para guardar o borrar el historial dependen de tu versión de Windows.","Revisar historial","privacy-activityhistory");
            Card("Ubicación","Desactivar el permiso puede afectar mapas y otras aplicaciones.","Administrar ubicación","privacy-location");
            Card("Cámara","Revisá el acceso antes de cambiar los permisos de videollamadas.","Administrar cámara","privacy-webcam");
            Card("Micrófono","Comprobá qué aplicaciones tienen permiso para grabar audio.","Administrar micrófono","privacy-microphone");
            Card("Voz","El reconocimiento en línea puede usar servicios externos. Revisá la configuración del dictado.","Revisar voz","privacy-speech");
            Card("Recall","En equipos compatibles, buscá Recall e instantáneas en Privacidad y seguridad para revisar o eliminar capturas.","Abrir privacidad","privacy");
            Card("Copilot","Revisá si Copilot figura entre las aplicaciones instaladas. Su disponibilidad depende de la edición y las directivas.","Ver aplicaciones","appsfeatures");
            Card("Espacio del sistema","Revisá Descargas y Papelera antes de confirmar una limpieza desde Windows.","Abrir almacenamiento","storagesense");
        }
    }
}
