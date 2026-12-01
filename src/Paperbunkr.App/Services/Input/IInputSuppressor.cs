namespace Paperbunkr.App.Services.Input;

public enum InputSuppression
{
    TextEntry,

    All,
}

public interface IInputSuppressor
{
    InputSuppression Suppression { get; }
}
