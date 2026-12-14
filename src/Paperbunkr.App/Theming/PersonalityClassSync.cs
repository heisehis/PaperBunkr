using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Paperbunkr.App.Theming;

public static class PersonalityClassSync
{
    public static IDisposable Attach(Control target)
    {
        var applied = new HashSet<string>(StringComparer.Ordinal);

        void Apply(ThemePersonality personality)
        {
            foreach (string name in applied)
            {
                target.Classes.Remove(name);
            }

            applied.Clear();
            foreach (string name in personality.Classes)
            {
                target.Classes.Add(name);
                applied.Add(name);
            }
        }

        void OnChanged(ThemePersonality personality)
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                Apply(personality);
            }
            else
            {
                Dispatcher.UIThread.Post(() => Apply(personality));
            }
        }

        Apply(PersonalityRuntime.Current);
        PersonalityRuntime.Changed += OnChanged;
        return new Detach(() => PersonalityRuntime.Changed -= OnChanged);
    }

    private sealed class Detach : IDisposable
    {
        private readonly Action _action;

        public Detach(Action action) => _action = action;

        public void Dispose() => _action();
    }
}
