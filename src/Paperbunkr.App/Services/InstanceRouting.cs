namespace Paperbunkr.App.Services;

public enum InstanceRoute
{
    ReadInQuickReader,
    BecomeFullApp,
    HandleInFullApp,
}

public static class InstanceRouting
{
    public static InstanceRoute Route(bool quickReaderIsOpen, string[] args, out string path)
    {
        path = string.Empty;
        if (!quickReaderIsOpen)
        {
            return InstanceRoute.HandleInFullApp;
        }

        return StartupMode.TryGetReaderPath(args, out path) ? InstanceRoute.ReadInQuickReader : InstanceRoute.BecomeFullApp;
    }
}
