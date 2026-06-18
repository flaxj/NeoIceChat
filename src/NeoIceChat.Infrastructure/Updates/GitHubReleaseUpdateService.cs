using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace NeoIceChat.Infrastructure.Updates;

public sealed record ReleaseInformation(Version Version, string Name, Uri Page, string? Notes);

public sealed class GitHubReleaseUpdateService(HttpClient httpClient)
{
    public async Task<ReleaseInformation?> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.github.com/repos/flaxj/NeoIceChat/releases/latest");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("NeoIceChat", currentVersion.ToString()));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var release = await response.Content.ReadFromJsonAsync<GitHubRelease>(cancellationToken).ConfigureAwait(false);
        if (release is null || !TryParseVersion(release.TagName, out var version) || version <= currentVersion)
        {
            return null;
        }

        return new ReleaseInformation(version, release.Name ?? release.TagName, new Uri(release.HtmlUrl), release.Body);
    }

    private static bool TryParseVersion(string value, out Version version) =>
        Version.TryParse(value.Trim().TrimStart('v', 'V').Split('-', 2)[0], out version!);

    private sealed record GitHubRelease(
        [property: JsonPropertyName("tag_name")] string TagName,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("html_url")] string HtmlUrl,
        [property: JsonPropertyName("body")] string? Body);
}
