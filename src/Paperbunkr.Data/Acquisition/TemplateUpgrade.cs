using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Naming;

namespace Paperbunkr.Data.Acquisition;

public enum TemplateUpgradeOutcome
{
    NothingToDo,

    Translated,

    FellBackToDefault,
}

public static class TemplateUpgrade
{
    public static TemplateUpgradeOutcome Run(PaperbunkrDbContext context)
    {
        var settings = context.AcquisitionSettings.FirstOrDefault(a => a.Id == 1);
        if (settings is null || settings.RenameTemplateGrammar != TemplateGrammar.Import)
        {
            return TemplateUpgradeOutcome.NothingToDo;
        }

        var original = settings.RenameTemplate;
        var result = NameTemplateTranslator.Translate(original);

        settings.RenameTemplateOriginal = original;
        settings.RenameTemplateGrammar = TemplateGrammar.Organizer;
        settings.RenameTemplateUpgradeFailed = !result.Success;
        settings.RenameTemplate = result.Success ? result.Template! : AcquisitionSettings.DefaultRenameTemplate;
        context.SaveChanges();

        return result.Success ? TemplateUpgradeOutcome.Translated : TemplateUpgradeOutcome.FellBackToDefault;
    }
}
