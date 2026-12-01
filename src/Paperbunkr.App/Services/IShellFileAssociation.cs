namespace Paperbunkr.App.Services;

public interface IShellFileAssociation
{
    bool IsRegistered(string typeId, string extension);

    void Register(string typeId, string extension, string displayName, string appPath);

    void Unregister(string typeId, string extension);

    void RefreshShell();
}
