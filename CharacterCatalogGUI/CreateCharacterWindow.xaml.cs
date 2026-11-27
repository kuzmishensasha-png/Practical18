using System.Windows;
using System.Windows.Controls;

namespace CharacterCatalogGUI;

public partial class CreateCharacterWindow : Window
{
    public string CharacterName => NameBox.Text.Trim();
    public string Description => DescriptionBox.Text.Trim();
    public string Vision => (VisionBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
    public string Weapon => (WeaponBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
    public int Rarity => int.Parse((RarityBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "5");
    public string ImageUrl => ImageUrlBox.Text.Trim();

    public CreateCharacterWindow() => InitializeComponent();

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CharacterName) || string.IsNullOrWhiteSpace(Description))
        {
            MessageBox.Show("Заповніть ім'я та опис персонажа.", "Перевірка даних",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
