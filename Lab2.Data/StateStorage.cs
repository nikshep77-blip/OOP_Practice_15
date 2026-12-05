using System.Text.Json;

namespace Lab2.Data;

public sealed class StateStorage<T> where T : class
{
    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true
    };

    public void Save(string filePath, T state)
    {
        ArgumentNullException.ThrowIfNull(state);

        filePath = Path.GetFullPath(filePath);
        Directory.CreateDirectory(
            Path.GetDirectoryName(filePath)!);

        string tempPath = filePath + "." +
            Guid.NewGuid().ToString("N") + ".tmp";
        string backupPath = filePath + ".bak";

        try
        {
            string json = JsonSerializer.Serialize(
                state, _options);

            File.WriteAllText(tempPath, json);

            if (File.Exists(filePath))
                File.Replace(tempPath, filePath, backupPath);
            else
                File.Move(tempPath, filePath);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public T? Load(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        string json = File.ReadAllText(filePath);

        return JsonSerializer.Deserialize<T>(
            json, _options);
    }

    public T? LoadBackup(string filePath)
    {
        return Load(filePath + ".bak");
    }

    public T? LoadWithRecovery(
        string filePath, out bool recovered)
    {
        recovered = false;

        try
        {
            var state = Load(filePath);

            if (state is not null)
                return state;
        }
        catch (JsonException)
        {
            // Try the backup if JSON is corrupted.
        }

        var backup = LoadBackup(filePath);
        recovered = backup is not null;

        return backup;
    }
}
