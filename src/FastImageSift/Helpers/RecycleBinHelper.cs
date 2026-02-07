using System.Runtime.InteropServices;

namespace FastImageSift.Helpers;

public static class RecycleBinHelper
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string lpszProgressTitle;
    }

    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOERRORUI = 0x0400;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

    /// <summary>
    /// Moves a file to the Recycle Bin
    /// </summary>
    /// <param name="filePath">Full path to the file</param>
    /// <returns>True if successful</returns>
    public static bool MoveToRecycleBin(string filePath)
    {
        if (!File.Exists(filePath))
            return false;

        var fileOp = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = filePath + '\0' + '\0', // Double null-terminated
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI
        };

        int result = SHFileOperation(ref fileOp);
        return result == 0 && !fileOp.fAnyOperationsAborted;
    }

    /// <summary>
    /// Moves multiple files to the Recycle Bin
    /// </summary>
    /// <param name="filePaths">Full paths to the files</param>
    /// <returns>True if all operations were successful</returns>
    public static bool MoveToRecycleBin(IEnumerable<string> filePaths)
    {
        var paths = filePaths.Where(File.Exists).ToList();
        if (paths.Count == 0)
            return true;

        // Build double-null-terminated string of paths
        var pFrom = string.Join('\0', paths) + '\0' + '\0';

        var fileOp = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = pFrom,
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI
        };

        int result = SHFileOperation(ref fileOp);
        return result == 0 && !fileOp.fAnyOperationsAborted;
    }
}
