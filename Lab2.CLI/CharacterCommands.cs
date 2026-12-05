using System;
using System.Collections.Generic;
using System.Linq;
using OopAssignment.GameSystem;
using Lab2.Infra;
using Lab2.Infra.DTO;
using Lab2.Data;
using OopAssignment.GameSystem.Models;
using System.Net.Http;

namespace OopAssignment.CLI;

public class CharacterCommands : ICommandStrategy
{
    private readonly IDisplayer _displayer;
    private readonly GenshinApiClient _apiClient =
    new GenshinApiClient(new HttpClient());

public CharacterCommands(IDisplayer? displayer = null)
{
    _displayer = displayer ?? new ConsoleDisplayer();
}

private void Display(string message)
{
    _displayer.Display(new MessageDto(message));
}
   private Repository<GameStateModel> _repository = new();

private readonly JsonStorage<GameStateModel> _storage = new();

private static readonly string SaveFile = StoragePaths.CharactersFile;

    private static readonly string SessionFile = StoragePaths.SessionFile;

    private Game? _game;

    private readonly StateStorage<GameStateModel>
        _sessionStorage = new();
    private readonly List<Character> _characters = new();
    private readonly CharacterMediator _mediator = new();
    private readonly List<Item> _items = new();
    private readonly List<Ability> _abilities = new();

    private string[] _catalog = Array.Empty<string>();
    private readonly CharacterRenderer _renderer = new();

    public void Register(CommandRegistry registry)
    {
        registry.Register("create", Create);
        registry.Register("refresh", Refresh);
        registry.Register("list", ListCatalog);
        registry.Register("info", Info);
        registry.Register("add", Add);
        registry.Register("act", Act);
        registry.Register("ls", Ls);
        registry.Register("save", Save);
        registry.Register("load", Load);
        registry.Register("characters", ListApiCharacters);
        registry.Register("weapons", ListApiWeapons);
        registry.Register("create-api", CreateApiCharacter);
        registry.Register("equip", EquipApiWeapon);
        registry.Register("show", ShowCharacter);
        registry.Register("start", StartGame);
        registry.Register("status", GameStatus);
        registry.Register("turn", GameTurn);
        registry.Register("history", GameHistory);
        registry.Register("savegame", SaveGameSession);
        registry.Register("loadgame", LoadGameSession);
        registry.Register("attack",
            c => ExecuteGameAction("attack", c));
        registry.Register("ability",
            c => ExecuteGameAction("ability", c));
        registry.Register("defend",
            c => ExecuteGameAction("defend", c));
        registry.Register("heal",
            c => ExecuteGameAction("heal", c));
        registry.Register("pass",
            c => ExecuteGameAction("pass", c));
    }

    private void StartGame(ParsedCommand command)
    {
        var config = new GameConfig();

        foreach (var character in _characters.Where(c => c.IsAlive))
        {
            config.AddCharacter(
                CharacterMapper.FromModel(
                    character.ToModel()));
        }

        if (config.Characters.Count < 2)
        {
            Display("At least two active characters are required.");
            return;
        }

        _game = new Game(new Logger(Display));
        _game.StartGame(config);

        Display("Game started.");
        GameStatus(command);
    }

    private void GameStatus(ParsedCommand command)
    {
        if (_game is null)
        {
            Display("No active game. Use start.");
            return;
        }

        Display("=== GAME STATUS ===");
        Display($"Round: {_game.Round}");

        foreach (var character in _game.Participants)
        {
            Display(
                $"{character.Name}: " +
                $"HP {character.Health}/{character.MaxHealth}, " +
                $"Speed {character.Speed}");
        }

        if (_game.IsFinished)
        {
            Display("Game finished.");
            Display($"Winner: {_game.Winner?.Name ?? "None"}");
        }
        else
        {
            Display(
                $"Current turn: {_game.CurrentCharacter?.Name}");
        }
    }

    private void GameTurn(ParsedCommand command)
    {
        if (_game?.CurrentCharacter is null)
        {
            Display("No active turn.");
            return;
        }

        Display($"Round: {_game.Round}");
        Display($"Current character: {_game.CurrentCharacter.Name}");
    }

    private void GameHistory(ParsedCommand command)
    {
        if (_game is null)
        {
            Display("No active game.");
            return;
        }

        Display("=== TURN HISTORY ===");

        foreach (var turn in _game.History)
            Display(turn.ToString());

        Display($"Total turns: {_game.History.Count}");
    }

    private void ExecuteGameAction(
        string action, ParsedCommand command)
    {
        if (_game is null)
        {
            Display("No active game. Use start.");
            return;
        }

        if (_game.IsFinished)
        {
            Display("Game is finished.");
            return;
        }

        Character? target = null;

        if (action == "attack" || action == "ability")
        {
            if (command.Arguments.Count == 0)
            {
                Display($"Usage: {action} character-id");
                return;
            }

            var id = command.Arguments[0];

            target = _game.Participants.FirstOrDefault(c =>
                string.Equals(c.Id, id,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Name, id,
                    StringComparison.OrdinalIgnoreCase));

            if (target is null)
            {
                Display("Character not found.");
                return;
            }
        }

        if (!_game.PerformAction(action, target))
        {
            Display("Action rejected.");
            return;
        }

        Display("Action completed.");
        GameStatus(command);
    }

    private void SaveGameSession(ParsedCommand command)
    {
        if (_game is null)
        {
            Display("No active game to save.");
            return;
        }

        try
        {
            _sessionStorage.Save(
                SessionFile, _game.ExportState());

            Display("Game session saved successfully.");
        }
        catch (Exception ex)
        {
            Display($"Save error: {ex.Message}");
        }
    }

    private void LoadGameSession(ParsedCommand command)
    {
        try
        {
            var state = _sessionStorage.LoadWithRecovery(
                SessionFile, out bool recovered);

            if (recovered)
                Display("Game session recovered from backup.");

            if (state is null)
            {
                Display("Saved game session not found.");
                return;
            }

            if (state.Characters.Count < 2)
            {
                Display("Invalid game session.");
                return;
            }

            var restored = new Game(new Logger(Display));
            restored.RestoreState(state);

            if (!restored.IsFinished &&
                restored.CurrentCharacter is null)
            {
                Display("Invalid turn queue.");
                return;
            }

            _game = restored;

            Display("Game session loaded successfully.");
            GameStatus(command);
        }
        catch (Exception ex)
        {
            Display($"Load error: {ex.Message}");
        }
    }

    private void Refresh(ParsedCommand command)
    {
        _catalog = _apiClient.GetCharactersAsync().GetAwaiter().GetResult();
        Display($"Catalog updated: {_catalog.Length} API characters.");
    }

    private void ListCatalog(ParsedCommand command)
    {
        if (_catalog.Length == 0) Display("Use refresh to download the API catalog.");
        var entries = _catalog.Select(id => $"[API] {id}")
            .Concat(_characters.Select(c => $"[Local] {c.Id} | {c.Name}"));
        Display(new CharacterListRenderer().Render(entries));
    }

    private void Info(ParsedCommand command)
    {
        if (command.Arguments.Count == 0) { Display("Usage: info character-id"); return; }
        var id = command.Arguments[0];
        var local = _characters.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase)
            || c.Name.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (local != null)
        {
            Display(_renderer.Render(local));
            Display("Artwork: " + (string.IsNullOrWhiteSpace(local.ArtworkUrl) ? "not specified" : local.ArtworkUrl));
            return;
        }
        var dto = _apiClient.GetCharacterAsync(id).GetAwaiter().GetResult();
        Display($"Name: {dto.Name}\nElement: {dto.Vision}\nRarity: {dto.Rarity}\nWeapon: {dto.Weapon}\nNation: {dto.Nation}\n{dto.Description}");
        Display("Artwork: " + ArtworkLink(id));
    }

    private static string ArtworkLink(string id) =>
        "https://github.com/genshindev/api/tree/master/assets/images/characters/" + Uri.EscapeDataString(id);

    private void ListApiCharacters(ParsedCommand command)
{
    var characters = _apiClient.GetCharactersAsync()
        .GetAwaiter().GetResult();

    Display("=== API CHARACTERS ===");

    foreach (var character in characters)
    {
        Display(character);
    }
}

private void ListApiWeapons(ParsedCommand command)
{
    var weapons = _apiClient.GetWeaponsAsync()
        .GetAwaiter().GetResult();

    Display("=== API WEAPONS ===");

    foreach (var weapon in weapons)
    {
        Display(weapon);
    }
}

private void CreateApiCharacter(ParsedCommand command)
{
    if (command.Arguments.Count == 0)
    {
        Display("Usage: create-api character-id");
        return;
    }

    string id = command.Arguments[0];

    var dto = _apiClient.GetCharacterAsync(id)
        .GetAwaiter().GetResult();

    var character = GenshinCharacterMapper.Map(dto);

    if (_characters.Any(c => string.Equals(
        c.Name, character.Name,
        StringComparison.OrdinalIgnoreCase)))
    {
        Display("Character already exists.");
        return;
    }

    character.ArtworkUrl = ArtworkLink(id);
    _characters.Add(character);

    Display($"Character {character.Name} created from API.");
    Display(_renderer.Render(character));
}

private void EquipApiWeapon(ParsedCommand command)
{
    if (command.Arguments.Count < 2)
    {
        Display("Usage: equip character-id weapon-id");
        return;
    }

    string characterId = command.Arguments[0];
    string weaponId = command.Arguments[1];

    var character = _characters.FirstOrDefault(c =>
        string.Equals(c.Name, characterId,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(c.Id, characterId,
            StringComparison.OrdinalIgnoreCase));

    if (character == null)
    {
        Display("Character not found.");
        return;
    }

    var dto = _apiClient.GetWeaponAsync(weaponId)
        .GetAwaiter().GetResult();

    var item = GenshinWeaponMapper.Map(dto);

    if (character.Equipment.Any(i =>
        string.Equals(i.Name, item.Name,
            StringComparison.OrdinalIgnoreCase)))
    {
        Display("Item already equipped.");
        return;
    }

    _items.Add(item);
    character.Equip(item);

    Display(_renderer.Render(character));
}

private void ShowCharacter(ParsedCommand command)
{
    if (command.Arguments.Count == 0)
    {
        Display("Usage: show character-id");
        return;
    }

    string id = command.Arguments[0];

    var character = _characters.FirstOrDefault(c =>
        string.Equals(c.Name, id,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(c.Id, id,
            StringComparison.OrdinalIgnoreCase));

    if (character == null)
    {
        Display("Character not found.");
        return;
    }

    Display(_renderer.Render(character));
}


    private void Create(ParsedCommand command)
{
    if (command.Arguments.Count == 0)
    {
        command.Arguments.Add("char");
    }

    string type = command.Arguments[0].ToLowerInvariant();

    if (type != "char" && type != "item" && type != "ability")
    {
        Display("Unknown object type.");
        return;
    }

    Console.Write("Name: ");
    string name = Console.ReadLine() ?? "";

    Console.Write("ID: ");
    string id = Console.ReadLine() ?? "";

    if (string.IsNullOrWhiteSpace(name) ||
        string.IsNullOrWhiteSpace(id))
    {
        Display("Name and ID are required.");
        return;
    }

    if (_characters.Any(c => c.Id.Equals(id,
            StringComparison.OrdinalIgnoreCase)) ||
        _items.Any(i => i.Id.Equals(id,
            StringComparison.OrdinalIgnoreCase)) ||
        _abilities.Any(a => a.Id.Equals(id,
            StringComparison.OrdinalIgnoreCase)))
    {
        Display("ID already exists.");
        return;
    }

    switch (type)
    {
        case "char":
            Console.Write("Character type (warrior/mage): ");
            string charType = (Console.ReadLine() ?? "")
                .ToLowerInvariant();

            if (charType == "warrior")
                _characters.Add(new Warrior(name) { Id = id });
            else if (charType == "mage")
                _characters.Add(new Mage(name) { Id = id });
            else
            {
                Display("Unknown character type.");
                return;
            }

            Console.Write("Artwork URL (optional): ");
            _characters[^1].ArtworkUrl = Console.ReadLine() ?? "";
            Display("Character created. Use save to persist it.");
            break;

        case "item":
            Console.Write("Health bonus: ");
            bool validHealth = int.TryParse(
                Console.ReadLine(), out int health);

            Console.Write("Armor bonus: ");
            bool validArmor = int.TryParse(
                Console.ReadLine(), out int armor);

            Console.Write("Attack bonus: ");
            bool validAttack = int.TryParse(
                Console.ReadLine(), out int attack);

            if (!validHealth || !validArmor || !validAttack ||
                health < 0 || armor < 0 || attack < 0)
            {
                Display("Invalid bonus value.");
                return;
            }

            _items.Add(new Item(name, health, armor, attack)
            {
                Id = id
            });

            Display("Item created.");
            break;

        case "ability":
    Console.Write("Description: ");
    string description = Console.ReadLine() ?? "";

    Console.Write("Ability type (special/heal): ");
    string abilityType = (Console.ReadLine() ?? "")
        .ToLowerInvariant();

    Action<Character, Character> effect;

    switch (abilityType)
    {
        case "special":
            effect = (actor, target) =>
                actor.UseAbility(target);
            break;

        case "heal":
            effect = (actor, target) =>
                target.Heal(25);
            break;

        default:
            Display("Unknown ability type.");
            return;
    }

    _abilities.Add(new Ability(
    id, name, description, effect, abilityType));

    Display("Ability created.");
    break;
    }
}

    private void Add(ParsedCommand command)
{
    if (!command.Options.TryGetValue("char_id", out var charId) ||
        !command.Options.TryGetValue("id", out var objectId))
    {
        Display("Usage: add --char_id character --id object");
        return;
    }

    var character = _characters.FirstOrDefault(c =>
        string.Equals(c.Id, charId,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(c.Name, charId,
            StringComparison.OrdinalIgnoreCase));

    if (character == null)
    {
        Display("Character not found.");
        return;
    }

    var item = _items.FirstOrDefault(i =>
        string.Equals(i.Id, objectId,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(i.Name, objectId,
            StringComparison.OrdinalIgnoreCase));

    if (item != null)
    {
        if (character.Equipment.Any(i => i.Id == item.Id))
        {
            Display("Item already equipped.");
            return;
        }

        character.Equip(item);
        return;
    }

    var ability = _abilities.FirstOrDefault(a =>
        string.Equals(a.Id, objectId,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a.Name, objectId,
            StringComparison.OrdinalIgnoreCase));

    if (ability != null)
    {
        character.AddAbility(ability);
        return;
    }

    Display("Item or ability not found.");
}

    private void Act(ParsedCommand command)
{
    if (command.Arguments.Count < 3)
    {
        Display(
            "Usage: act attack|heal|ability actor target");
        return;
    }

    string action = command.Arguments[0].ToLowerInvariant();
    string actorId = command.Arguments[1];
    string targetId = command.Arguments[2];

    var actor = _mediator.Find(_characters, actorId);
    var target = _mediator.Find(_characters, targetId);

    if (actor == null || target == null)
    {
        Display("Character not found.");
        return;
    }

    switch (action)
    {
        case "attack":
            _mediator.Attack(actor, target);
            break;

        case "heal":
            _mediator.Heal(target);
            break;

        case "ability":
    if (!command.Options.TryGetValue("id", out var id))
    {
        Console.Write("Ability ID or name: ");
        id = Console.ReadLine() ?? "";
    }

    var ability = actor.Abilities.FirstOrDefault(a =>
        string.Equals(a.Id, id,
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a.Name, id,
            StringComparison.OrdinalIgnoreCase));

    if (ability == null)
    {
        Display("Ability not found.");
        return;
    }

    if (!actor.IsAlive)
    {
        Display("Character is not alive.");
        return;
    }

    Display($"Using {ability.Name}.");
    _mediator.UseAbility(ability, actor, target);
    break;

        default:
            Display("Unknown action.");
            break;
    }
}

   private void Ls(ParsedCommand command)
{
    if (command.Arguments.Count == 0)
    {
        Display("Usage: ls char|item|ability [--id value]");
        return;
    }

    string type = command.Arguments[0].ToLowerInvariant();
    bool detailed = command.Options.TryGetValue("id", out var id);
    bool found = false;

    bool Matches(string objectId, string name)
    {
        return !detailed ||
            string.Equals(objectId, id,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, id,
                StringComparison.OrdinalIgnoreCase);
    }

    switch (type)
    {
        case "char":
            foreach (var character in _characters)
            {
                if (!Matches(character.Id, character.Name))
                    continue;

                found = true;

                Display(
                    $"{character.Id}: {character.Name} " +
                    $"HP: {character.Health}/{character.MaxHealth}");

                if (detailed)
                {
                    Display($"Type: {character.GetType().Name}");
                    Display($"Armor: {character.Armor}");
                    Display($"Attack: {character.AttackPower}");
                    Display($"Alive: {character.IsAlive}");

                    Display("Equipment: " +
                        string.Join(", ", character.Equipment
                            .Select(i => i.Name)));

                    Display("Abilities: " +
                        string.Join(", ", character.Abilities
                            .Select(a => a.Name)));
                }
            }
            break;

        case "item":
            foreach (var item in _items)
            {
                if (!Matches(item.Id, item.Name))
                    continue;

                found = true;

                Display($"{item.Id}: {item.Name}");

                var owners = _characters
                    .Where(c => c.Equipment.Any(i => i.Id == item.Id))
                    .Select(c => c.Name);

                Display("Used by: " +
                    string.Join(", ", owners.DefaultIfEmpty("None")));

                if (detailed)
                {
                    Display($"Health bonus: {item.HealthBonus}");
                    Display($"Armor bonus: {item.ArmorBonus}");
                    Display($"Attack bonus: {item.AttackBonus}");
                }
            }
            break;

        case "ability":
            foreach (var ability in _abilities)
            {
                if (!Matches(ability.Id, ability.Name))
                    continue;

                found = true;

                Display($"{ability.Id}: {ability.Name}");

                var owners = _characters
                    .Where(c => c.Abilities.Any(a => a.Id == ability.Id))
                    .Select(c => c.Name);

                Display("Used by: " +
                    string.Join(", ", owners.DefaultIfEmpty("None")));

                if (detailed)
                {
                    Display(
                        $"Description: {ability.Description}");
                }
            }
            break;

        default:
            Display("Unknown object type.");
            return;
    }

    if (!found)
        Display("No objects found.");
}
private void Save(ParsedCommand command)
{
    try
    {
        var state = new GameStateModel
        {
            Characters = _characters
                .Select(c => c.CreateMemento().ToModel()).ToList(),

            Items = _items.ToList(),

            Abilities = _abilities
                .Select(a => a.ToModel()).ToList()
        };

        _repository = new Repository<GameStateModel>();

        _repository.Add("game", state);

        _storage.Save(SaveFile, _repository);

        Display("Game state saved successfully.");
    }
    catch (Exception ex)
    {
        Display("Save error: " + ex.Message);
    }
}
    

private void Load(ParsedCommand command)
{
    try
    {
        if (!File.Exists(SaveFile) && !File.Exists(SaveFile + ".bak"))
        {
            Display("Saved game not found.");
            return;
        }

        var repository = _storage.LoadWithRecovery(
            SaveFile, out bool recovered);

        if (repository is null)
        {
            Display("Saved game not found.");
            return;
        }

        _repository = repository;

        if (recovered)
            Display("Character catalog recovered from backup.");

        var state = _repository.Get("game");

        if (state == null)
        {
            Display("Game state not found.");
            return;
        }

        var restored = state.Characters
            .Select(model => CharacterMapper.FromModel(
                model, new Logger(_displayer)))
            .ToList();

        var restoredAbilities = state.Abilities
            .Select(a => Ability.FromModel(a))
            .ToList();

        _characters.Clear();
        _characters.AddRange(restored);

        _items.Clear();
        _items.AddRange(state.Items);

        _abilities.Clear();
        _abilities.AddRange(restoredAbilities);

        Display("Game state loaded successfully.");
    }
    catch (Exception ex)
    {
        Display("Load error: " + ex.Message);
    }
}
    }
