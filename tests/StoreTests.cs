using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using InputPulse.Services;
using System.Text.Json;
using Xunit;

namespace InputPulse.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("InputPulse-tests-").FullName;

    [Fact]
    public void ReopenRequiresCorrectKeyAndClearRetainsPreference()
    {
        int hour = Statistics.Hour(DateTime.Now);
        using (var store = new PulseStore(directory))
        {
            store.Enabled = true;
            store.Save(new(new() { [new(hour, "clicks")] = 2 }, new()));
        }
        string path = Path.Combine(directory, "inputpulse.db");
        foreach (string password in new[] { "", "incorrect" })
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Password = password, Pooling = false }.ToString());
            Assert.Throws<SqliteException>(() => { connection.Open(); using var query = connection.CreateCommand(); query.CommandText = "SELECT COUNT(*) FROM metric"; query.ExecuteScalar(); });
        }
        using var reopened = new PulseStore(directory);
        JsonElement Read() => JsonSerializer.SerializeToElement(reopened.Read(1, false, "", []));
        Assert.Equal(2, Read().GetProperty("rows")[0].GetProperty("value").GetDouble());
        reopened.Clear();
        Assert.Equal(0, Read().GetProperty("rows").GetArrayLength());
        Assert.True(reopened.Enabled);
    }

    [Fact]
    public void MissingOrCorruptKeyPreservesDatabase()
    {
        using (var store = new PulseStore(directory)) store.Enabled = true;
        string db = Path.Combine(directory, "inputpulse.db");
        var before = SHA256.HashData(File.ReadAllBytes(db));
        File.Delete(db + ".key");
        Assert.Throws<InvalidDataException>(() => new PulseStore(directory));
        File.WriteAllBytes(db + ".key", [1, 2, 3, 4]);
        Assert.ThrowsAny<CryptographicException>(() => new PulseStore(directory));
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(db)));
    }

    public void Dispose() => Directory.Delete(directory, true);
}
