using System;

namespace Paperbunkr.App.Services.Input;

[Flags]
public enum InputContext
{
    None = 0,

    PagedUnzoomed = 1,

    PagedZoomed = 2,

    Continuous = 4,

    Paged = PagedUnzoomed | PagedZoomed,

    Always = Paged | Continuous,
}

public static class InputContextExtensions
{
    public static bool Overlaps(this InputContext a, InputContext b) => (a & b) != 0;
}
