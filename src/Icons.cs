using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Brisa {
    partial class App {
        void NameColumn(DataGrid grid,string label,double weight) {
            grid.Columns.Add(new DataGridTemplateColumn {Header=label,SortMemberPath="Name",
                CanUserSort=true,MinWidth=175,Width=new DataGridLength(weight,DataGridLengthUnitType.Star),
                CellTemplate=(DataTemplate)window.Resources["AppName"]});
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint count);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr bitmap);
        [StructLayout(LayoutKind.Sequential)]
        struct IconSize { public int Width,Height; }
        [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ItemImage {
            [PreserveSig] int GetImage(IconSize size,uint flags,out IntPtr bitmap);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHCreateItemFromParsingName(string name,IntPtr context,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out ItemImage item);

        static ImageSource PackageImage(string id) {
            if(String.IsNullOrEmpty(id) || !System.Text.RegularExpressions.Regex.IsMatch(id,@"^[A-Za-z0-9_.-]+![A-Za-z0-9_.-]+$")) return null;
            var iid=typeof(ItemImage).GUID;
            ItemImage item=null;
            IntPtr bitmap=IntPtr.Zero;
            try {
                if(SHCreateItemFromParsingName(@"shell:AppsFolder\"+id,IntPtr.Zero,ref iid,out item)!=0 ||
                    item.GetImage(new IconSize{Width=32,Height=32},4,out bitmap)!=0 || bitmap==IntPtr.Zero) return null;
                var source=Imaging.CreateBitmapSourceFromHBitmap(bitmap,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            } finally {
                if(bitmap!=IntPtr.Zero) DeleteObject(bitmap);
                if(item!=null) Marshal.ReleaseComObject(item);
            }
        }
        static ImageSource NativeImage(string path,int index) {
            IntPtr h=IntPtr.Zero;
            try {
                if(ExtractIconEx(path,index,out h,IntPtr.Zero,1)!=1 || h==IntPtr.Zero) return null;
                var icon=Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                icon.Freeze();
                return icon;
            } finally { if(h!=IntPtr.Zero) DestroyIcon(h); }
        }
        ImageSource FileIcon(string file,int index=0,bool package=false) {
            if(String.IsNullOrEmpty(file)) return null;
            string key=(package ? "pkg:" : "file:")+file+","+index;
            ImageSource cached;
            lock(icons) if(icons.TryGetValue(key,out cached)) return cached;
            try {
                if(package) cached=PackageImage(file);
                else {
                    string path=ProgramInfo.SafeIcon(file);
                    if(path!=null) cached=NativeImage(path,index) ?? (index==0 ? null : NativeImage(path,0));
                }
            } catch(Exception) {cached=null;}
            lock(icons) {
                if(icons.Count>=512) icons.Clear();
                icons[key]=cached;
            }
            return cached;
        }
    }
}
