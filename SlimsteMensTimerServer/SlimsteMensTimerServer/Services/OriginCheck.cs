namespace SlimsteMensTimerServer.Services;

/// <summary>
/// Refuses requests that another website makes from a browser on this network. Browsers send the
/// Origin of the page with every state-changing request and with a WebSocket; our own pages have
/// the server's address there. Requests without an Origin (Postman, curl) are allowed.
/// </summary>
public static class OriginCheck
{
    public static bool IsAllowed(string method, PathString path, string? origin, string scheme, HostString host)
    {
        if (string.IsNullOrEmpty(origin)) return true;
        bool readOnly = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
        // The hub is checked on every method: a WebSocket starts with a GET and has no CORS
        if (readOnly && !path.StartsWithSegments("/gamehub")) return true;
        return string.Equals(origin, $"{scheme}://{host.Value}", StringComparison.OrdinalIgnoreCase);
    }
}
