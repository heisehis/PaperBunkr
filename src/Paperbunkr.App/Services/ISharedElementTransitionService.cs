using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Services;

public interface ISharedElementTransitionService
{
    void RegisterOverlayHost(Canvas host);

    void Register(string key, Visual element, Func<IImage?> imageAccessor);

    void Unregister(string key, Visual element);

    void CaptureOutgoing(string key);

    Task<bool> FlyToIncomingAsync(string key, TimeSpan duration, Easing easing, CancellationToken cancellationToken);

    void Cancel();
}
