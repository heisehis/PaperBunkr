using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins.Theme;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrThemePlugin : IThemePlugin
{
    public string CurrentThemeKey
    {
        get
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.AppSettings.FirstOrDefault()?.ActiveThemeKey ?? ThemeService.DefaultThemeKey;
        }
    }
}
