using Avalonia.Controls;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins.Abstractions.Ui;

public interface INativePluginUiEnvironment : INativePluginEnvironment
{
    Task<TResult> ShowModalAsync<TResult>(Func<Action<TResult>, Control> contentFactory);

    IDisposable BeginModalBatch(Control header);
}
