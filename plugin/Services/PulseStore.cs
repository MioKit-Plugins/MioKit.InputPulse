using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace InputPulse.Services;

internal sealed partial class PulseStore : IDisposable
{
    private readonly SqliteConnection db;
    private static readonly byte[] Entropy = "com.daoyu.plugin.inputpulse/v1"u8.ToArray();

    public PulseStore(string directory)
    {
        Directory.CreateDirectory(directory);
        string database = Path.Combine(directory, "inputpulse.db");
        string keyPath = database + ".key";
        if (!File.Exists(keyPath))
        {
            if (File.Exists(database)) throw new InvalidDataException("数据库密钥文件缺失，请恢复原密钥。");
            byte[] secret = RandomNumberGenerator.GetBytes(32);
            try
            {
                byte[] wrapped = ProtectedData.Protect(secret, Entropy, DataProtectionScope.CurrentUser);
                string temp = keyPath + "." + Guid.NewGuid().ToString("N");
                try { File.WriteAllBytes(temp, wrapped); File.Move(temp, keyPath); }
                finally { File.Delete(temp); }
            }
            finally { CryptographicOperations.ZeroMemory(secret); }
        }
        byte[] key = ProtectedData.Unprotect(File.ReadAllBytes(keyPath), Entropy, DataProtectionScope.CurrentUser);
        try
        {
            db = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = database,
                Password = Convert.ToHexString(key),
                Pooling = false
            }.ToString());
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        try
        {
            db.Open();
            using var cipher = db.CreateCommand();
            cipher.CommandText = "PRAGMA cipher_version";
            if (string.IsNullOrWhiteSpace(cipher.ExecuteScalar()?.ToString()))
                throw new InvalidOperationException("宿主未加载 SQLCipher。");
            Execute("PRAGMA temp_store=MEMORY; PRAGMA secure_delete=ON;");
            Migrate();
        }
        catch { db.Dispose(); throw; }
    }

    private void Execute(string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public bool Enabled
    {
        get
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT enabled FROM preference WHERE id=1";
            return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }
        set => Execute("INSERT OR REPLACE INTO preference VALUES(1," + (value ? "1)" : "0)"));
    }

    public void Save(Batch batch)
    {
        if (batch.Values.Count == 0 && batch.Coverage.Count == 0) return;
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO metric(hour,kind,code,screen,cell,value,app) VALUES($h,$k,$c,$s,$i,$v,$a)
            ON CONFLICT(app,hour,kind,code,screen,cell) DO UPDATE SET value=value+excluded.value
            """;
        var h = cmd.Parameters.Add("$h", SqliteType.Integer);
        var k = cmd.Parameters.Add("$k", SqliteType.Text);
        var c = cmd.Parameters.Add("$c", SqliteType.Integer);
        var s = cmd.Parameters.Add("$s", SqliteType.Text);
        var i = cmd.Parameters.Add("$i", SqliteType.Integer);
        var v = cmd.Parameters.Add("$v", SqliteType.Real);
        var a = cmd.Parameters.Add("$a", SqliteType.Integer);
        cmd.Prepare();
        foreach (var (key, value) in batch.Values)
        {
            h.Value = key.Hour; k.Value = key.Kind; c.Value = key.Code; s.Value = key.Screen;
            i.Value = key.Cell; v.Value = value; a.Value = key.App;
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "INSERT INTO coverage VALUES($a,$b) ON CONFLICT(start) DO UPDATE SET stop=max(stop,excluded.stop)";
        foreach (var (start, stop) in batch.Coverage)
        {
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("$a", start);
            cmd.Parameters.AddWithValue("$b", stop);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public object Read(int days, bool active, string status, string[] screens, IReadOnlyDictionary<string, string>? labels = null)
    {
        return Page(days, "all", [], "", active, enabled: Enabled, status, screens, labels);
    }

    public object Page(int days, string page, int[] ids, string screen, bool active, bool enabled, string status, string[] screens, IReadOnlyDictionary<string, string>? labels, bool excluded = false)
    {
        if (days is not (1 or 7 or 30)) throw new ArgumentOutOfRangeException(nameof(days));
        string kinds = page switch
        {
            "overview" => "kind IN ('foreground','active','strokes','clicks')",
            "keyboard" => "kind IN ('foreground','key','keyMs','repeat','strokes')",
            "mouse" => "(kind IN ('foreground','clicks','wheel','distance','button','buttonMs') OR (kind='grid' AND screen=$screen))",
            "all" => "1",
            "apps" or "settings" => "0",
            _ => throw new ArgumentException("未知页面")
        };
        var today = DateTime.Today;
        var start = today.AddDays(1 - days);
        var until = today.AddDays(1);
        using var cmd = db.CreateCommand();
        string filter = ids.Length == 0 ? "" : " AND app IN (SELECT value FROM json_each($ids))";
        if (ids.Length != 0) cmd.Parameters.AddWithValue("$ids", System.Text.Json.JsonSerializer.Serialize(ids));
        cmd.Parameters.AddWithValue("$from", Statistics.Hour(start));
        cmd.Parameters.AddWithValue("$until", Statistics.Hour(until));
        string range = "hour >= $from AND hour < $until" + filter;
        var screenNames = new HashSet<string>(screens);
        if (page == "mouse")
        {
            cmd.CommandText = "SELECT DISTINCT screen FROM metric WHERE kind='grid' AND " + range;
            using (var list = cmd.ExecuteReader()) while (list.Read()) screenNames.Add(list.GetString(0));
            if (!screenNames.Contains(screen)) screen = screenNames.FirstOrDefault() ?? "";
            cmd.Parameters.AddWithValue("$screen", screen);
        }
        cmd.CommandText = $"""
            SELECT CASE WHEN kind IN ('grid','key','repeat','keyMs','button','buttonMs') THEN 0
                        WHEN $days=1 THEN hour ELSE hour/100*100 END bucket,
                   kind,code,screen,cell,SUM(value) FROM metric
            WHERE {kinds} AND {range} GROUP BY bucket,kind,code,screen,cell
            """;
        cmd.Parameters.AddWithValue("$days", days);
        var rows = new List<object>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var kind = reader.GetString(1);
                var code = reader.GetInt32(2);
                var label = kind switch
                {
                    "key" or "keyMs" or "repeat" => ((KeyCode)code).ToString(),
                    "button" or "buttonMs" or "grid" => ((MouseKey)code).ToString(),
                    _ => ""
                };
                rows.Add(new
                {
                    bucket = reader.GetInt32(0),
                    kind,
                    code,
                    label,
                    screen = reader.GetString(3),
                    cell = reader.GetInt32(4),
                    value = reader.GetDouble(5)
                });
            }
        }
        var ranking = new List<object>();
        if (page is "overview" or "apps")
        {
            cmd.CommandText = $"""
                SELECT app,SUM(CASE WHEN kind='foreground' THEN value ELSE 0 END),
                    SUM(CASE WHEN kind='active' THEN value ELSE 0 END),
                    SUM(CASE WHEN kind='strokes' THEN value ELSE 0 END),
                    SUM(CASE WHEN kind='clicks' THEN value ELSE 0 END)
                FROM metric WHERE app>0 AND kind IN ('foreground','active','strokes','clicks') AND {range}
                GROUP BY app ORDER BY 2 DESC
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) ranking.Add(new { id = reader.GetInt32(0), foreground = reader.GetDouble(1), active = reader.GetDouble(2), strokes = reader.GetDouble(3), clicks = reader.GetDouble(4) });
        }
        cmd.Parameters.Clear();
        cmd.CommandText = "SELECT start,stop FROM coverage WHERE stop >= $start AND start < $stop ORDER BY start";
        cmd.Parameters.AddWithValue("$start", new DateTimeOffset(start).ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$stop", new DateTimeOffset(until).ToUnixTimeMilliseconds());
        var spans = new List<long[]>();
        if ((ids.Length == 0 || ids.Contains(0)) && page is not ("settings" or "apps"))
        {
            using var intervals = cmd.ExecuteReader();
            while (intervals.Read()) spans.Add([intervals.GetInt64(0), intervals.GetInt64(1)]);
        }
        if (page == "all")
        {
            cmd.CommandText = "SELECT DISTINCT hour FROM metric WHERE kind='foreground' AND hour >= $from AND hour < $until";
            cmd.Parameters.Clear(); cmd.Parameters.AddWithValue("$from", Statistics.Hour(start)); cmd.Parameters.AddWithValue("$until", Statistics.Hour(until));
            using var hours = cmd.ExecuteReader();
            while (hours.Read())
            {
                var from = DateTimeOffset.ParseExact(hours.GetInt32(0).ToString(), "yyyyMMddHH", System.Globalization.CultureInfo.InvariantCulture);
                spans.Add([from.ToUnixTimeMilliseconds(), from.AddHours(1).ToUnixTimeMilliseconds()]);
            }
        }
        return new { active, enabled, excluded, status, rows, spans, screens = screenNames.ToArray(), selectedScreen = screen, labels, ranking, apps = Catalog(), rules = page == "settings" ? Rules() : [], today = today.ToString("yyyy-MM-dd") };
    }

    public void Clear()
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM metric; DELETE FROM coverage; DELETE FROM apps;";
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    public void Dispose() => db.Dispose();
}
