using System;
using System.Net.Http;

namespace Starward.Helpers;

internal static class SystemProxy
{
    internal static string? GetEndpoint(Uri target)
    {
        var proxy = HttpClient.DefaultProxy;
        if (proxy.IsBypassed(target) || proxy.GetProxy(target) is not Uri endpoint || endpoint == target) return null;
        return endpoint.GetComponents(UriComponents.SchemeAndServer, UriFormat.SafeUnescaped);
    }
}
