using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class AnalysisTests {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateHardLink(string name,string source,IntPtr reserved);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle handle,uint code,IntPtr input,uint inputSize,IntPtr output,uint outputSize,out uint returned,IntPtr overlapped);
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("Failed: "+name);
        Console.WriteLine("PASS "+name);
    }

    internal static void Run(string root){
        string source=Path.Combine(root,"sample.bin");
        string link=Path.Combine(root,"node_modules","copy.BIN");
        string sparse=Path.Combine(root,"empty.dat");
        try{
            File.WriteAllBytes(source,new byte[8192]);
            var first=Analysis.Run(root,CancellationToken.None,null);
            Check(first.Total.Logical==8194&&first.Total.Unknown==0&&first.Total.Allocated>=8192,"metadata allocation");
            Check(CreateHardLink(link,source,IntPtr.Zero),"create hard link fixture");
            long count=0;
            var second=Analysis.Run(root,CancellationToken.None,n=>count=n);
            Check(count>0&&second.Total.Files==3&&second.Total.Logical==16386,"progress and logical bytes per path");
            Check(second.Total.Allocated==first.Total.Allocated&&second.Total.Unknown==0&&second.Repeated==1&&second.Total.Shared==2,"one disk allocation across hard links");
            Check(second.Children.Values.Sum(x=>x.Allocated)==second.Total.Allocated&&second.Types.Values.Sum(x=>x.Logical)==second.Total.Logical,"independent breakdown totals");
            Check(second.Types[".bin"].Files==2&&second.Largest.Max.Logical==8192,"extension grouping and largest file");
            using(var f=File.Create(sparse)){
                uint returned;
                Check(DeviceIoControl(f.SafeFileHandle,0x900c4,IntPtr.Zero,0,IntPtr.Zero,0,out returned,IntPtr.Zero),"create sparse fixture");
                f.SetLength((1L<<32)+7);
            }
            var third=Analysis.Run(root,CancellationToken.None,null);
            Check(third.Total.Logical==second.Total.Logical+(1L<<32)+7&&third.Total.Allocated==second.Total.Allocated&&third.Total.Unknown==0,"sparse allocation and sizes over 4 GiB");
            using(var cancel=new CancellationTokenSource()){
                bool stopped=false;
                try{Analysis.Run(root,cancel.Token,n=>cancel.Cancel());}catch(OperationCanceledException){stopped=true;}
                Check(stopped,"cancel while reading");
            }
            Check(Inspector.Quote("=1+2").StartsWith("\"'")&&Inspector.Quote("a\"b")=="\"a\"\"b\"","CSV escaping");
            Check(Analysis.Format(1)=="1 B"&&Analysis.Format(-8192).EndsWith("KiB"),"small and negative sizes");
        }finally{
            File.Delete(link); File.Delete(source); File.Delete(sparse);
        }
    }
}
