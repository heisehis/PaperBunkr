using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class NeedsReviewViewModel
{
    private bool _loadingAutoApplySettings;
    private TwoStepConfirm? _acceptAboveThresholdConfirm;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoApplyThresholdLabel))]
    private bool _applyProposalsAutomatically = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoApplyThresholdLabel), nameof(HasThresholdAccept), nameof(AcceptAboveThresholdConfirm))]
    private int _autoApplyThresholdPercent;

    public string AutoApplyThresholdLabel => !ApplyProposalsAutomatically
        ? "Nothing applies itself"
        : AutoApplyThresholdPercent == 0 ? "Any confidence" : $"{AutoApplyThresholdPercent}% or more";

    public bool HasThresholdAccept => AutoApplyThresholdPercent > 0 && HasPendingProposalItems;

    public TwoStepConfirm AcceptAboveThresholdConfirm =>
        _acceptAboveThresholdConfirm ??= new TwoStepConfirm(AcceptAboveThreshold, $"Accept all at or above {AutoApplyThresholdPercent}%", "Confirm accept?");

    private void ApplyAutoApplySettings(MetadataResolutionPolicy policy, decimal minConfidence)
    {
        _loadingAutoApplySettings = true;
        try
        {
            ApplyProposalsAutomatically = policy == MetadataResolutionPolicy.Automatic;
            AutoApplyThresholdPercent = (int)Math.Round(MetadataAutoApply.ClampThreshold(minConfidence) * 100m);
        }
        finally
        {
            _loadingAutoApplySettings = false;
        }
    }

    partial void OnApplyProposalsAutomaticallyChanged(bool value) => SaveAutoApplySettings();

    partial void OnAutoApplyThresholdPercentChanged(int value)
    {
        _acceptAboveThresholdConfirm = null;
        SaveAutoApplySettings();
    }

    private void SaveAutoApplySettings()
    {
        if (_loadingAutoApplySettings)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.MetadataResolutionPolicy = ApplyProposalsAutomatically ? MetadataResolutionPolicy.Automatic : MetadataResolutionPolicy.Prompt;
        settings.AutoApplyMinConfidence = Math.Clamp(AutoApplyThresholdPercent, 0, 100) / 100m;
        context.SaveChanges();
    }

    private void AcceptAboveThreshold()
    {
        decimal threshold = Math.Clamp(AutoApplyThresholdPercent, 0, 100) / 100m;
        DateTime? now = DateTime.UtcNow;
        List<int> writeTimeIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var confident = context.MetadataProposals
                .Where(p => p.Status == MetadataProposalStatus.Pending)
                .Select(p => new { p.Id, p.Confidence, p.Field, p.SeriesId })
                .ToList()
                .Where(p => p.Confidence >= threshold)
                .ToList();

            writeTimeIds = confident.Where(p => p.Field == MetadataProposalField.Series || p.SeriesId != null).Select(p => p.Id).ToList();
            var plainIds = confident.Select(p => p.Id).Except(writeTimeIds).ToList();
            foreach (var chunk in plainIds.Chunk(500))
            {
                context.MetadataProposals
                    .Where(p => chunk.Contains(p.Id))
                    .ExecuteUpdate(s => s
                        .SetProperty(p => p.Status, MetadataProposalStatus.Accepted)
                        .SetProperty(p => p.ResolvedAt, now)
                        .SetProperty(p => p.ReviewedAt, now));
            }
        }

        foreach (int id in writeTimeIds)
        {
            ResolveProposal(id, accept: true);
        }

        FinishProposalBulkAction(MetadataProposalStatus.Pending, null);
    }
}
