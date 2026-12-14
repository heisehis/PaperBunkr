using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class SuggestedIssueRowViewModel : ViewModelBase
{
    private readonly Action<SuggestedIssueRowViewModel> _onAdd;
    private readonly Action<SuggestedIssueRowViewModel> _onDismiss;

    public SuggestedIssueRowViewModel(EventSuggestion suggestion, Action<SuggestedIssueRowViewModel> onAdd, Action<SuggestedIssueRowViewModel> onDismiss)
    {
        _onAdd = onAdd;
        _onDismiss = onDismiss;
        IssueId = suggestion.Issue.Id;
        CoverKey = Services.CoverFingerprint.Stem(suggestion.Issue.Id, suggestion.Issue.FilePath, suggestion.Issue.FileSize);
        DisplayLabel = $"{suggestion.Issue.Series?.Name ?? "Unknown"} #{suggestion.Issue.EffectiveNumber()}";
        Reason = suggestion.Reason;
        IsStrong = suggestion.Strength == FormatSignalStrength.Strong;

        var role = suggestion.SuggestedRole ?? EventMembershipRole.Core;
        _selectedRole = role;
        _selectedRoleOption = RoleOptions.First(o => o.Role == role);
    }

    public int IssueId { get; }

    public string? CoverKey { get; }

    public string DisplayLabel { get; }

    public string Reason { get; }

    public bool IsStrong { get; }

    public static EventMembershipRoleOption[] RoleOptions => EventMembershipRoleOption.All;

    public static string[] RoleNames { get; } = RoleOptions.Select(o => o.Label).ToArray();

    [ObservableProperty]
    private EventMembershipRole _selectedRole;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedRoleOptionText))]
    private EventMembershipRoleOption _selectedRoleOption = null!;

    partial void OnSelectedRoleOptionChanged(EventMembershipRoleOption value) => SelectedRole = value.Role;

    public string SelectedRoleOptionText
    {
        get => SelectedRoleOption?.Label ?? string.Empty;
        set
        {
            var match = RoleOptions.FirstOrDefault(o => o.Label == value);
            if (match is not null)
            {
                SelectedRoleOption = match;
            }
        }
    }

    [RelayCommand]
    private void Add() => _onAdd(this);

    [RelayCommand]
    private void Dismiss() => _onDismiss(this);
}
