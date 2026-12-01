namespace Paperbunkr.App.Services;

public static class DogEarEligibility
{
    public static bool IsEligible(int? pageCount, bool fileIsMissing, bool hasCustomCover) =>
        pageCount is (null or > 1) && !fileIsMissing && !hasCustomCover;
}
