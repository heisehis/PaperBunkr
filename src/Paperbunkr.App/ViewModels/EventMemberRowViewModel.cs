using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.ViewModels;

public partial class EventMemberRowViewModel : ViewModelBase, Models.ISelectableCard
{
    public int Id => Member.Id;

    [ObservableProperty]
    private bool _isSelected;

    private readonly Action<EventMemberRowViewModel> _onMoveUp;
    private readonly Action<EventMemberRowViewModel> _onMoveDown;
    private readonly Action<EventMemberRowViewModel> _onRemove;
    private readonly Action<EventMemberRowViewModel> _onRoleChanged;

    public EventMemberRowViewModel(
        EventMembership member,
        Action<EventMemberRowViewModel> onMoveUp,
        Action<EventMemberRowViewModel> onMoveDown,
        Action<EventMemberRowViewModel> onRemove,
        Action<EventMemberRowViewModel> onRoleChanged)
    {
        Member = member;
        _onMoveUp = onMoveUp;
        _onMoveDown = onMoveDown;
        _onRemove = onRemove;
        _onRoleChanged = onRoleChanged;
        _selectedRole = member.Role;
        _selectedRoleOption = RoleOptions.First(o => o.Role == member.Role);
    }

    public EventMembership Member { get; }

    [ObservableProperty]
    private int _position;

    public string Number => Member.Issue?.EffectiveNumber() ?? "?";

    public string Name => Member.Issue?.Series?.Name ?? Member.Issue?.EffectiveTitle() ?? "Unknown";

    public string TitleLine
    {
        get
        {
            string head = Member.Issue?.EffectiveTitle() ?? Member.Issue?.Series?.Name ?? "Unknown";
            return Number == "?" ? head : $"{head} #{Number}";
        }
    }

    public string SeriesLine
    {
        get
        {
            string? series = Member.Issue?.Series?.Name;
            int? year = Member.Issue?.EffectiveYear();
            return (series, year) switch
            {
                ({ } s, { } y) when y > 0 => $"{s} · {y}",
                ({ } s, _) => s,
                _ => string.Empty,
            };
        }
    }

    public int? CoverIssueId => Member.Issue?.Id;

    public string? CoverKey => Member.Issue is { } issue
        ? Services.CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize)
        : null;

    public bool IsRead => Member.Issue?.HasBeenRead() ?? false;

    public bool IsInProgress => Member.Issue is { } issue && issue.IsInProgress();

    public double ReadFraction => (Member.Issue?.ReadPercentage() ?? 0) / 100.0;

    public bool IsMissing => Member.Issue?.FileIsMissing ?? true;

    public bool HasRole => true;

    public string RoleChipLabel => (SelectedRoleOption?.Label ?? string.Empty) + (IsAutoRole ? " · auto" : string.Empty);

    public bool IsAutoRole => Member.RoleSource == RoleAssignmentSource.Auto;

    public string? RoleReasonText => Member.RoleReason is { Length: > 0 } reason ? $"Detected automatically: {reason}" : null;

    public bool HasRoleSuggestion => Member.SuggestedRole is not null;

    public string SuggestionText => Member.SuggestedRole is { } role
        ? $"Suggested: {RoleOptions.First(o => o.Role == role).Label} ({Member.SuggestedReason})"
        : string.Empty;

    private void RaiseRoleStateChanged()
    {
        OnPropertyChanged(nameof(IsAutoRole));
        OnPropertyChanged(nameof(RoleChipLabel));
        OnPropertyChanged(nameof(RoleReasonText));
        OnPropertyChanged(nameof(HasRoleSuggestion));
        OnPropertyChanged(nameof(SuggestionText));
    }

    [RelayCommand]
    private void AcceptSuggestion()
    {
        if (Member.SuggestedRole is { } role)
        {
            SelectedRoleOption = RoleOptions.First(o => o.Role == role);
        }
    }

    [RelayCommand]
    private void DismissSuggestion()
    {
        MemberRoleApplier.Dismiss(Member);
        RaiseRoleStateChanged();
        _onRoleChanged(this);
    }

    [RelayCommand]
    private void ClearAutoRole()
    {
        if (MemberRoleApplier.ClearAuto(Member))
        {
            SelectedRoleOption = RoleOptions.First(o => o.Role == Member.Role);
            RaiseRoleStateChanged();
            _onRoleChanged(this);
        }
    }

    public static EventMembershipRoleOption[] RoleOptions => EventMembershipRoleOption.All;

    [RelayCommand]
    private void SetRole(EventMembershipRole role) =>
        SelectedRoleOption = RoleOptions.First(o => o.Role == role);

    [ObservableProperty]
    private EventMembershipRole _selectedRole;

    [ObservableProperty]
    private EventMembershipRoleOption _selectedRoleOption = null!;

    partial void OnSelectedRoleOptionChanged(EventMembershipRoleOption value)
    {
        SelectedRole = value.Role;
        OnPropertyChanged(nameof(RoleChipLabel));
    }

    partial void OnSelectedRoleChanged(EventMembershipRole value)
    {
        Member.Role = value;
        MemberRoleApplier.MarkUserSet(Member);
        RaiseRoleStateChanged();
        _onRoleChanged(this);
    }

    [RelayCommand]
    private void MoveUp() => _onMoveUp(this);

    [RelayCommand]
    private void MoveDown() => _onMoveDown(this);

    [RelayCommand]
    private void Remove() => _onRemove(this);
}
