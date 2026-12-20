using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListItemRowViewModel : ViewModelBase, Models.ISelectableCard
{
    public int Id => Item.Id;

    [ObservableProperty]
    private bool _isSelected;

    private readonly Action<ReadingListItemRowViewModel> _onMoveUp;
    private readonly Action<ReadingListItemRowViewModel> _onMoveDown;
    private readonly Action<ReadingListItemRowViewModel> _onRemove;
    private readonly Action<ReadingListItemRowViewModel> _onFieldChanged;
    private readonly Action<ReadingListItemRowViewModel> _onLink;
    private readonly Action<ReadingListItemRowViewModel> _onOpen;
    private readonly Action<ReadingListItemRowViewModel> _onToggleRead;
    private readonly Action<ReadingListItemRowViewModel>? _onRequest;

    public ReadingListItemRowViewModel(
        ReadingListItem item,
        Action<ReadingListItemRowViewModel> onMoveUp,
        Action<ReadingListItemRowViewModel> onMoveDown,
        Action<ReadingListItemRowViewModel> onRemove,
        Action<ReadingListItemRowViewModel> onFieldChanged,
        Action<ReadingListItemRowViewModel> onLink,
        Action<ReadingListItemRowViewModel> onOpen,
        Action<ReadingListItemRowViewModel> onToggleRead,
        Action<ReadingListItemRowViewModel>? onRequest = null)
    {
        Item = item;
        _onMoveUp = onMoveUp;
        _onMoveDown = onMoveDown;
        _onRemove = onRemove;
        _onFieldChanged = onFieldChanged;
        _onLink = onLink;
        _onOpen = onOpen;
        _onToggleRead = onToggleRead;
        _onRequest = onRequest;
        _selectedRole = item.Role;
        _selectedRoleOption = item.Role is EventMembershipRole role ? RoleOptions.FirstOrDefault(o => o.Role == role) : null;
        _notes = item.Notes ?? string.Empty;
    }

    public ReadingListItem Item { get; }

    [ObservableProperty]
    private int _position;

    public string Number => Item.Issue?.EffectiveNumber() ?? "?";

    public string TitleLine => Number == "?" ? Name : $"{Name} #{Number}";

    public string Name => Item.Issue?.EffectiveTitle() ?? Item.Issue?.Series?.Name ?? "Unknown";

    public string SeriesLine
    {
        get
        {
            if (NeedsChoice)
            {
                return "needs a choice — your library has more than one that could be it";
            }

            if (IsMissing)
            {
                return "missing — not in your library";
            }

            string? series = Item.Issue?.Series?.Name;
            int? year = Item.Issue?.EffectiveYear();
            return (series, year) switch
            {
                ({ } s, { } y) when y > 0 => $"{s} · {y}",
                ({ } s, _) => s,
                _ => string.Empty,
            };
        }
    }

    public string Summary => Item.Issue?.Summary ?? string.Empty;

    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);

    public string PageLabel => string.Join(" · ", new[]
    {
        Item.Issue is { PageCount: > 0 } issue ? $"{issue.PageCount} pages" : null,
        string.IsNullOrWhiteSpace(Item.Issue?.Writer) ? null : $"written by {Item.Issue!.Writer}",
        string.IsNullOrWhiteSpace(Item.Issue?.Penciller) ? null : $"art by {Item.Issue!.Penciller}",
    }.Where(part => part is not null));

    public string ReadToggleLabel => IsRead ? "Mark unread" : "Mark read";

    public bool IsRead => Item.Issue?.HasBeenRead() == true;

    public bool IsInProgress => Item.Issue?.IsInProgress() == true;

    [ObservableProperty]
    private bool _isNextUp;

    public int? CoverIssueId => Item.Issue?.Id;

    public string? CoverKey => Item.Issue is { } issue
        ? Services.CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize)
        : null;

    public bool IsOwned => Item.Issue is { FileIsMissing: false };

    public bool IsMissing => !IsOwned;

    public bool IsPlaceholder => Item.Issue is { IsPlaceholder: true };

    public bool CanRequest => IsPlaceholder && _onRequest is not null;

    public bool NeedsChoice => IsPlaceholder && Item.Source is { State: MatchState.NeedsChoice };

    public string MissingLabel => NeedsChoice ? "needs a choice ·" : "missing ·";

    public static Models.EventMembershipRoleOption[] RoleOptions => Models.EventMembershipRoleOption.All;

    [ObservableProperty]
    private EventMembershipRole? _selectedRole;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedRoleOptionText))]
    private EventMembershipRoleOption? _selectedRoleOption;

    public string SelectedRoleOptionText
    {
        get => SelectedRoleOption?.Label ?? string.Empty;
        set => SelectedRoleOption = RoleOptions.FirstOrDefault(o => o.Label == value);
    }

    public static string[] RoleOptionNames { get; } = RoleOptions.Select(o => o.Label).ToArray();

    partial void OnSelectedRoleOptionChanged(EventMembershipRoleOption? value)
    {
        SelectedRole = value?.Role;
        OnPropertyChanged(nameof(HasRole));
        OnPropertyChanged(nameof(RoleChipLabel));
    }

    partial void OnSelectedRoleChanged(EventMembershipRole? value)
    {
        Item.Role = value;
        MemberRoleApplier.MarkUserSet(Item);
        RaiseRoleStateChanged();
        _onFieldChanged(this);
    }

    public bool HasRole => SelectedRole is not null;

    public string RoleChipLabel => (SelectedRoleOption?.Label ?? string.Empty) + (IsAutoRole ? " · auto" : string.Empty);

    public bool IsAutoRole => Item.RoleSource == RoleAssignmentSource.Auto;

    public string? RoleReasonText => Item.RoleReason is { Length: > 0 } reason ? $"Detected automatically: {reason}" : null;

    public bool HasRoleSuggestion => Item.SuggestedRole is not null;

    public string SuggestionText => Item.SuggestedRole is { } role
        ? $"Suggested: {RoleOptions.First(o => o.Role == role).Label} ({Item.SuggestedReason})"
        : string.Empty;

    private void RaiseRoleStateChanged()
    {
        OnPropertyChanged(nameof(IsAutoRole));
        OnPropertyChanged(nameof(HasRole));
        OnPropertyChanged(nameof(RoleChipLabel));
        OnPropertyChanged(nameof(RoleReasonText));
        OnPropertyChanged(nameof(HasRoleSuggestion));
        OnPropertyChanged(nameof(SuggestionText));
    }

    [RelayCommand]
    private void AcceptSuggestion()
    {
        if (Item.SuggestedRole is { } role)
        {
            SelectedRoleOption = RoleOptions.First(o => o.Role == role);
        }
    }

    [RelayCommand]
    private void DismissSuggestion()
    {
        MemberRoleApplier.Dismiss(Item);
        RaiseRoleStateChanged();
        _onFieldChanged(this);
    }

    [RelayCommand]
    private void ClearAutoRole()
    {
        if (MemberRoleApplier.ClearAuto(Item))
        {
            SelectedRoleOption = null;
            RaiseRoleStateChanged();
            _onFieldChanged(this);
        }
    }

    [ObservableProperty]
    private bool _noteEditing;

    [RelayCommand]
    private void BeginNote() => NoteEditing = true;

    [RelayCommand]
    private void SetRole(EventMembershipRoleOption? option) => SelectedRoleOption = option;

    [ObservableProperty]
    private string _notes;

    partial void OnNotesChanged(string value)
    {
        Item.Notes = string.IsNullOrWhiteSpace(value) ? null : value;
        _onFieldChanged(this);
    }

    [RelayCommand]
    private void MoveUp() => _onMoveUp(this);

    [RelayCommand]
    private void MoveDown() => _onMoveDown(this);

    [RelayCommand]
    private void Remove() => _onRemove(this);

    [RelayCommand]
    private void Link() => _onLink(this);

    [RelayCommand]
    private void Request() => _onRequest?.Invoke(this);

    [RelayCommand]
    private void Open() => _onOpen(this);

    [RelayCommand]
    private void ToggleRead() => _onToggleRead(this);
}
