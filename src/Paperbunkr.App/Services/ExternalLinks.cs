using System;
using System.Diagnostics;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Services;

public static class ExternalLinks
{
    public static ICommand OpenWebCommand { get; } = new RelayCommand<string?>(target => TryOpenWeb(target));

    public static bool TryOpenWeb(string? target)
    {
        if (LinkTargetResolver.Resolve(target) != LinkTargetKind.Web)
        {
            return false;
        }

        return TryShellOpen(target!.Trim());
    }

    public static bool TryShellOpen(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
