namespace Paperbunkr.App.Services.Input;

public readonly record struct InputConflict(InputAction Other, InputBinding Binding);
