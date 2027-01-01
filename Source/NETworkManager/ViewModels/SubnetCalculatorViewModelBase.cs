namespace NETworkManager.ViewModels;

/// <summary>
///     Base class for the view models of the modes of the Subnet Calculator.
/// </summary>
public abstract class SubnetCalculatorViewModelBase : ViewModelBase, IHasInputError
{
    /// <summary>
    ///     Gets or sets the (first) subnet. It is kept when the mode is changed.
    /// </summary>
    public string Subnet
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
    ///     The input of the subnet is invalid or empty (set by the view): WPF doesn't pass invalid input to the view
    ///     model, <see cref="Subnet" /> is still the last valid value.
    /// </summary>
    public bool HasInputError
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

    /// <summary>
    ///     Replaces the input with the subnet of another mode.
    /// </summary>
    /// <param name="subnet">Subnet (e.g. 10.0.0.0/24).</param>
    public void ReplaceSubnet(string subnet)
    {
        Subnet = subnet;

        // Also for the same value: an invalid text in the input is replaced (it never reached the property)
        OnPropertyChanged(nameof(Subnet));
    }
}
