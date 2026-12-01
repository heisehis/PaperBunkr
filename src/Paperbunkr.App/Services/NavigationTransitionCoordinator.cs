using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation.Easings;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Services;

public sealed class NavigationTransitionCoordinator
{
    private readonly ISharedElementTransitionService _service;
    private readonly Func<bool> _isReducedMotion;
    private readonly Func<TimeSpan> _flightDuration;
    private readonly Easing _easing;

    public NavigationTransitionCoordinator(
        ISharedElementTransitionService service,
        Func<bool> isReducedMotion,
        Func<TimeSpan> flightDuration,
        Easing easing)
    {
        _service = service;
        _isReducedMotion = isReducedMotion;
        _flightDuration = flightDuration;
        _easing = easing;
    }

    private CancellationTokenSource? _flight;

    public async Task RunAsync(string? sharedKey, Action swapContent)
    {
        _flight?.Cancel();
        _flight = null;
        _service.Cancel();

        if (_isReducedMotion() || !MotionPolicy.AllowsMotion(MotionRole.Travel))
        {
            swapContent();
            return;
        }

        if (sharedKey is not null)
        {
            _service.CaptureOutgoing(sharedKey);
        }

        swapContent();

        if (sharedKey is not null)
        {
            using var flight = new CancellationTokenSource();
            _flight = flight;
            try
            {
                await _service.FlyToIncomingAsync(sharedKey, _flightDuration(), _easing, flight.Token).ConfigureAwait(true);
            }
            finally
            {
                if (ReferenceEquals(_flight, flight))
                {
                    _flight = null;
                }
            }
        }
    }
}
