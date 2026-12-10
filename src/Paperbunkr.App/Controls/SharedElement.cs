using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.VisualTree;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Controls;

public static class SharedElement
{
    public static readonly AttachedProperty<string?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Visual, string?>("Key", typeof(SharedElement));

    public static readonly AttachedProperty<IImage?> ImageSourceProperty =
        AvaloniaProperty.RegisterAttached<Visual, IImage?>("ImageSource", typeof(SharedElement));

    public static string? GetKey(Visual element) => element.GetValue(KeyProperty);
    public static void SetKey(Visual element, string? value) => element.SetValue(KeyProperty, value);

    public static IImage? GetImageSource(Visual element) => element.GetValue(ImageSourceProperty);
    public static void SetImageSource(Visual element, IImage? value) => element.SetValue(ImageSourceProperty, value);

    private static readonly ConditionalWeakTable<Visual, Subscription> Subscriptions = new();

    private sealed class Subscription
    {
        public string? RegisteredKey;
    }

    static SharedElement()
    {
        KeyProperty.Changed.AddClassHandler<Visual>(OnKeyChanged);
        RouteHost.IsScreenShowingProperty.Changed.AddClassHandler<Visual>(OnScreenShowingChanged);
    }

    private static void OnScreenShowingChanged(Visual element, AvaloniaPropertyChangedEventArgs e)
    {
        if (!Subscriptions.TryGetValue(element, out var subscription) || !element.IsAttachedToVisualTree())
        {
            return;
        }

        if (e.GetNewValue<bool>())
        {
            if (GetKey(element) is { } key)
            {
                SharedElementTransitionService.Shared.Register(key, element, () => GetImageSource(element));
                subscription.RegisteredKey = key;
            }
        }
        else if (subscription.RegisteredKey is { } registered)
        {
            SharedElementTransitionService.Shared.Unregister(registered, element);
            subscription.RegisteredKey = null;
        }
    }

    private static void OnKeyChanged(Visual element, AvaloniaPropertyChangedEventArgs e)
    {
        if (Subscriptions.TryGetValue(element, out var subscription))
        {
            if (subscription.RegisteredKey is { } oldKey && element.IsAttachedToVisualTree())
            {
                SharedElementTransitionService.Shared.Unregister(oldKey, element);
                subscription.RegisteredKey = null;

                if (e.GetNewValue<string?>() is { } newKey && RouteHost.GetIsScreenShowing(element))
                {
                    SharedElementTransitionService.Shared.Register(newKey, element, () => GetImageSource(element));
                    subscription.RegisteredKey = newKey;
                }
            }

            return;
        }

        subscription = new Subscription();
        Subscriptions.Add(element, subscription);

        element.AttachedToVisualTree += (_, _) =>
        {
            if (GetKey(element) is { } key && RouteHost.GetIsScreenShowing(element))
            {
                SharedElementTransitionService.Shared.Register(key, element, () => GetImageSource(element));
                subscription.RegisteredKey = key;
            }
        };

        element.DetachedFromVisualTree += (_, _) =>
        {
            if (subscription.RegisteredKey is { } key)
            {
                SharedElementTransitionService.Shared.Unregister(key, element);
                subscription.RegisteredKey = null;
            }
        };

        if (element.IsAttachedToVisualTree() && RouteHost.GetIsScreenShowing(element) && e.GetNewValue<string?>() is { } initialKey)
        {
            SharedElementTransitionService.Shared.Register(initialKey, element, () => GetImageSource(element));
            subscription.RegisteredKey = initialKey;
        }
    }
}
