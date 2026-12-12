using System;
using System.Runtime.InteropServices;

namespace LightVideoDownloader.Services;

/// <summary>
/// Whether this process runs as an MSIX package (the Microsoft Store build) or unpackaged (dotnet run, portable,
/// Linux). One build serves both; the check is made at runtime, once, with one kernel32 call.
/// </summary>
public static class PackageIdentity
{
    private const int ErrorSuccess = 0;
    private const int ErrorInsufficientBuffer = 122;
    private const int AumidMaxLength = 130; // APPLICATION_USER_MODEL_ID_MAX_LENGTH, including the terminator

    private static readonly Lazy<string?> Aumid = new(ReadAumid);

    /// <summary>True in the MSIX (Store) build.</summary>
    public static bool IsPackaged => ApplicationUserModelId is not null;

    /// <summary>The app's AUMID ("&lt;PackageFamilyName&gt;!App") when packaged; otherwise null.</summary>
    public static string? ApplicationUserModelId => Aumid.Value;

    private static string? ReadAumid()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            var length = (uint)AumidMaxLength;
            var buffer = new char[length];
            var result = GetCurrentApplicationUserModelId(ref length, buffer);
            if (result == ErrorInsufficientBuffer) // 130 is the documented maximum, but be safe
            {
                buffer = new char[length];
                result = GetCurrentApplicationUserModelId(ref length, buffer);
            }
            // Unpackaged processes get APPMODEL_ERROR_NO_APPLICATION (15703).
            return result == ErrorSuccess && length > 1 ? new string(buffer, 0, (int)length - 1) : null;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return null; // never let this check crash the app
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentApplicationUserModelId(ref uint applicationUserModelIdLength,
        [Out] char[] applicationUserModelId);
}
