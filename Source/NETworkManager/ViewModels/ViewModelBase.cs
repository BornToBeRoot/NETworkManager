using System.Windows.Input;
using NETworkManager.Utilities.WPF;
using NETworkManager.Utilities;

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