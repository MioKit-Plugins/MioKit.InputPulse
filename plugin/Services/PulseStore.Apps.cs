using Microsoft.Data.Sqlite;

namespace InputPulse.Services;

internal sealed partial class PulseStore
{
    private void Migrate()
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA user_version";
        long version = (long)cmd.ExecuteScalar()!;
        if (version > 2) throw new InvalidDataException("统计库由较新版本创建。");
        if (version < 2)
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS metric(hour INTEGER,kind TEXT,code INTEGER,screen TEXT,cell INTEGER,value REAL,PRIMARY KEY(hour,kind,code,screen,cell)) WITHOUT ROWID;
                ALTER TABLE metric RENAME TO metric_v1;
                CREATE TABLE metric(hour INTEGER,kind TEXT,code INTEGER,screen TEXT,cell INTEGER,value REAL,app INTEGER NOT NULL,
                    PRIMARY KEY(app,hour,kind,code,screen,cell)) WITHOUT ROWID;
                INSERT INTO metric SELECT *,0 FROM metric_v1;
                DROP TABLE metric_v1;
                CREATE INDEX metric_kind_hour ON metric(kind,hour,app);
                CREATE INDEX grid_screens ON metric(screen,hour,app) WHERE kind='grid';
                CREATE TABLE IF NOT EXISTS coverage(start INTEGER PRIMARY KEY,stop INTEGER NOT NULL);
                CREATE TABLE IF NOT EXISTS preference(id INTEGER PRIMARY KEY CHECK(id=1),enabled INTEGER NOT NULL);
                CREATE TABLE apps(id INTEGER PRIMARY KEY AUTOINCREMENT,identity TEXT UNIQUE,path TEXT,process TEXT,name TEXT);
                CREATE TABLE exclusions(kind TEXT,value TEXT,PRIMARY KEY(kind,value)) WITHOUT ROWID;
                PRAGMA user_version=2;
                """;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    public string? IconPath(int id)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT path FROM apps WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteScalar() as string;
    }
    public int Identify(AppIdentity app)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id FROM apps WHERE identity=$k";
        cmd.Parameters.AddWithValue("$k", app.Key);
        if (cmd.ExecuteScalar() is long found) return checked((int)found);
        cmd.CommandText = "INSERT INTO apps(identity,path,process,name) VALUES($k,$p,$e,$n) RETURNING id";
        cmd.Parameters.AddWithValue("$p", app.Path); cmd.Parameters.AddWithValue("$e", app.Process); cmd.Parameters.AddWithValue("$n", app.Name);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
    internal sealed record CatalogItem(int id, string name, string identity, string path, string process);
    public List<CatalogItem> Catalog()
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,name,identity,path,process FROM apps ORDER BY name";
        var result = new List<CatalogItem>();
        using (var r = cmd.ExecuteReader()) while (r.Read()) result.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4)));
        cmd.CommandText = "SELECT 1 FROM metric WHERE app=0 LIMIT 1";
        if (cmd.ExecuteScalar() != null) result.Add(new(0, "升级前记录", "", "", ""));
        return result;
    }
    public List<Exclusion> Rules()
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT kind,value FROM exclusions ORDER BY kind,value";
        using var r = cmd.ExecuteReader(); var result = new List<Exclusion>();
        while (r.Read()) result.Add(new(r.GetString(0), r.GetString(1)));
        return result;
    }
    public void ChangeRule(Exclusion rule, bool add, bool erase)
    {
        using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$k", rule.Kind); cmd.Parameters.AddWithValue("$v", rule.Value);
        cmd.CommandText = add ? "INSERT OR IGNORE INTO exclusions VALUES($k,$v)" : "DELETE FROM exclusions WHERE kind=$k AND value=$v";
        cmd.ExecuteNonQuery();
        if (add && erase)
        {
            var field = rule.Kind switch { "process" => "process", "path" => "path", "app" => "identity", _ => throw new ArgumentException() };
            cmd.CommandText = $"DELETE FROM metric WHERE app IN (SELECT id FROM apps WHERE {field}=$v); DELETE FROM apps WHERE {field}=$v;";
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
