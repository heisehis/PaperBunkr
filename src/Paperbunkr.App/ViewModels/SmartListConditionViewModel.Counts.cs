using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.ViewModels;

public partial class SmartListConditionViewModel
{
    [ObservableProperty]
    private double _ruleFraction;

    [ObservableProperty]
    private string _ruleCountLabel = string.Empty;

    [ObservableProperty]
    private bool _isRuleEmpty;

    public void SetRuleCount(int count, int total)
    {
        RuleFraction = total == 0 ? 0 : (double)count / total;
        RuleCountLabel = $"{count} of {total}";
        IsRuleEmpty = count == 0;
    }
}
