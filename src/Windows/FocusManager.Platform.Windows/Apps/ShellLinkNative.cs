using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Reads the stored target path of a <c>.lnk</c> file through the Shell link COM object (IPersistFile + IShellLinkW).
/// Read-only: the file is opened with STGM_READ and no resolution, search or UI is requested, so a broken link is
/// reported by its stored target and checked for existence by the caller.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ShellLinkNative
{
    private const uint StgmRead = 0x00000000;
    private const int PathBufferLength = 2048;

    /// <summary>
    /// Returns the stored target path (environment variables unexpanded), or null when the target is empty.
    /// Throws <see cref="COMException"/>, <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>
    /// when the link cannot be loaded; the caller decides how to report it.
    /// </summary>
    public static string? ReadTargetPath(string shortcutPath)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            ((IPersistFile)link).Load(shortcutPath, StgmRead);

            var buffer = new StringBuilder(PathBufferLength);
            ((IShellLinkW)link).GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0);
            var target = buffer.ToString();
            return target.Length == 0 ? null : target;
        }
        finally
        {
            if (link is not null)
            {
                Marshal.FinalReleaseComObject(link);
            }
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass
    {
    }

    // Only the slots used here are declared; GetPath is the first method after IUnknown.
    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maxPath, IntPtr findData, uint flags);
    }

    // Only the slots used here are declared; Load follows IPersist::GetClassID and IsDirty.
    [ComImport]
    [Guid("0000010B-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid classId);

        [PreserveSig]
        int IsDirty();

        void Load([MarshalAs(UnmanagedType.LPWStr)] string fileName, uint mode);
    }
}
