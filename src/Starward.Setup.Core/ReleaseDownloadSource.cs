using System;

namespace Starward.Setup.Core;

public static class ReleaseDownloadSource
{
    public static string ResolvePrefix(string manifestPrefix, string? selectedPrefix)
    {
        if (string.IsNullOrEmpty(selectedPrefix)) return manifestPrefix;
        var uri = new Uri(selectedPrefix, UriKind.Absolute);
        if (uri.Scheme is not ("http" or "https") || !selectedPrefix.EndsWith('/')
            || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("The download prefix must be an HTTP(S) directory URL ending in '/'.", nameof(selectedPrefix));
        return selectedPrefix;
    }
}
