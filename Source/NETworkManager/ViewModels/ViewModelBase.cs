using System.Windows.Input;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public abstract class ViewModelBase : PropertyChangedBase
{
    public ICommand CopyDataToClipboardCommand => new RelayCommand(CopyDataToClipboardAction);

    private static void CopyDataToClipboardAction(object data)
    {
        // E.g. a value that isn't known yet
        if (data == null)
            return;

        ClipboardHelper.SetClipboard(data.ToString());
    }
}