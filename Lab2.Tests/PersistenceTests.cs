using System;
using System.IO;
using System.Text.Json;
using Lab2.Data;
using Xunit;

namespace Lab2.Tests;

public class PersistenceTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "OOP15_" + Guid.NewGuid());

    private readonly StateStorage<TestState> _storage = new();

    public class TestState
    {
        public string Name { get; set; } = "";
        public int Round { get; set; }
    }

    private string SaveFile =>
        Path.Combine(_directory, "state.json");

    [Fact]
    public void Save_CreatesDirectoryAndFile()
    {
        _storage.Save(SaveFile, new TestState());
        Assert.True(File.Exists(SaveFile));
    }

    [Fact]
    public void Load_RestoresSavedData()
    {
        _storage.Save(SaveFile,
            new TestState { Name = "Astra", Round = 3 });

        var state = _storage.Load(SaveFile);

        Assert.NotNull(state);
        Assert.Equal("Astra", state!.Name);
        Assert.Equal(3, state.Round);
    }

    [Fact]
    public void Load_MissingFile_ReturnsNull()
    {
        Assert.Null(_storage.Load(SaveFile));
    }

    [Fact]
    public void FirstSave_DoesNotCreateBackup()
    {
        _storage.Save(SaveFile, new TestState());
        Assert.False(File.Exists(SaveFile + ".bak"));
    }

    [Fact]
    public void SecondSave_CreatesBackup()
    {
        _storage.Save(SaveFile, new TestState { Round = 1 });
        _storage.Save(SaveFile, new TestState { Round = 2 });

        Assert.True(File.Exists(SaveFile + ".bak"));
        Assert.Equal(1, _storage.LoadBackup(SaveFile)!.Round);
        Assert.Equal(2, _storage.Load(SaveFile)!.Round);
    }

    [Fact]
    public void Recovery_UsesValidPrimaryFile()
    {
        _storage.Save(SaveFile, new TestState { Round = 1 });
        _storage.Save(SaveFile, new TestState { Round = 2 });

        var state = _storage.LoadWithRecovery(
            SaveFile, out bool recovered);

        Assert.False(recovered);
        Assert.Equal(2, state!.Round);
    }

    [Fact]
    public void Recovery_RestoresCorruptedFile()
    {
        _storage.Save(SaveFile, new TestState { Round = 1 });
        _storage.Save(SaveFile, new TestState { Round = 2 });

        File.WriteAllText(SaveFile, "{broken");

        var state = _storage.LoadWithRecovery(
            SaveFile, out bool recovered);

        Assert.True(recovered);
        Assert.Equal(1, state!.Round);
    }

    [Fact]
    public void Recovery_RestoresMissingFile()
    {
        _storage.Save(SaveFile, new TestState { Round = 1 });
        _storage.Save(SaveFile, new TestState { Round = 2 });

        File.Delete(SaveFile);

        var state = _storage.LoadWithRecovery(
            SaveFile, out bool recovered);

        Assert.True(recovered);
        Assert.Equal(1, state!.Round);
    }

    [Fact]
    public void Recovery_NoFiles_ReturnsNull()
    {
        var state = _storage.LoadWithRecovery(
            SaveFile, out bool recovered);

        Assert.Null(state);
        Assert.False(recovered);
    }

    [Fact]
    public void Save_LeavesNoTemporaryFiles()
    {
        _storage.Save(SaveFile, new TestState());
        _storage.Save(SaveFile, new TestState());

        Assert.Empty(
            Directory.GetFiles(_directory, "*.tmp"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }
}
