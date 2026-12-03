using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Exo.Platform.AzureDevOps;

namespace Exo.Platform.Hosting;

/// <summary>The running tool's version and the newest one in the package source, for the page's update notice.</summary>
public sealed record ToolVersion(string Current, string? Newest, bool UpdateAvailable);

/// <summary>
/// Finds whether a newer build of the running tool is in the package source. The check starts on the first ask, which
/// the page makes when it opens, so a tool no one uses never checks.
/// </summary>
public static class ToolUpdates
{
    public const string SourceVariable = "EXO_PACKAGE_SOURCE";

    private const string PackagePrefix = "Talary.";

    private static readonly Lock Gate = new();
    private static Task<string?>? newest;

    /// <summary>The running tool's version without its build metadata, such as <c>0.1.42</c>.</summary>
    public static string Current { get; } = CurrentOf(Assembly.GetEntryAssembly());

    /// <summary>The running version and, once the check has answered, the newest in the source.</summary>
    public static ToolVersion Check()
    {
        Task<string?> check;
        lock (Gate)
        {
            check = newest ??= Source() is { } source
                ? Task.Run(() => NewestAsync(PackageIdOf(Assembly.GetEntryAssembly()), source, CancellationToken.None))
                : Task.FromResult<string?>(null);
        }

        var found = check.IsCompletedSuccessfully ? check.Result : null;
        return new ToolVersion(Current, found, found is not null && IsNewer(found, Current));
    }

    /// <summary>The package source in <see cref="SourceVariable"/>; null when none is set, so no check is made.</summary>
    public static string? Source() => Environment.GetEnvironmentVariable(SourceVariable) is { Length: > 0 } source ? source : null;

    /// <summary>The newest stable version of <paramref name="packageId"/> in a folder of packages or a NuGet v3 feed; null when it cannot tell.</summary>
    public static async Task<string?> NewestAsync(string packageId, string source, CancellationToken cancellationToken)
    {
        try
        {
            var feed = source.StartsWith("http", StringComparison.OrdinalIgnoreCase);
            var versions = feed
                ? await VersionsInFeedAsync(new Uri(source), packageId, cancellationToken)
                : Directory.Exists(source) ? VersionsInFolder(source, packageId) : [];
            return Newest(versions);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or JsonException or UriFormatException
                                              or UnauthorizedAccessException or ExoException or TaskCanceledException or KeyNotFoundException)
        {
            return null;
        }
    }

    /// <summary>The versions in a folder's <c>&lt;id&gt;.&lt;version&gt;.nupkg</c> file names.</summary>
    public static IReadOnlyList<string> VersionsInFolder(string folder, string packageId) =>
        [
            .. Directory.EnumerateFiles(folder, "*.nupkg")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(name => name!.StartsWith($"{packageId}.", StringComparison.OrdinalIgnoreCase))
                .Select(name => name![(packageId.Length + 1)..])
                .Where(version => char.IsDigit(version.FirstOrDefault())),
        ];

    /// <summary>The newest stable version; prereleases, such as builds of other branches, do not count.</summary>
    public static string? Newest(IEnumerable<string> versions) =>
        versions.Where(v => !v.Contains('-') && Version.TryParse(v, out _)).OrderBy(Version.Parse).LastOrDefault();

    public static bool IsNewer(string candidate, string current) =>
        Version.TryParse(candidate, out var found) && Version.TryParse(current.Split('-', '+')[0], out var running) && found > running;

    public static string CurrentOf(Assembly? assembly) =>
        assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? assembly?.GetName().Version?.ToString(3)
        ?? "0.0.0";

    /// <summary>The package the tool ships in, named after its assembly, such as <c>Talary.ExoRelease</c>.</summary>
    public static string PackageIdOf(Assembly? assembly) => PackagePrefix + (assembly?.GetName().Name ?? "Exo");

    private static async Task<IReadOnlyList<string>> VersionsInFeedAsync(Uri index, string packageId, CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        if (index.Host.EndsWith("dev.azure.com", StringComparison.OrdinalIgnoreCase) || index.Host.EndsWith("visualstudio.com", StringComparison.OrdinalIgnoreCase))
        {
            http.DefaultRequestHeaders.Authorization = await new AzCliCredentials(new AzRunner()).GetAsync(false, cancellationToken);
        }

        using var service = JsonDocument.Parse(await http.GetStringAsync(index, cancellationToken));
        var packages = service.RootElement.GetProperty("resources").EnumerateArray()
            .First(resource => resource.GetProperty("@type").GetString()!.StartsWith("PackageBaseAddress", StringComparison.Ordinal))
            .GetProperty("@id").GetString()!;
        using var listing = JsonDocument.Parse(
            await http.GetStringAsync(new Uri($"{packages.TrimEnd('/')}/{packageId.ToLowerInvariant()}/index.json"), cancellationToken));
        return [.. listing.RootElement.GetProperty("versions").EnumerateArray().Select(version => version.GetString()!)];
    }
}
