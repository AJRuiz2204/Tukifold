using System.Windows;

namespace Tukifold.App.Dialogs;

/// <summary>Asks for a folder name (create and rename, RF-01, RF-10). Accepts only non-blank names.</summary>
public partial class FolderNameDialog : Window
{
    /// <summary>Generous for a label; the file name is cut further by the sanitizer.</summary>
    public const int MaxNameLength = 100;

    private FolderNameDialog(string title, string initialName)
    {
        InitializeComponent();
        Title = title;
        NameBox.Text = initialName;

        NameBox.TextChanged += (_, _) => UpdateOkButton();
        OkButton.Click += (_, _) => Accept();
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };

        UpdateOkButton();
    }

    public string FolderName => NameBox.Text.Trim();

    /// <summary>Shows the dialog modally. Returns the trimmed name, or <see langword="null"/> if cancelled.</summary>
    /// <param name="owner">The Settings window when asked from there, so the dialog centers on it and stays on top.</param>
    public static string? Ask(string title, string initialName = "", Window? owner = null)
    {
        FolderNameDialog dialog = new(title, initialName);
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private void UpdateOkButton() => OkButton.IsEnabled = FolderName.Length > 0;

    private void Accept()
    {
        if (FolderName.Length == 0)
        {
            return;
        }

        DialogResult = true;
    }
}
