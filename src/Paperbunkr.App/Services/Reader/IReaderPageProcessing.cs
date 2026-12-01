using System.Collections.Generic;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Reader;

public interface IReaderPageProcessing
{
    void SetProcessing(PageProcessingOptions options, IReadOnlyDictionary<int, PageCropMode>? cropOverrides);

    PageProcessingOptions Processing { get; }

    PageCropRect? DetectCrop(int pageIndex);
}
