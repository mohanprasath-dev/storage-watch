using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;
using Microsoft.Win32.SafeHandles;
using System.Threading;

internal sealed class Analysis
{
    [StructLayout(LayoutKind.Sequential)]
    struct Standard { public long Allocation, End; public uint Links; public byte Pending, Directory; }
    [StructLayout(LayoutKind.Sequential)]
    struct Identity { public ulong Volume, Low, High; }
    [StructLayout(LayoutKind.Sequential)]
    struct Compression { public long Bytes, Flags; }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll", EntryPoint="GetFileInformationByHandleEx")]
    static extern bool ReadStandard(SafeFileHandle handle,int kind,out Standard data,int size);
    [DllImport("kernel32.dll", EntryPoint="GetFileInformationByHandleEx")]
    static extern bool ReadIdentity(SafeFileHandle handle,int kind,out Identity data,int size);
    [DllImport("kernel32.dll", EntryPoint="GetFileInformationByHandleEx")]
    static extern bool ReadCompression(SafeFileHandle handle,int kind,out Compression data,int size);

    internal class Bucket
    {
        public string Name;
        public long Files, Logical, Allocated, Shared, Unknown;
        public long CloudPlaceholders, CompressedFiles, SparseFiles;
        public long LastWriteTicks;
        internal void Add(long bytes,long disk,bool shared)
        {
            Add(bytes,disk,shared,false,false,false);
        }
        internal void Add(long bytes,long disk,bool shared,bool cloud,bool compressed,bool sparse)
        {
            Files++;
            Logical+=bytes;
            if(disk<0) Unknown++;
            else Allocated+=disk;
            if(shared) Shared++;
            if(cloud) CloudPlaceholders++;
            if(compressed) CompressedFiles++;
            if(sparse) SparseFiles++;
        }
    }
    readonly HashSet<Identity> seen=new HashSet<Identity>();
    readonly int maxLargest;
    const int MaxRecent=50;
    internal readonly Dictionary<string,Bucket> Children=new Dictionary<string,Bucket>(StringComparer.Ordinal);
    internal readonly Dictionary<string,Bucket> Types=new Dictionary<string,Bucket>(StringComparer.OrdinalIgnoreCase);
    internal readonly Bucket Total=new Bucket();
    internal readonly SortedSet<Bucket> Largest=new SortedSet<Bucket>(Comparer<Bucket>.Create((a,b)=>{
        int size=a.Logical.CompareTo(b.Logical);
        return size==0?StringComparer.Ordinal.Compare(a.Name,b.Name):size;
    }));
    public readonly SortedSet<Bucket> Recent=new SortedSet<Bucket>(Comparer<Bucket>.Create((a,b)=>{
        int ticks=a.LastWriteTicks.CompareTo(b.LastWriteTicks);
        return ticks==0?StringComparer.Ordinal.Compare(a.Name,b.Name):ticks;
    }));
    public bool FastMode;
    internal int Skipped,Repeated;
    public int ReparseSkipped,AccessDenied,CloudSkipped,CompressedCount,SparseCount;
    public long SharedAllocatedBytes;
    public long CloudLogicalBytes;
    internal readonly string Root;
    internal const string Direct="<files in this folder>";
    internal Analysis(string root):this(root,false,100){}
    internal Analysis(string root,bool fastMode,int maxLargest){
        Root=root.TrimEnd('\\');
        FastMode=fastMode;
        this.maxLargest=maxLargest>0?maxLargest:100;
    }
    static Bucket Group(Dictionary<string,Bucket> groups,string key){
        Bucket b;
        if(!groups.TryGetValue(key,out b)) groups.Add(key,b=new Bucket{Name=key});
        return b;
    }

    // Open metadata only. Share with writers and never follow a substituted final link.
    long Allocation(string path,uint attributes,out bool shared){
        shared=false;
        using(var handle=CreateFile(@"\\?\"+path,0x80,7,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
            Standard data;
            if(handle.IsInvalid||!ReadStandard(handle,1,out data,Marshal.SizeOf(typeof(Standard)))||data.Directory!=0)return -1;
            long bytes=data.Allocation;
            if((attributes & (512|2048))!=0){
                Compression c;
                if(!ReadCompression(handle,8,out c,Marshal.SizeOf(typeof(Compression))))return -1;
                bytes=c.Bytes;
            }
            if(data.Links>1){
                shared=true;
                Identity id;
                if(!ReadIdentity(handle,18,out id,Marshal.SizeOf(typeof(Identity))))return -1;
                if(!seen.Add(id)){Repeated++;return 0;}
                if(bytes>0) SharedAllocatedBytes+=bytes;
            }
            return bytes;
        }
    }

    internal void Visit(string path,long size,uint attr){
        Visit(path,size,attr,0);
    }

    internal void Visit(string path,long size,uint attr,long writeTicks){
        bool cloud=Policy.IsCloudPlaceholder(attr);
        bool compressed=(attr&0x800u)!=0;
        bool sparse=(attr&0x200u)!=0;
        bool shared=false;
        long disk;
        if(cloud){
            // Never open cloud placeholders, otherwise Windows may hydrate the file from disk/network.
            CloudSkipped++;
            CloudLogicalBytes+=size;
            disk=-1;
        }else if(FastMode){
            disk=-1;
        }else{
            disk=Allocation(path,attr,out shared);
        }
        if(compressed) CompressedCount++;
        if(sparse) SparseCount++;
        int slash=path.IndexOf('\\',Root.Length+1);
        string child=slash<0?Direct:path.Substring(0,slash);
        int dot=path.LastIndexOf('.');
        string ext=dot>path.LastIndexOf('\\')+1&&dot<path.Length-1?path.Substring(dot):"(no extension)";
        Total.Add(size,disk,shared,cloud,compressed,sparse);
        Group(Children,child).Add(size,disk,shared,cloud,compressed,sparse);
        Group(Types,ext).Add(size,disk,shared,cloud,compressed,sparse);
        if(Largest.Count<maxLargest||size>Largest.Min.Logical){
            var file=new Bucket{Name=path,LastWriteTicks=writeTicks};
            file.Add(size,disk,shared,cloud,compressed,sparse);
            Largest.Add(file);
            if(Largest.Count>maxLargest)Largest.Remove(Largest.Min);
        }
        if(writeTicks>0&&(Recent.Count<MaxRecent||writeTicks>Recent.Min.LastWriteTicks)){
            var recentFile=new Bucket{Name=path,LastWriteTicks=writeTicks};
            recentFile.Add(size,disk,shared,cloud,compressed,sparse);
            Recent.Add(recentFile);
            if(Recent.Count>MaxRecent)Recent.Remove(Recent.Min);
        }
    }

    internal static Analysis Run(string path,CancellationToken token,Action<long> progress){
        return Run(path,token,progress,false,100);
    }

    internal static Analysis Run(string path,CancellationToken token,Action<long> progress,bool fastMode,int maxLargest=100, Settings settings=null){
        var d=new DirectoryInfo(path);
        if(!d.Exists||!Policy.Drives().Contains(d.Root.FullName.TrimEnd('\\'),StringComparer.OrdinalIgnoreCase))
            throw new IOException("Choose an accessible local fixed drive or folder.");
        for(var p=d;p!=null;p=p.Parent)
            if((p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose the original folder instead of a link.");
        var report=new Analysis(d.FullName,fastMode,maxLargest);
        long last;
        if(settings!=null && settings.IsExcluded(report.Root)) throw new IOException("This folder is excluded in Settings.");
        var excluded=settings==null?null:new HashSet<string>(settings.ExcludedPaths,StringComparer.OrdinalIgnoreCase);
        Scan.walk(report.Root,0,false,out last,report,token,progress,excluded);
        token.ThrowIfCancellationRequested();
        return report;
    }

    internal static string Format(long value){
        string[] units={"B","KiB","MiB","GiB","TiB","PiB","EiB"};
        double n=value;int i=0;
        while(Math.Abs(n)>=1024 && i<units.Length-1){n/=1024;i++;}
        return n.ToString(i==0?"N0":"N2")+" "+units[i];
    }
}
