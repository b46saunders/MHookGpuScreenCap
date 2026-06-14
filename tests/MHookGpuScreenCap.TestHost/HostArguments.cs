namespace MHookGpuScreenCap.TestHost;

internal static class HostArguments
{
    public static Uri ParseEndpoint(string[] args)
    {
        var index = Array.IndexOf(args, "--endpoint");
        if (index < 0 || index + 1 >= args.Length || !Uri.TryCreate(args[index + 1], UriKind.Absolute, out var endpoint))
            throw new ArgumentException("A valid --endpoint URI is required.");
        if (endpoint.Scheme != Uri.UriSchemeHttp || endpoint.Host != "127.0.0.1" || endpoint.Port <= 0)
            throw new ArgumentException("The endpoint must be an HTTP URI bound to 127.0.0.1 with an explicit port.");
        return endpoint;
    }
}
