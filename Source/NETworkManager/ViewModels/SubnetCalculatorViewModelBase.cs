namespace NETworkManager.ViewModels;

/// <summary>
///     Base class for the view models of the modes of the Subnet Calculator.
/// </summary>
public abstract class SubnetCalculatorViewModelBase : ViewModelBase
{
    public bool IsRunning
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsResultVisible
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the header of the tab for the calculated result, null if nothing was calculated yet.
    /// </summary>
    public string TabHeader
    {
        get;
        protected set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }
}
