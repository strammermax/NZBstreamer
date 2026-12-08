using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using FuseDotNet;
using FuseDotNet.Extensions;
using Fsp;
using Fsp.Interop;
using FileInfo = Fsp.Interop.FileInfo;

namespace NZBstreamer.Plugins.PlexStreamer;

public static class PlexMount
{
    public static async Task DraaiAsync(PlexVirtueleMap map, string koppelpunt, TaskCompletionSource<bool> gemount, CancellationToken ct)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                await DraaiWindowsAsync(map, koppelpunt, gemount, ct);
                return;
            }
            if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("PlexStreamer ondersteunt alleen Linux en Windows.");
            await DraaiLinuxAsync(map, koppelpunt, gemount, ct);
        }
        catch (DllNotFoundException e) when (OperatingSystem.IsLinux())
        {
            var fout = new InvalidOperationException("FUSE 3 ontbreekt. Installeer fuse3 en controleer /dev/fuse en de mountrechten.", e);
            gemount.TrySetException(fout); throw fout;
        }
        catch (Exception e) { gemount.TrySetException(e); throw; }
    }

    [SupportedOSPlatform("linux")]
    private static async Task DraaiLinuxAsync(PlexVirtueleMap map, string koppelpunt, TaskCompletionSource<bool> gemount, CancellationToken ct)
    {
        Directory.CreateDirectory(koppelpunt);
        var args = new[] { "PlexStreamer", "-f", "-o", "ro,allow_other,fsname=PlexStreamer", koppelpunt };
        var taak = Task.Run(() => Fuse.Mount(new PlexFuseOperations(map, gemount), args));
        try { await taak.WaitAsync(ct); }
        finally
        {
            try { Fuse.TryUnmount(koppelpunt, out _); } catch { }
            try { await taak.WaitAsync(TimeSpan.FromSeconds(10)); } catch { }
        }
    }

    [SupportedOSPlatform("windows")]
    private static async Task DraaiWindowsAsync(PlexVirtueleMap map, string koppelpunt, TaskCompletionSource<bool> gemount, CancellationToken ct)
    {
        var root = Path.GetPathRoot(koppelpunt);
        if (root is null || root.Length != 3 || root[1] != ':') throw new InvalidOperationException("Kies voor Windows een koppelpunt als S:\\.");
        FileSystemHost host;
        try { host = new FileSystemHost(new PlexWindowsFileSystem(map, gemount)); }
        catch (DllNotFoundException e) { throw new InvalidOperationException("WinFsp is niet geïnstalleerd. Installeer WinFsp en start de plugin opnieuw.", e); }
        host.FileSystemName = "PlexStreamer";
        var status = host.Mount(koppelpunt, null, false, 0);
        if (status < 0) throw new IOException($"WinFsp koppelen mislukte (status {status}). Controleer of WinFsp is geïnstalleerd.");
        try { await Task.Delay(Timeout.Infinite, ct); }
        finally { host.Unmount(); host.Dispose(); }
    }
}

[SupportedOSPlatform("linux")]
internal sealed class PlexFuseOperations(PlexVirtueleMap map, TaskCompletionSource<bool> gemount) : IFuseOperations
{
    public PosixResult GetAttr(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> name, out FuseFileStat stat, ref FuseFileInfo info)
    {
        var path = FuseHelper.GetString(name).Trim('/');
        if (path.Length == 0) { stat = Stat(true, 0); return PosixResult.Success; }
        if (map.Bestand(path) is { } file) { stat = Stat(false, file.Grootte); return PosixResult.Success; }
        if (map.Kinderen(path).Count > 0) { stat = Stat(true, 0); return PosixResult.Success; }
        stat = default; return PosixResult.ENOENT;
    }

    public PosixResult ReadDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> name, out IEnumerable<FuseDirEntry> entries, ref FuseFileInfo info, long offset, FuseReadDirFlags flags)
    {
        var path = FuseHelper.GetString(name).Trim('/');
        if (path.Length > 0 && map.Bestand(path) is not null) { entries = []; return PosixResult.ENOTDIR; }
        var items = map.Kinderen(path);
        entries = items.Select((item, i) => new FuseDirEntry(item.Naam, i + 1, (FuseFillDirFlags)0, Stat(item.Map, item.Grootte))).ToArray();
        return PosixResult.Success;
    }

    public PosixResult Open(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> name, ref FuseFileInfo info)
    {
        var path = FuseHelper.GetString(name).Trim('/');
        if (map.Bestand(path) is null) return map.Kinderen(path).Count > 0 ? PosixResult.EISDIR : PosixResult.ENOENT;
        return PosixResult.Success;
    }

    public PosixResult Read(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> name, LTRData.Extensions.Native.Memory.NativeMemory<byte> buffer, long position, out int readLength, ref FuseFileInfo info)
    {
        try
        {
            var bytes = map.LeesAsync(FuseHelper.GetString(name), position, buffer.Length).GetAwaiter().GetResult();
            bytes.CopyTo(buffer.Span); readLength = bytes.Length; return PosixResult.Success;
        }
        catch (FileNotFoundException) { readLength = 0; return PosixResult.ENOENT; }
        catch { readLength = 0; return PosixResult.EIO; }
    }

    public PosixResult Access(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> name, PosixAccessMode mask)
    {
        if ((mask & PosixAccessMode.Write) != 0) return PosixResult.EROFS;
        var path = FuseHelper.GetString(name).Trim('/');
        return path.Length == 0 || map.Bestand(path) is not null || map.Kinderen(path).Count > 0 ? PosixResult.Success : PosixResult.ENOENT;
    }

    public void Init(ref FuseConnInfo info) => gemount.TrySetResult(true);
    public PosixResult OpenDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult StatFs(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, out FuseVfsStat stat) { stat = default; return PosixResult.Success; }
    public PosixResult FSyncDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, bool d, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult ReadLink(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, LTRData.Extensions.Native.Memory.NativeMemory<byte> t) => PosixResult.EINVAL;
    public PosixResult ReleaseDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult Link(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> a, LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> b) => PosixResult.EROFS;
    public PosixResult MkDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, PosixFileMode m) => PosixResult.EROFS;
    public PosixResult Release(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult RmDir(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n) => PosixResult.EROFS;
    public PosixResult FSync(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, bool d, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult Unlink(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n) => PosixResult.EROFS;
    public PosixResult Write(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> b, long p, out int l, ref FuseFileInfo i) { l = 0; return PosixResult.EROFS; }
    public PosixResult SymLink(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> a, LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> b) => PosixResult.EROFS;
    public PosixResult Flush(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, ref FuseFileInfo i) => PosixResult.Success;
    public PosixResult Rename(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> a, LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> b) => PosixResult.EROFS;
    public PosixResult Truncate(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, long s) => PosixResult.EROFS;
    public PosixResult UTime(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, TimeSpec a, TimeSpec m, ref FuseFileInfo i) => PosixResult.EROFS;
    public PosixResult Create(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, int m, ref FuseFileInfo i) => PosixResult.EROFS;
    public PosixResult IoCtl(LTRData.Extensions.Native.Memory.ReadOnlyNativeMemory<byte> n, int c, nint a, ref FuseFileInfo i, FuseIoctlFlags f, nint d) => PosixResult.ENOSYS;
    public PosixResult ChMod(LTRData.Extensions.Native.Memory.NativeMemory<byte> n, PosixFileMode m) => PosixResult.EROFS;
    public PosixResult ChOwn(LTRData.Extensions.Native.Memory.NativeMemory<byte> n, int u, int g) => PosixResult.EROFS;
    public PosixResult FAllocate(LTRData.Extensions.Native.Memory.NativeMemory<byte> n, FuseAllocateMode m, long o, long l, ref FuseFileInfo i) => PosixResult.EROFS;
    public void Dispose() { }

    private static FuseFileStat Stat(bool directory, long size) => new()
    {
        st_mode = directory ? PosixFileMode.Directory | PosixFileMode.OwnerReadExecute | PosixFileMode.GroupReadExecute | PosixFileMode.OthersReadExecute : PosixFileMode.Regular | PosixFileMode.OwnerRead | PosixFileMode.GroupRead | PosixFileMode.OthersRead,
        st_nlink = directory ? 2 : 1, st_size = size, st_blksize = 4096, st_blocks = (size + 511) / 512,
        st_atim = DateTimeOffset.UtcNow, st_mtim = DateTimeOffset.UtcNow, st_ctim = DateTimeOffset.UtcNow
    };
}

[SupportedOSPlatform("windows")]
internal sealed class PlexWindowsFileSystem(PlexVirtueleMap map, TaskCompletionSource<bool> gemount) : FileSystemBase
{
    private static byte[] Security => Descriptor();
    private static byte[] Descriptor()
    {
        var sd = new RawSecurityDescriptor("O:SYG:SYD:(A;;FA;;;SY)(A;;FR;;;WD)");
        var bytes = new byte[sd.BinaryLength]; sd.GetBinaryForm(bytes, 0); return bytes;
    }

    public override int GetVolumeInfo(out VolumeInfo info)
    {
        info = default; info.TotalSize = 1UL << 50; info.FreeSize = 0; info.SetVolumeLabel("PlexStreamer"); return STATUS_SUCCESS;
    }

    public override int Mounted(object host)
    {
        gemount.TrySetResult(true);
        return STATUS_SUCCESS;
    }

    public override int GetSecurityByName(string fileName, out uint attributes, ref byte[] descriptor)
    {
        if (Bestand(fileName) is not null) attributes = (uint)FileAttributes.ReadOnly;
        else if (Kinderen(fileName).Count > 0 || fileName is "\\" or "") attributes = (uint)FileAttributes.Directory | (uint)FileAttributes.ReadOnly;
        else { attributes = 0; return STATUS_OBJECT_NAME_NOT_FOUND; }
        if (descriptor is not null) descriptor = Security;
        return STATUS_SUCCESS;
    }

    public override int Open(string fileName, uint createOptions, uint grantedAccess, out object fileNode, out object fileDesc, out FileInfo fileInfo, out string normalizedName)
    {
        fileNode = fileDesc = Clean(fileName); normalizedName = fileName;
        if (!TryInfo(fileName, out fileInfo)) return STATUS_OBJECT_NAME_NOT_FOUND;
        return STATUS_SUCCESS;
    }

    public override int GetFileInfo(object fileNode, object fileDesc, out FileInfo fileInfo)
    {
        if (!TryInfo(fileNode?.ToString() ?? "", out fileInfo)) return STATUS_OBJECT_NAME_NOT_FOUND;
        return STATUS_SUCCESS;
    }

    public override int Read(object fileNode, object fileDesc, IntPtr buffer, ulong offset, uint length, out uint bytesTransferred)
    {
        try
        {
            var bytes = map.LeesAsync(fileNode?.ToString() ?? "", checked((long)offset), checked((int)length)).GetAwaiter().GetResult();
            Marshal.Copy(bytes, 0, buffer, bytes.Length); bytesTransferred = (uint)bytes.Length; return STATUS_SUCCESS;
        }
        catch (FileNotFoundException) { bytesTransferred = 0; return STATUS_OBJECT_NAME_NOT_FOUND; }
        catch { bytesTransferred = 0; return STATUS_IO_DEVICE_ERROR; }
    }

    public override bool ReadDirectoryEntry(object fileNode, object fileDesc, string pattern, string marker, ref object context, out string fileName, out FileInfo fileInfo)
    {
        var path = Clean(fileNode?.ToString() ?? "");
        var list = context as IEnumerator<PlexMapItem>;
        if (list is null)
        {
            var children = Kinderen(path).Where(x => string.IsNullOrEmpty(marker) || StringComparer.OrdinalIgnoreCase.Compare(x.Naam, marker) > 0).ToList();
            if (string.IsNullOrEmpty(marker)) { children.Insert(0, new(".", true, 0)); children.Insert(1, new("..", true, 0)); }
            else if (marker == ".") children.Insert(0, new("..", true, 0));
            context = list = children.GetEnumerator();
        }
        while (list.MoveNext())
        {
            var child = list.Current; fileName = child.Naam;
            fileInfo = MakeInfo(child.Map, child.Grootte, child.Naam.GetHashCode(StringComparison.Ordinal));
            return true;
        }
        fileName = null!; fileInfo = default; return false;
    }

    public override int GetDirInfoByName(object fileNode, object fileDesc, string fileName, out string normalizedName, out FileInfo fileInfo)
    {
        var path = Join(fileNode?.ToString() ?? "", fileName); normalizedName = path;
        var item = Kinderen(fileNode?.ToString() ?? "").FirstOrDefault(x => string.Equals(x.Naam, fileName, StringComparison.OrdinalIgnoreCase));
        if (item is null) { fileInfo = default; return STATUS_OBJECT_NAME_NOT_FOUND; }
        fileInfo = MakeInfo(item.Map, item.Grootte, path.GetHashCode(StringComparison.Ordinal)); return STATUS_SUCCESS;
    }

    public override int CanDelete(object fileNode, object fileDesc, string fileName) => STATUS_MEDIA_WRITE_PROTECTED;
    private PlexBestand? Bestand(string path) => map.Bestand(Clean(path));
    private IReadOnlyList<PlexMapItem> Kinderen(string path) => map.Kinderen(Clean(path));
    private bool TryInfo(string path, out FileInfo info)
    {
        path = Clean(path);
        if (Bestand(path) is { } file) { info = MakeInfo(false, file.Grootte, path.GetHashCode(StringComparison.Ordinal)); return true; }
        if (path.Length == 0 || Kinderen(path).Count > 0) { info = MakeInfo(true, 0, path.GetHashCode(StringComparison.Ordinal)); return true; }
        info = default; return false;
    }
    private static FileInfo MakeInfo(bool directory, long size, int hash) => new()
    {
        FileAttributes = (uint)FileAttributes.ReadOnly | (directory ? (uint)FileAttributes.Directory : 0),
        AllocationSize = (ulong)((size + 4095) / 4096 * 4096), FileSize = (ulong)size,
        CreationTime = (ulong)DateTime.UtcNow.ToFileTimeUtc(), LastAccessTime = (ulong)DateTime.UtcNow.ToFileTimeUtc(),
        LastWriteTime = (ulong)DateTime.UtcNow.ToFileTimeUtc(), ChangeTime = (ulong)DateTime.UtcNow.ToFileTimeUtc(),
        IndexNumber = (ulong)(hash & int.MaxValue), HardLinks = 1
    };
    private static string Clean(string path) => path.TrimStart('\\', '/').Replace('\\', '/');
    private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : a.TrimEnd('\\', '/') + "/" + b;
}
