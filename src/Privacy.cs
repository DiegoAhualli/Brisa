using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace Brisa {
    internal sealed class Preference {
        internal readonly string Title,Description,Path,Key,Policy,PolicyKey,Page;
        internal int? Original;
        internal Preference(string title,string description,string path,string key,string policy,string policyKey,string page) {
            Title=title;Description=description;Path=path;Key=key;Policy=policy;PolicyKey=policyKey;Page=page;
        }
        internal static Preference[] Defaults() {
            return new[] {
                new Preference("Identificador de publicidad","Permite a las aplicaciones personalizar anuncios mediante un identificador de Windows.",
                    @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo","Enabled",
                    @"Software\Policies\Microsoft\Windows\AdvertisingInfo","DisabledByGroupPolicy","privacy-general"),
                new Preference("Experiencias personalizadas","Permite sugerencias y recomendaciones basadas en el diagnóstico. El nombre varía según Windows.",
                    @"Software\Microsoft\Windows\CurrentVersion\Privacy","TailoredExperiencesWithDiagnosticDataEnabled",
                    @"Software\Policies\Microsoft\Windows\CloudContent","DisableTailoredExperiencesWithDiagnosticData","privacy-feedback"),
                new Preference("Seguimiento de aplicaciones","Windows registra qué aplicaciones abrís para ordenar sugerencias de Inicio.",
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Start_TrackProgs",
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer","NoInstrumentation","privacy-general")
            };
        }
        internal static int? Binary(object value) {
            if(!(value is int)) return null;
            int n=(int)value;
            return n==0 || n==1 ? (int?)n : null;
        }
        bool PolicyPresent() {
            foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})
                using(var policy=hive.OpenSubKey(Policy)) if(policy!=null && policy.GetValue(PolicyKey)!=null) return true;
            return false;
        }
        internal int? Read(out string label) {
            try {
                if(PolicyPresent()) { label="Directiva detectada"; return null; }
                using(var k=Registry.CurrentUser.OpenSubKey(Path)) {
                    var value=k==null ? null : Binary(k.GetValue(Key));
                    label=!value.HasValue ? "Sin verificar" : value==1 ? "Activado" : "Desactivado";
                    return value;
                }
            } catch(Exception) { label="Sin acceso"; return null; }
        }
        internal void Apply(int expected,int target) {
            if(PolicyPresent() || Binary(target)==null || Binary(expected)==null) throw new IOException("Opción no disponible.");
            using(var k=Registry.CurrentUser.OpenSubKey(Path,RegistryKeyPermissionCheck.ReadWriteSubTree,
                System.Security.AccessControl.RegistryRights.QueryValues | System.Security.AccessControl.RegistryRights.SetValue)) {
                if(k==null || Binary(k.GetValue(Key))!=expected || k.GetValueKind(Key)!=RegistryValueKind.DWord)
                    throw new IOException("La preferencia cambió. Actualizá antes de continuar.");
                k.SetValue(Key,target,RegistryValueKind.DWord);
                if(!Original.HasValue) Original=expected;
                if(Binary(k.GetValue(Key))!=target) throw new IOException("Windows no confirmó el cambio.");
                if(target==Original) Original=null;
            }
        }
    }
}
