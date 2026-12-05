namespace Lab2.Data;

public class JsonStorage<T>
{
    private readonly StateStorage<Repository<T>> _storage = new();

    public void Save(string filePath, Repository<T> repository)
    {
        _storage.Save(filePath, repository);
    }

    public Repository<T> Load(string filePath)
    {
        return _storage.Load(filePath)
            ?? new Repository<T>();
    }

    public Repository<T>? LoadBackup(string filePath)
    {
        return _storage.LoadBackup(filePath);
    }

    public Repository<T>? LoadWithRecovery(
        string filePath, out bool recovered)
    {
        return _storage.LoadWithRecovery(
            filePath, out recovered);
    }
}
