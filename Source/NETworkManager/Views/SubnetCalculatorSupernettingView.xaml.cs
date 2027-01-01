using NETworkManager.Controls;

namespace NETworkManager.Views;

public partial class SubnetCalculatorSupernettingView
{
    public SubnetCalculatorSupernettingView()
    {
        InitializeComponent();

        // Invalid subnet: it is not kept when the mode is changed
        InputErrorTracker.Track(this);
    }
}