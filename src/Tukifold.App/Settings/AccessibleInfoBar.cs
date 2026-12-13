using System.Windows;
using System.Windows.Automation.Peers;
using Wpf.Ui.Controls;

namespace Tukifold.App.Settings;

/// <summary>
/// WPF-UI's <see cref="InfoBar"/> with an automation peer. The stock control has none and the text blocks of its
/// template are not control elements, so screen readers saw only the icon (#18, RNF-08). The peer is a Text element
/// named after <see cref="InfoBar.Title"/>, with <see cref="InfoBar.Message"/> as its help text.
/// </summary>
internal sealed class AccessibleInfoBar : InfoBar
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(AccessibleInfoBar owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(InfoBar);

        protected override string GetNameCore()
        {
            string name = base.GetNameCore();
            return name.Length > 0 ? name : owner.Title ?? string.Empty;
        }

        protected override string GetHelpTextCore()
        {
            string help = base.GetHelpTextCore();
            return help.Length > 0 ? help : owner.Message ?? string.Empty;
        }

        protected override bool IsOffscreenCore() => owner.Visibility != Visibility.Visible || !owner.IsOpen;
    }
}
