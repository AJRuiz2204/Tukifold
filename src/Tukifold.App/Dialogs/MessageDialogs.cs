using System.Windows;
using Tukifold.App.Services;

namespace Tukifold.App.Dialogs;

/// <summary>Standard Windows message boxes, owned by a Tukifold window when there is one so they stay on top of it.</summary>
internal static class MessageDialogs
{
    public static bool Confirm(string question, Window? owner = null) =>
        Show(owner, question, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static void ShowResult(FolderOperationResult result, Window? owner = null)
    {
        if (result.Message is null)
        {
            return;
        }

        MessageBoxImage image = !result.Succeeded ? MessageBoxImage.Error
            : result.IsInformation ? MessageBoxImage.Information
            : MessageBoxImage.Warning;
        Show(owner, result.Message, MessageBoxButton.OK, image, MessageBoxResult.OK);
    }

    private static MessageBoxResult Show(Window? owner, string text, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult defaultResult) =>
        owner is { IsVisible: true }
            ? MessageBox.Show(owner, text, "Tukifold", buttons, image, defaultResult)
            : MessageBox.Show(text, "Tukifold", buttons, image, defaultResult);
}
