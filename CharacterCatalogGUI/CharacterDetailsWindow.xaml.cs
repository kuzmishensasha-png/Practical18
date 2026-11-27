using System.Windows;
using Practical1.CLI.Catalog;

namespace CharacterCatalogGUI;

public partial class CharacterDetailsWindow : Window
{
    public CharacterDetailsWindow(CatalogCharacter character)
    {
        InitializeComponent();
        DataContext = character;
    }
}
