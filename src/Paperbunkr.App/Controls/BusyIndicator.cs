using Avalonia;
using Avalonia.Controls.Primitives;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Controls;

public class BusyIndicator : TemplatedControl
{
    public static readonly StyledProperty<ActivityJob?> JobProperty =
        AvaloniaProperty.Register<BusyIndicator, ActivityJob?>(nameof(Job));

    public ActivityJob? Job
    {
        get => GetValue(JobProperty);
        set => SetValue(JobProperty, value);
    }
}
