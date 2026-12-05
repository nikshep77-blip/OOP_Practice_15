namespace Lab2.Data;

public static class StoragePaths
{
    public static string RootDirectory =>
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "OOP_RPG");

    public static string CharactersFile =>
        Path.Combine(RootDirectory, "game_state.json");

    public static string SessionFile =>
        Path.Combine(RootDirectory, "game_session.json");

    public static void EnsureDirectory()
    {
        Directory.CreateDirectory(RootDirectory);
    }
}
