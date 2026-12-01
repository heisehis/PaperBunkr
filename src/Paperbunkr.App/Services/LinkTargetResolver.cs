using System;

namespace Paperbunkr.App.Services;

public enum LinkTargetKind
{
    Web,

    Document,

    Ignored,
}

public static class LinkTargetResolver
{
    public static LinkTargetKind Resolve(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return LinkTargetKind.Ignored;
        }

        if (Uri.TryCreate(target.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            return LinkTargetKind.Web;
        }

        return LegalDocuments.Find(target) is null ? LinkTargetKind.Ignored : LinkTargetKind.Document;
    }
}
