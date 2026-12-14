namespace Paperbunkr.App.ViewModels;

public interface IDetailStageSource : IDetailHeaderSource
{
    DetailStageViewModel Stage { get; }

    DetailBandViewModel Band { get; }
}
