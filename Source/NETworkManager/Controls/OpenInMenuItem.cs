using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.RDAP;
using NETworkManager.Navigation;
using NETworkManager.Settings;

namespace NETworkManager.Controls;

/// <summary>
///     "Open in" submenu of a context menu: opens the host of a result (<see cref="Target" />) in another tool. The
///     tools come from <see cref="OpenInTarget.Applications" /> (without the tool itself, see <see cref="Source" />),
///     entries without a value for the result are disabled. Usage:
///     <c>&lt;controls:OpenInMenuItem Source="IPScanner" Target="{Binding SelectedResult.OpenInTarget}" /&gt;</c>.
/// </summary>
public sealed class OpenInMenuItem : MenuItem
{
    /// <summary>
    ///     Tool that shows the menu (not shown in the menu).
    /// </summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source),
        typeof(ApplicationName), typeof(OpenInMenuItem), new PropertyMetadata(ApplicationName.None));

    /// <summary>
    ///     Host to open. Read again when the submenu opens (e.g. a hostname resolved later).
    /// </summary>
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(nameof(Target),
        typeof(OpenInTarget), typeof(OpenInMenuItem), new PropertyMetadata(null));

    public OpenInMenuItem()
    {
        // The implicit style applies to the exact type only
        SetResourceReference(StyleProperty, typeof(MenuItem));

        Header = Strings.OpenIn;
        Icon = CreateIcon(new LucideIcon { Kind = LucideIconKind.ExternalLink });

        foreach (var application in OpenInTarget.Applications)
        {
            if (application == OpenInTarget.FirstRemoteApplication)
                Items.Add(new Separator());

            var values = OpenInTarget.GetValues(application);

            var item = CreateItem(ResourceTranslator.Translate(ResourceIdentifier.ApplicationName, application),
                application, values.Count == 1 ? values[0] : null);

            if (values.Count > 1)
                foreach (var value in values)
                    item.Items.Add(CreateItem(GetHeader(value), application, value, false));

            Items.Add(item);
        }

        SubmenuOpened += OnSubmenuOpened;
        AddHandler(ClickEvent, new RoutedEventHandler(OnItemClick));
    }

    public ApplicationName Source
    {
        get => (ApplicationName)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public OpenInTarget Target
    {
        get => (OpenInTarget)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>
    ///     Entry of the menu: the tool and the value it gets (null for a submenu).
    /// </summary>
    private sealed record Entry(ApplicationName Application, OpenInValue? Value);

    private static MenuItem CreateItem(string header, ApplicationName application, OpenInValue? value,
        bool hasIcon = true)
    {
        return new MenuItem
        {
            Header = header,
            Tag = new Entry(application, value),
            Icon = hasIcon ? CreateIcon(ApplicationIconManager.GetIcon(application)) : null
        };
    }

    private static Rectangle CreateIcon(Visual visual)
    {
        var rectangle = new Rectangle
        {
            Width = 16,
            Height = 16,
            OpacityMask = new VisualBrush(visual) { Stretch = Stretch.Uniform }
        };

        rectangle.SetResourceReference(Shape.FillProperty, "MahApps.Brushes.Gray3");

        return rectangle;
    }

    private static string GetHeader(OpenInValue value)
    {
        return value switch
        {
            OpenInValue.IPAddress => Strings.IPAddress,
            OpenInValue.Hostname => Strings.Hostname,
            _ => Strings.ASN
        };
    }

    private void OnSubmenuOpened(object sender, RoutedEventArgs e)
    {
        // Also raised by the submenus (DNS Lookup, RDAP)
        if (!Equals(e.OriginalSource, this))
            return;

        // The target may be a computed property without change notification
        GetBindingExpression(TargetProperty)?.UpdateTarget();

        var target = Target;

        // Hidden tools can't be opened (see MainWindow)
        var hiddenApplications = SettingsManager.Current.General_ApplicationList.Where(x => !x.IsVisible)
            .Select(x => x.Name).ToHashSet();

        foreach (var item in Items.OfType<MenuItem>())
        {
            var entry = (Entry)item.Tag;

            item.Visibility = OpenInTarget.IsShown(entry.Application, Source) &&
                              !hiddenApplications.Contains(entry.Application)
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (entry.Value != null)
            {
                item.IsEnabled = target?.GetValue(entry.Application, entry.Value.Value) != null;
                continue;
            }

            foreach (var subItem in item.Items.OfType<MenuItem>())
            {
                var subEntry = (Entry)subItem.Tag;
                var hasValue = target?.GetValue(subEntry.Application, subEntry.Value!.Value) != null;

                subItem.IsEnabled = hasValue;

                // Only results with an AS number (e.g. a hop of the Traceroute) have it
                if (subEntry.Value == OpenInValue.ASN)
                    subItem.Visibility = hasValue ? Visibility.Visible : Visibility.Collapsed;
            }

            item.IsEnabled = item.Items.OfType<MenuItem>().Any(x => x.IsEnabled);
        }

        // Separator of the remote tools: hidden with them
        foreach (var separator in Items.OfType<Separator>())
        {
            var index = Items.IndexOf(separator);

            separator.Visibility = Items.Cast<object>().Skip(index + 1).OfType<MenuItem>()
                .Any(x => x.Visibility == Visibility.Visible)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not MenuItem { Tag: Entry { Value: { } value } entry } || Target is not { } target ||
            target.GetValue(entry.Application, value) is not { } host)
            return;

        NavigationManager.Open(entry.Application switch
        {
            ApplicationName.RDAP when value == OpenInValue.ASN => new RDAPRequest
                { Target = host, QueryType = RDAPQueryType.ASN },
            ApplicationName.PortScanner when target.Port != null => new PortScannerRequest
                { Target = host, Ports = target.Port.Value.ToString(CultureInfo.InvariantCulture) },
            _ => new ApplicationRequest(entry.Application) { Target = host }
        });
    }
}
