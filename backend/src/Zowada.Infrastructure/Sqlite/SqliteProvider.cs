using System.Collections;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using static Zowada.Infrastructure.Sqlite.Native;

namespace Zowada.Infrastructure.Sqlite;

public sealed class SqliteException(string message, int code) : DbException(message, code)
{
    public bool IsUnique => ErrorCode is 2067 or 1555;
}

/// <summary>ADO.NET connection. The rest of the code only sees DbConnection, so another database can be plugged in.</summary>
public sealed class SqliteConnection(string path) : DbConnection
{
    private static readonly ConcurrentDictionary<string, ConcurrentBag<nint>> Pool = new();
    internal nint Handle;
    private ConnectionState _state = ConnectionState.Closed;

    [AllowNull] public override string ConnectionString { get; set; } = path;
    public override string Database => "main";
    public override string DataSource => ConnectionString;
    public override string ServerVersion => "3";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

    public override void Open()
    {
        if (_state == ConnectionState.Open) return;
        if (!Pool.GetOrAdd(ConnectionString, _ => new()).TryTake(out Handle))
        {
            const int readWriteCreateFullMutex = 0x2 | 0x4 | 0x10000;
            var rc = sqlite3_open_v2(ConnectionString, out Handle, readWriteCreateFullMutex, 0);
            if (rc != 0) { var m = Utf8(sqlite3_errmsg(Handle)); sqlite3_close_v2(Handle); throw new SqliteException(m, rc); }
            sqlite3_busy_timeout(Handle, 8000);
            _state = ConnectionState.Open;
            foreach (var p in new[] { "PRAGMA journal_mode=WAL", "PRAGMA synchronous=NORMAL", "PRAGMA foreign_keys=ON", "PRAGMA temp_store=MEMORY" })
                using (var c = CreateCommand()) { c.CommandText = p; c.ExecuteNonQuery(); }
        }
        _state = ConnectionState.Open;
    }

    public override void Close()
    {
        if (_state == ConnectionState.Closed) return;
        _state = ConnectionState.Closed;
        Pool[ConnectionString].Add(Handle);
        Handle = 0;
    }

    public static void ClearPool()
    {
        foreach (var bag in Pool.Values) while (bag.TryTake(out var h)) sqlite3_close_v2(h);
    }

    protected override void Dispose(bool disposing) { if (disposing) Close(); base.Dispose(disposing); }
    protected override DbTransaction BeginDbTransaction(IsolationLevel level) => new SqliteTransaction(this);
    protected override DbCommand CreateDbCommand() => new SqliteCommand { Connection = this };
    internal SqliteException Error() => new(Utf8(sqlite3_errmsg(Handle)), sqlite3_extended_errcode(Handle));
}

/// <summary>Takes the write lock at the start, so read-then-write logic is safe from races.</summary>
public sealed class SqliteTransaction : DbTransaction
{
    private readonly SqliteConnection _c;
    private bool _done;
    internal SqliteTransaction(SqliteConnection c) { _c = c; Run("BEGIN IMMEDIATE"); }
    public override IsolationLevel IsolationLevel => IsolationLevel.Serializable;
    protected override DbConnection DbConnection => _c;
    public override void Commit() { Run("COMMIT"); _done = true; }
    public override void Rollback() { if (_done) return; _done = true; Run("ROLLBACK"); }
    private void Run(string sql) { using var c = _c.CreateCommand(); c.CommandText = sql; c.ExecuteNonQuery(); }
    protected override void Dispose(bool disposing) { if (disposing) Rollback(); base.Dispose(disposing); }
}

public sealed class SqliteParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; } = true;
    [AllowNull] public override string ParameterName { get; set; } = "";
    public override int Size { get; set; }
    [AllowNull] public override string SourceColumn { get; set; } = "";
    public override bool SourceColumnNullMapping { get; set; }
    public override object? Value { get; set; }
    public override void ResetDbType() { }
}

public sealed class SqliteParameters : DbParameterCollection
{
    private readonly List<SqliteParameter> _l = [];
    public override int Count => _l.Count;
    public override object SyncRoot => _l;
    public override int Add(object value) { _l.Add((SqliteParameter)value); return _l.Count - 1; }
    public override void AddRange(Array values) { foreach (var v in values) Add(v); }
    public override void Clear() => _l.Clear();
    public override bool Contains(object value) => _l.Contains((SqliteParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)_l).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => _l.GetEnumerator();
    public override int IndexOf(object value) => _l.IndexOf((SqliteParameter)value);
    public override int IndexOf(string name) => _l.FindIndex(p => p.ParameterName.TrimStart('@') == name.TrimStart('@'));
    public override void Insert(int index, object value) => _l.Insert(index, (SqliteParameter)value);
    public override void Remove(object value) => _l.Remove((SqliteParameter)value);
    public override void RemoveAt(int index) => _l.RemoveAt(index);
    public override void RemoveAt(string name) => _l.RemoveAt(IndexOf(name));
    protected override DbParameter GetParameter(int index) => _l[index];
    protected override DbParameter GetParameter(string name) => _l[IndexOf(name)];
    protected override void SetParameter(int index, DbParameter value) => _l[index] = (SqliteParameter)value;
    protected override void SetParameter(string name, DbParameter value) => _l[IndexOf(name)] = (SqliteParameter)value;
}

public sealed class SqliteCommand : DbCommand
{
    private readonly SqliteParameters _p = new();
    [AllowNull] public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection? DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection => _p;
    protected override DbTransaction? DbTransaction { get; set; }
    public override void Cancel() { }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new SqliteParameter();
    private SqliteConnection Cn => (SqliteConnection)DbConnection!;

    public override int ExecuteNonQuery() { Run(false, out _); return sqlite3_changes(Cn.Handle); }

    public override object? ExecuteScalar()
    {
        using var r = ExecuteDbDataReader(CommandBehavior.Default);
        return r.Read() ? r.GetValue(0) : null;
    }

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) { Run(true, out var s); return new SqliteReader(Cn, s); }

    /// <summary>Runs every statement in the text. With keepLast, the last one is returned un-stepped for reading.</summary>
    private unsafe void Run(bool keepLast, out nint kept)
    {
        kept = 0;
        var bytes = Encoding.UTF8.GetBytes(CommandText + "\0");
        fixed (byte* start = bytes)
        {
            var p = start; var end = start + bytes.Length - 1;
            while (p < end)
            {
                if (sqlite3_prepare_v2(Cn.Handle, p, (int)(end - p) + 1, out var stmt, out var tail) != 0) throw Cn.Error();
                p = tail;
                if (stmt == 0) continue;
                try { Bind(stmt); } catch { sqlite3_finalize(stmt); throw; }
                var last = true;
                for (var q = p; q < end; q++) if (*q > ' ' && *q != ';') { last = false; break; }
                if (keepLast && last) { kept = stmt; return; }
                int rc; do rc = sqlite3_step(stmt); while (rc == 100);
                var err = rc == 101 ? null : Cn.Error();
                sqlite3_finalize(stmt);
                if (err is not null) throw err;
            }
        }
        if (keepLast) throw new InvalidOperationException("No statement to read from.");
    }

    private unsafe void Bind(nint stmt)
    {
        var n = sqlite3_bind_parameter_count(stmt);
        for (var i = 1; i <= n; i++)
        {
            var name = Utf8(sqlite3_bind_parameter_name(stmt, i));
            var ix = _p.IndexOf(name);
            if (ix < 0) throw new InvalidOperationException($"Missing SQL parameter {name}");
            var v = ((SqliteParameter)_p[ix]).Value;
            var transient = (nint)(-1);
            var rc = v switch
            {
                null or DBNull => sqlite3_bind_null(stmt, i),
                bool b => sqlite3_bind_int64(stmt, i, b ? 1 : 0),
                Enum e => sqlite3_bind_int64(stmt, i, Convert.ToInt64(e)),
                int or long or short or byte => sqlite3_bind_int64(stmt, i, Convert.ToInt64(v)),
                double or float or decimal => sqlite3_bind_double(stmt, i, Convert.ToDouble(v)),
                byte[] blob => Blob(blob),
                _ => Str(v.ToString()!)
            };
            if (rc != 0) throw Cn.Error();
            int Str(string s) { var b = Encoding.UTF8.GetBytes(s); fixed (byte* q = b.Length == 0 ? new byte[1] : b) return sqlite3_bind_text(stmt, i, q, b.Length, transient); }
            int Blob(byte[] b) { fixed (byte* q = b.Length == 0 ? new byte[1] : b) return sqlite3_bind_blob(stmt, i, q, b.Length, transient); }
        }
    }
}

public sealed class SqliteReader : DbDataReader
{
    private readonly SqliteConnection _c;
    private nint _s;
    private readonly string[] _names;
    internal SqliteReader(SqliteConnection c, nint s)
    {
        _c = c; _s = s;
        _names = new string[sqlite3_column_count(s)];
        for (var i = 0; i < _names.Length; i++) _names[i] = Utf8(sqlite3_column_name(s, i));
    }
    public override bool Read()
    {
        var rc = sqlite3_step(_s);
        if (rc == 100) return true;
        if (rc == 101) return false;
        throw _c.Error();
    }
    public override object GetValue(int i) => sqlite3_column_type(_s, i) switch
    {
        1 => sqlite3_column_int64(_s, i),
        2 => sqlite3_column_double(_s, i),
        3 => Utf8(sqlite3_column_text(_s, i)),
        4 => ReadBlob(i),
        _ => DBNull.Value
    };
    private byte[] ReadBlob(int i)
    {
        var b = new byte[sqlite3_column_bytes(_s, i)];
        if (b.Length > 0) System.Runtime.InteropServices.Marshal.Copy(sqlite3_column_blob(_s, i), b, 0, b.Length);
        return b;
    }
    public override void Close() { if (_s != 0) { sqlite3_finalize(_s); _s = 0; } }
    protected override void Dispose(bool disposing) { Close(); base.Dispose(disposing); }
    public override int FieldCount => _names.Length;
    public override string GetName(int i) => _names[i];
    public override int GetOrdinal(string name) => Array.FindIndex(_names, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
    public override bool IsDBNull(int i) => sqlite3_column_type(_s, i) == 5;
    public override object this[int i] => GetValue(i);
    public override object this[string name] => GetValue(GetOrdinal(name));
    public override int Depth => 0;
    public override bool HasRows => true;
    public override bool IsClosed => _s == 0;
    public override int RecordsAffected => -1;
    public override bool NextResult() => false;
    public override long GetInt64(int i) => sqlite3_column_int64(_s, i);
    public override int GetInt32(int i) => (int)GetInt64(i);
    public override short GetInt16(int i) => (short)GetInt64(i);
    public override byte GetByte(int i) => (byte)GetInt64(i);
    public override bool GetBoolean(int i) => GetInt64(i) != 0;
    public override double GetDouble(int i) => sqlite3_column_double(_s, i);
    public override float GetFloat(int i) => (float)GetDouble(i);
    public override decimal GetDecimal(int i) => (decimal)GetDouble(i);
    public override string GetString(int i) => Utf8(sqlite3_column_text(_s, i));
    public override char GetChar(int i) => GetString(i)[0];
    public override DateTime GetDateTime(int i) => DateTimeOffset.FromUnixTimeMilliseconds(GetInt64(i)).UtcDateTime;
    public override Guid GetGuid(int i) => Guid.Parse(GetString(i));
    public override long GetBytes(int i, long o, byte[]? b, int bo, int len) => throw new NotSupportedException();
    public override long GetChars(int i, long o, char[]? b, int bo, int len) => throw new NotSupportedException();
    public override string GetDataTypeName(int i) => GetFieldType(i).Name;
    public override Type GetFieldType(int i) => GetValue(i).GetType();
    public override int GetValues(object[] values) { for (var i = 0; i < FieldCount; i++) values[i] = GetValue(i); return FieldCount; }
    public override IEnumerator GetEnumerator() => new DbEnumerator(this);
}
