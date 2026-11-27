using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Practical1.CLI.Catalog;
using Practical1.Infra.Data;
using Practical1.Infra.Images;
using Practical1.Infra.Remote;

namespace CharacterCatalogGUI;

public partial class MainWindow : Window
{
    private readonly HttpClient httpClient;
    private readonly CharacterCatalog catalog;
    private readonly CharacterPortraitCache portraits;
    private readonly string catalogFile = Path.Combine(AppContext.BaseDirectory, "characters.json");

    public MainWindow()
    {
        InitializeComponent();

        httpClient = new HttpClient
        {
            BaseAddress = new Uri("https://gi.yatta.moe/api/v2/"),
            Timeout = TimeSpan.FromSeconds(25)
        };

        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Practical1-Ambr/1.0");

        IGenshinApiClient api = new GenshinApiClient(httpClient);
        IDataStorage storage = new JsonDataStorage();

        catalog = new CharacterCatalog(api, storage);
        portraits = new CharacterPortraitCache(httpClient);

        try
        {
            if (catalog.Load(catalogFile))
                DisplayCharacters();
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Не вдалося завантажити збережений каталог: {ex.Message}", "Каталог",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DisplayCharacters()
    {
        CharactersList.ItemsSource = catalog.Characters;
    }

    private async Task LoadPortraits()
    {
        using SemaphoreSlim semaphore = new(6);

        Task[] tasks = catalog.Characters.Select(async character =>
        {
            await semaphore.WaitAsync();
            try
            {
                await LoadPortraitAsync(character);
            }
            finally
            {
                semaphore.Release();
            }
        }).ToArray();

        await Task.WhenAll(tasks);
        CharactersList.Items.Refresh();
    }

    private async Task LoadPortraitAsync(CatalogCharacter character)
    {
        string imageUrl = character.ImageUrl;

        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? localUri) && localUri.IsFile)
        {
            if (File.Exists(imageUrl))
                return;

            imageUrl = character.ArtworkUrl;
        }

        if (string.IsNullOrWhiteSpace(imageUrl))
            imageUrl = character.ArtworkUrl;

        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? imageUri)
            || (imageUri.Scheme != Uri.UriSchemeHttp && imageUri.Scheme != Uri.UriSchemeHttps))
            return;

        try
        {
            string localPath = await portraits.GetOrDownloadAsync(character.Id, imageUrl);
            character.ImageUrl = localPath;
            character.LocalImagePath = localPath;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            string? cachedPath = portraits.GetCachedPath(character.Id, imageUrl);
            if (!string.IsNullOrWhiteSpace(cachedPath))
            {
                character.ImageUrl = cachedPath;
                character.LocalImagePath = cachedPath;
            }
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string query = SearchBox.Text.Trim();

        CharactersList.ItemsSource = catalog.Characters
            .Where(character => character.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;

        try
        {
            int count = await catalog.UpdateAsync();
            DisplayCharacters();
            await LoadPortraits();

            MessageBox.Show(
                $"Каталог оновлено. Кількість персонажів: {count}",
                "Оновлення",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Помилка під час оновлення: {ex.Message}",
                "Помилка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            catalog.Save(catalogFile);
            MessageBox.Show("Каталог успішно збережено!");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Не вдалося зберегти каталог: {ex.Message}", "Помилка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CreateCharacterButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CreateCharacterWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;

        try
        {
            catalog.CreateCustom(dialog.CharacterName, dialog.Description, dialog.Vision,
                dialog.Weapon, dialog.Rarity, dialog.ImageUrl);
            DisplayCharacters();
            catalog.Save(catalogFile);
            MessageBox.Show("Власного персонажа створено та збережено в каталозі.", "Готово",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "Не вдалося створити персонажа",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenGameButton_Click(object sender, RoutedEventArgs e)
    {
        if (catalog.Characters.Count < 2)
        {
            MessageBox.Show("Для гри потрібно щонайменше два персонажі. Оновіть каталог або створіть власних персонажів.",
                "Недостатньо персонажів", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        new BattleWindow(catalog.Characters.ToList()) { Owner = this }.ShowDialog();
    }

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!catalog.Load(catalogFile))
            {
                MessageBox.Show("Файл каталогу не знайдено або він порожній.", "Каталог",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DisplayCharacters();
            MessageBox.Show("Каталог успішно завантажено!", "Каталог",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Не вдалося завантажити каталог: {ex.Message}", "Помилка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void CharacterCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element ||
            element.DataContext is not CatalogCharacter character)
            return;

        try
        {
            CatalogCharacter? details = await catalog.FindAsync(character.Id);

            if (details == null)
            {
                MessageBox.Show("Не вдалося отримати інформацію про персонажа.");
                return;
            }

            if (Uri.TryCreate(details.ArtworkUrl, UriKind.Absolute, out Uri? artworkUri)
                && (artworkUri.Scheme == Uri.UriSchemeHttp || artworkUri.Scheme == Uri.UriSchemeHttps))
            {
                try
                {
                    details.LocalArtworkPath = await portraits.GetOrDownloadAsync(details.Id + "-artwork", details.ArtworkUrl);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                    or IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    details.LocalArtworkPath = null;
                }
            }
            else if (Uri.TryCreate(details.ImageUrl, UriKind.Absolute, out Uri? iconUri)
                && (iconUri.Scheme == Uri.UriSchemeHttp || iconUri.Scheme == Uri.UriSchemeHttps))
            {
                try
                {
                    details.LocalImagePath = await portraits.GetOrDownloadAsync(details.Id, details.ImageUrl);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                    or IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    details.LocalImagePath = null;
                }
            }

            CharacterDetailsWindow window = new CharacterDetailsWindow(details)
            {
                Owner = this
            };

            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Помилка завантаження профілю: {ex.Message}",
                "Помилка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
