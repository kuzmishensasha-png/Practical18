using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using Practical1.CLI.Catalog;
using Practical1.GameSystem;

namespace CharacterCatalogGUI;

public partial class BattleWindow : Window
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly List<CatalogCharacter> characters;
    private readonly TurnBasedBattle battle = new();

    public BattleWindow(List<CatalogCharacter> availableCharacters)
    {
        InitializeComponent();

        characters = availableCharacters;
        FirstCharacterBox.ItemsSource = characters;
        SecondCharacterBox.ItemsSource = characters;

        if (characters.Count > 0)
            FirstCharacterBox.SelectedIndex = 0;

        if (characters.Count > 1)
            SecondCharacterBox.SelectedIndex = 1;

        RefreshView();
    }

    private static int GetStat(CatalogCharacter character, string name, int fallback)
    {
        var stat = character.BaseStats.FirstOrDefault(item =>
            item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (stat is null || !double.IsFinite(stat.BaseValue) || stat.BaseValue <= 0)
            return fallback;

        return Math.Max(1, (int)Math.Round(stat.BaseValue));
    }

    private static BattleFighter CreateFighter(CatalogCharacter character)
    {
        int health = GetStat(character, "HP", 1000 + character.Rarity * 200);
        int attack = GetStat(character, "ATK", 20 + character.Rarity * 5);
        int defense = GetStat(character, "DEF", 50 + character.Rarity * 10);

        return new BattleFighter
        {
            Id = character.Id,
            Name = character.Name,
            Type = character.Weapon.Equals("Catalyst", StringComparison.OrdinalIgnoreCase)
                ? "mage"
                : "warrior",
            MaxHealth = health,
            Health = health,
            Damage = attack,
            Armor = defense,
            Resist = 20,
            Speed = 100 + Math.Max(0, character.Rarity - 1) * 5
        };
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        if (FirstCharacterBox.SelectedItem is not CatalogCharacter first
            || SecondCharacterBox.SelectedItem is not CatalogCharacter second)
        {
            MessageBox.Show("Оберіть двох персонажів.");
            return;
        }

        if (first.Id.Equals(second.Id, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Оберіть двох різних персонажів.");
            return;
        }

        try
        {
            battle.Reset();
            battle.Add(CreateFighter(first));
            battle.Add(CreateFighter(second));
            battle.Start();

            HistoryBox.Clear();
            AppendHistory("Бій розпочато.");

            foreach (string line in battle.History)
                AppendHistory(line);

            RefreshView();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(
                ex.Message,
                "Не вдалося почати бій",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private string? GetTargetId()
    {
        BattleFighter? current = battle.Current;
        if (current is null)
            return null;

        return battle.Fighters.FirstOrDefault(fighter =>
            !fighter.Id.Equals(current.Id, StringComparison.OrdinalIgnoreCase)
            && fighter.Health > 0)?.Id;
    }

    private void RunAction(Action action)
    {
        try
        {
            if (!battle.Started)
                throw new InvalidOperationException("Спочатку розпочніть бій.");

            if (battle.Finished)
                throw new InvalidOperationException("Бій уже завершено.");

            int previousHistoryCount = battle.History.Count;
            action();

            foreach (string line in battle.History.Skip(previousHistoryCount))
                AppendHistory(line);

            RefreshView();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(
                ex.Message,
                "Дія неможлива",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void Attack_Click(object sender, RoutedEventArgs e) =>
        RunAction(() => battle.Attack(
            GetTargetId() ?? throw new InvalidOperationException("Немає доступної цілі.")));

    private void Magic_Click(object sender, RoutedEventArgs e) =>
        RunAction(() => battle.Magic(
            GetTargetId() ?? throw new InvalidOperationException("Немає доступної цілі.")));

    private void Defend_Click(object sender, RoutedEventArgs e) => RunAction(battle.Defend);

    private void Heal_Click(object sender, RoutedEventArgs e) => RunAction(() => battle.Heal(30));

    private void RefreshView()
    {
        RoundText.Text = $"Раунд: {(battle.Started ? battle.Round.ToString() : "—")}";
        CurrentTurnText.Text = battle.Finished
            ? "Бій завершено"
            : battle.Current is { } current
                ? $"Поточний хід: {current.Name} ({current.Type})"
                : "Поточний хід: бій не розпочато";

        FightersList.ItemsSource = battle.Fighters.Select(fighter => new FighterView
        {
            Name = fighter.Name,
            Health = fighter.Health,
            MaxHealth = fighter.MaxHealth,
            HealthText = $"HP: {fighter.Health}/{fighter.MaxHealth} | ATK: {fighter.Damage} | " +
                $"DEF: {fighter.Armor} | RES: {fighter.Resist}% | SPD: {fighter.Speed}"
        }).ToList();

        bool canAct = battle.Started && !battle.Finished;
        bool canChooseCharacters = !canAct;

        FirstCharacterBox.IsEnabled = canChooseCharacters;
        SecondCharacterBox.IsEnabled = canChooseCharacters;
        StartButton.IsEnabled = canChooseCharacters;
        AttackButton.IsEnabled = canAct;
        MagicButton.IsEnabled = canAct
            && battle.Current?.Type.Equals("mage", StringComparison.OrdinalIgnoreCase) == true;
        DefendButton.IsEnabled = canAct;
        HealButton.IsEnabled = canAct;
        SaveButton.IsEnabled = battle.Started;
    }

    private void AppendHistory(string line)
    {
        HistoryBox.AppendText(line + Environment.NewLine);
        HistoryBox.ScrollToEnd();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!battle.Started)
        {
            MessageBox.Show("Немає гри для збереження.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "Файл збереження (*.json)|*.json",
            FileName = "battle-save.json"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            string json = JsonSerializer.Serialize(battle.Save(), JsonOptions);
            File.WriteAllText(dialog.FileName, json);
            MessageBox.Show("Гру збережено.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Помилка збереження: {ex.Message}");
        }
    }

    private void Load_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Файл збереження (*.json)|*.json"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            string json = File.ReadAllText(dialog.FileName);
            BattleSaveData state = JsonSerializer.Deserialize<BattleSaveData>(json, JsonOptions)
                ?? throw new JsonException("Файл збереження порожній.");

            battle.Load(state);
            HistoryBox.Clear();

            foreach (string line in battle.History)
                AppendHistory(line);

            RefreshView();
            MessageBox.Show("Збережену гру завантажено.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException)
        {
            MessageBox.Show(
                $"Не вдалося завантажити гру: {ex.Message}",
                "Помилка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private sealed class FighterView
    {
        public string Name { get; set; } = "";
        public int Health { get; set; }
        public int MaxHealth { get; set; }
        public string HealthText { get; set; } = "";
    }
}
