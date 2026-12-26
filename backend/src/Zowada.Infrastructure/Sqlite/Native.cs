using System.Reflection;
using System.Runtime.InteropServices;

namespace Zowada.Infrastructure.Sqlite;

/// <summary>
/// Thin P/Invoke layer over the SQLite library that already ships with the operating system
/// (winsqlite3.dll on Windows 10+, libsqlite3 on Linux and macOS), so no NuGet package is needed.
/// </summary>
internal static partial class Native
{
    private const string Lib = "zowada_sqlite";

    static Native() => NativeLibrary.SetDllImportResolver(typeof(Native).Assembly, Resolve);

    private static nint Resolve(string name, Assembly asm, DllImportSearchPath? path)
    {
        if (name != Lib) return 0;
        string[] candidates = OperatingSystem.IsWindows() ? ["sqlite3.dll", "winsqlite3.dll"]
            : OperatingSystem.IsMacOS() ? ["libsqlite3.dylib", "/usr/lib/libsqlite3.dylib"]
            : ["libsqlite3.so.0", "libsqlite3.so"];
        foreach (var c in candidates)
            if (NativeLibrary.TryLoad(c, asm, path, out var h)) return h;
        throw new DllNotFoundException("SQLite library not found. On Debian/Ubuntu run: apt-get install libsqlite3-0");
    }

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] internal static partial int sqlite3_open_v2(string file, out nint db, int flags, nint vfs);
    [LibraryImport(Lib)] internal static partial int sqlite3_close_v2(nint db);
    [LibraryImport(Lib)] internal static partial int sqlite3_busy_timeout(nint db, int ms);
    [LibraryImport(Lib)] internal static unsafe partial int sqlite3_prepare_v2(nint db, byte* sql, int len, out nint stmt, out byte* tail);
    [LibraryImport(Lib)] internal static partial int sqlite3_step(nint stmt);
    [LibraryImport(Lib)] internal static partial int sqlite3_finalize(nint stmt);
    [LibraryImport(Lib)] internal static partial int sqlite3_changes(nint db);
    [LibraryImport(Lib)] internal static partial nint sqlite3_errmsg(nint db);
    [LibraryImport(Lib)] internal static partial int sqlite3_extended_errcode(nint db);
    [LibraryImport(Lib)] internal static partial int sqlite3_bind_parameter_count(nint stmt);
    [LibraryImport(Lib)] internal static partial nint sqlite3_bind_parameter_name(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial int sqlite3_bind_null(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial int sqlite3_bind_int64(nint stmt, int i, long v);
    [LibraryImport(Lib)] internal static partial int sqlite3_bind_double(nint stmt, int i, double v);
    [LibraryImport(Lib)] internal static unsafe partial int sqlite3_bind_text(nint stmt, int i, byte* v, int len, nint free);
    [LibraryImport(Lib)] internal static unsafe partial int sqlite3_bind_blob(nint stmt, int i, byte* v, int len, nint free);
    [LibraryImport(Lib)] internal static partial int sqlite3_column_count(nint stmt);
    [LibraryImport(Lib)] internal static partial nint sqlite3_column_name(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial int sqlite3_column_type(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial long sqlite3_column_int64(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial double sqlite3_column_double(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial nint sqlite3_column_text(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial nint sqlite3_column_blob(nint stmt, int i);
    [LibraryImport(Lib)] internal static partial int sqlite3_column_bytes(nint stmt, int i);

    internal static string Utf8(nint p) => Marshal.PtrToStringUTF8(p) ?? "";
}
