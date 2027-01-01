using System.Collections.Concurrent;
using System.Data.Common;
using System.Reflection;

namespace Zowada.Infrastructure;

/// <summary>Opens connections. Registered once; swap the factory to move to another database engine.</summary>
public sealed class Database(Func<DbConnection> factory)
{
    public Session Open() { var c = factory(); c.Open(); return new Session(c); }

    /// <summary>Runs the work inside one write transaction and rolls back on any exception.</summary>
    public T Write<T>(Func<Session, T> work)
    {
        using var s = Open();
        using var tx = s.Connection.BeginTransaction();
        var r = work(s);
        tx.Commit();
        return r;
    }
    public void Write(Action<Session> work) => Write(s => { work(s); return 0; });
    public T Read<T>(Func<Session, T> work) { using var s = Open(); return work(s); }
}

public sealed record PageOf(List<Dictionary<string, object?>> Items, bool More);

/// <summary>Small typed query helper: named parameters come from an anonymous object, rows map to properties by name.</summary>
public sealed class Session(DbConnection connection) : IDisposable
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Props = new();
    public DbConnection Connection => connection;
    public void Dispose() => connection.Dispose();

    private static PropertyInfo[] Of(Type t) => Props.GetOrAdd(t, x => x.GetProperties(BindingFlags.Public | BindingFlags.Instance));

    private DbCommand Command(string sql, object? args)
    {
        var c = connection.CreateCommand();
        c.CommandText = sql;
        if (args is IDictionary<string, object?> d) foreach (var (k, v) in d) Add(k, v);
        else if (args is not null) foreach (var p in Of(args.GetType())) if (p.CanRead) Add(p.Name, p.GetValue(args));
        return c;
        void Add(string n, object? v) { var p = c.CreateParameter(); p.ParameterName = "@" + n; p.Value = v; c.Parameters.Add(p); }
    }

    public int Exec(string sql, object? args = null) { using var c = Command(sql, args); return c.ExecuteNonQuery(); }

    public T? Scalar<T>(string sql, object? args = null)
    {
        using var c = Command(sql, args);
        return (T?)Convert(c.ExecuteScalar(), typeof(T));
    }

    public List<T> Query<T>(string sql, object? args = null) where T : new()
    {
        using var c = Command(sql, args);
        using var r = c.ExecuteReader();
        var props = Of(typeof(T));
        var map = new PropertyInfo?[r.FieldCount];
        for (var i = 0; i < map.Length; i++)
        {
            var name = r.GetName(i);
            map[i] = props.FirstOrDefault(p => p.CanWrite && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
        var list = new List<T>();
        while (r.Read())
        {
            object o = new T();
            for (var i = 0; i < map.Length; i++)
                if (map[i] is { } p && !r.IsDBNull(i)) p.SetValue(o, Convert(r.GetValue(i), p.PropertyType));
            list.Add((T)o);
        }
        return list;
    }

    public T? One<T>(string sql, object? args = null) where T : class, new() => Query<T>(sql, args).FirstOrDefault();

    /// <summary>Rows as dictionaries with camelCase keys, for read-only report shapes that go straight to JSON.</summary>
    public List<Dictionary<string, object?>> Rows(string sql, object? args = null)
    {
        using var c = Command(sql, args);
        using var r = c.ExecuteReader();
        var list = new List<Dictionary<string, object?>>();
        while (r.Read())
        {
            var d = new Dictionary<string, object?>(r.FieldCount);
            for (var i = 0; i < r.FieldCount; i++)
            {
                var n = r.GetName(i);
                d[char.ToLowerInvariant(n[0]) + n[1..]] = r.IsDBNull(i) ? null : r.GetValue(i);
            }
            list.Add(d);
        }
        return list;
    }

    public const int PageSize = 30;
    /// <summary>One page of rows, plus whether another page follows. The query must not contain its own LIMIT.</summary>
    public PageOf Page(string sql, object args, int? page, Action<Dictionary<string, object?>>? each = null)
    {
        var rows = Rows($"{sql} LIMIT {PageSize + 1} OFFSET {Math.Clamp(page ?? 0, 0, 100000) * PageSize}", args);
        var more = rows.Count > PageSize;
        if (more) rows.RemoveAt(PageSize);
        if (each is not null) rows.ForEach(each);
        return new(rows, more);
    }

    /// <summary>Inserts every writable property except Id and returns the new id.</summary>
    public long Insert<T>(string table, T entity, bool withId = false) where T : class
    {
        var props = Of(typeof(T)).Where(p => p.CanWrite && (withId || p.Name != "Id")).Select(p => p.Name).ToArray();
        Exec($"INSERT INTO {table} ({string.Join(",", props)}) VALUES ({string.Join(",", props.Select(p => "@" + p))})", entity);
        return Scalar<long>("SELECT last_insert_rowid()");
    }

    public void Update<T>(string table, T entity) where T : class
    {
        var props = Of(typeof(T)).Where(p => p.CanWrite && p.Name != "Id").Select(p => $"{p.Name}=@{p.Name}");
        Exec($"UPDATE {table} SET {string.Join(",", props)} WHERE Id=@Id", entity);
    }

    private static object? Convert(object? v, Type t)
    {
        var u = Nullable.GetUnderlyingType(t) ?? t;
        if (v is null or DBNull) return t.IsValueType && u == t ? Activator.CreateInstance(t) : null;
        if (u.IsInstanceOfType(v)) return v;
        return u.IsEnum ? Enum.ToObject(u, System.Convert.ToInt64(v)) : System.Convert.ChangeType(v, u);
    }
}
