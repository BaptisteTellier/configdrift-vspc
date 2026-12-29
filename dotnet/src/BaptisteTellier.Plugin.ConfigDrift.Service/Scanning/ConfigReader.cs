using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using BaptisteTellier.Plugin.ConfigDrift.Vbr;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

/// <summary>The backup server could not be read at all, with a reason that an operator can act on.</summary>
public sealed class VbrUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>What one scan read. A kind that is not in <c>Objects</c> was not read, which is not the same as an empty list.</summary>
public sealed record ServerConfiguration(
    string ApiVersion, IReadOnlyDictionary<string, IReadOnlyList<ConfigObject>> Objects, IReadOnlyList<RestoreSession>? Restores, IReadOnlyList<string> Gaps);

/// <summary>Reads the configuration of one backup server through the proxy, one request at a time. It only sends GET.</summary>
public sealed class ConfigReader(IVbrProxy proxy, ILogger<ConfigReader> logger)
{
    /// <summary>The revisions this plugin knows, newest first. A server accepts its own revision and older ones.</summary>
    public static readonly IReadOnlyList<string> ApiVersions = ["1.3-rev3", "1.3-rev2", "1.3-rev1", "1.3-rev0", "1.2-rev1", "1.2-rev0"];

    private const int PageSize = 500;
    private const int MaxItems = 50_000;

    /// <param name="hadObjects">Whether the last scan found objects of a kind. An empty list is then read twice, because it is also what a failed read looks like.</param>
    public async Task<ServerConfiguration> ReadAsync(Guid agentUid, DateTimeOffset restoresSince, Func<string, bool> hadObjects, CancellationToken ct)
    {
        var version = await ConnectAsync(agentUid, ct);
        var objects = new Dictionary<string, IReadOnlyList<ConfigObject>>();
        var gaps = new List<string>();

        foreach (var kind in ConfigCatalog.Kinds)
        {
            var (items, gap) = await ReadKindAsync(agentUid, kind, version, ct);
            if (items is { Count: 0 } && hadObjects(kind.Id))
                (items, gap) = await ReadKindAsync(agentUid, kind, version, ct);

            if (items is not null)
                objects[kind.Id] = items;
            else if (gap is not null)
                gaps.Add($"{kind.Label}: {gap}");
        }

        var since = Uri.EscapeDataString(restoresSince.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        // All types: the older revisions filter by one type only, and there are some thirty of them.
        var (sessions, sessionGap) = await ReadListAsync(agentUid, "sessions", $"&createdAfterFilter={since}&orderColumn=CreationTime&orderAsc=false", version, ct);
        if (sessionGap is not null)
            gaps.Add($"Restores: {sessionGap}");

        return new ServerConfiguration(version, objects, sessions?.Select(ToRestore).OfType<RestoreSession>().ToList(), gaps);
    }

    private static RestoreSession? ToRestore(JsonObject session)
    {
        var element = JsonSerializer.SerializeToElement(session);
        if (element.Str("sessionType") is not { } type || !RestoreSessions.Types.TryGetValue(type, out var label)
            || !Guid.TryParse(element.Str("id"), out var id) || element.Date("creationTime") is not { } created)
            return null;

        return new RestoreSession(
            id, label, element.Str("name") ?? label, created, Finished: element.Str("state") == "Stopped" || element.Date("endTime") is not null && element.Str("result.result") is not (null or "None"),
            element.Str("result.result") ?? "None", element.Str("result.message") ?? "", element.Str("initiatedBy") ?? "");
    }

    private async Task<string> ConnectAsync(Guid agentUid, CancellationToken ct)
    {
        VbrResponse? last = null;
        foreach (var version in ApiVersions)
        {
            last = await SendAsync(agentUid, "serverInfo", version, ct);
            if (last.IsSuccess)
                return version;

            // Only a refusal of the revision is worth another try. 502 and 403 are the same for every revision.
            if (last.Status is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.NotAcceptable))
                break;
        }

        throw new VbrUnavailableException(last!.Status switch
        {
            HttpStatusCode.BadGateway =>
                $"VSPC could not reach the backup server through its management agent ({VbrProxy.Reason(last)}). Check that the agent is 9.4 or later and online, and that the organization's policy allows REST API proxying.",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"VSPC or the backup server refused the request ({VbrProxy.Reason(last)}). The plugin has to be installed by a Portal Administrator.",
            _ => $"The REST API of the backup server did not answer as expected ({VbrProxy.Reason(last)}). Veeam Backup & Replication 12.2 or later is required.",
        });
    }

    private async Task<(IReadOnlyList<ConfigObject>? Items, string? Gap)> ReadKindAsync(Guid agentUid, ConfigKind kind, string version, CancellationToken ct)
    {
        if (kind.IsList)
        {
            var (items, gap) = await ReadListAsync(agentUid, kind.Resource, "", version, ct);
            return (items?.Select(item => ConfigCatalog.ToObject(kind, item)).DistinctBy(item => item.Id).ToList(), gap);
        }

        try
        {
            var response = await SendAsync(agentUid, kind.Resource, version, ct);
            return response.IsSuccess && Parse(response) is JsonObject body ? ([ConfigCatalog.ToObject(kind, body)], null) : (null, Explain(kind.Resource, response));
        }
        catch (VbrUnavailableException exception)
        {
            return (null, exception.Message);
        }
    }

    private async Task<(List<JsonObject>? Items, string? Gap)> ReadListAsync(Guid agentUid, string resource, string filter, string version, CancellationToken ct)
    {
        var items = new List<JsonObject>();
        try
        {
            while (true)
            {
                var response = await SendAsync(agentUid, $"{resource}?skip={items.Count}&limit={PageSize}{filter}", version, ct);
                // A list that broke off in the middle is not read: the missing half would look deleted.
                if (!response.IsSuccess)
                    return (null, Explain(resource, response));

                var page = Parse(response);
                var before = items.Count;
                items.AddRange((page?["data"] as JsonArray ?? []).OfType<JsonObject>());

                // The server may give less than a full page, so the total decides and not the length of the page.
                var total = page?["pagination"]?["total"] is JsonValue value && value.TryGetValue<int>(out var number) ? number : 0;
                if (items.Count >= total)
                    return (items, null);
                if (items.Count == before || items.Count >= MaxItems)
                    return (null, $"Only {items.Count} of {total} entries could be read.");
            }
        }
        catch (VbrUnavailableException exception)
        {
            return (null, exception.Message);
        }
    }

    /// <summary>Null when the server simply does not have this: an older version, or no cluster.</summary>
    private string? Explain(string resource, VbrResponse response)
    {
        logger.LogDebug("Resource {Resource} was not read: HTTP {Status}.", resource, (int)response.Status);
        return response.Status is HttpStatusCode.NotFound || (resource == "highAvailabilityCluster" && response.Status is HttpStatusCode.BadRequest) ? null : VbrProxy.Reason(response);
    }

    private async Task<VbrResponse> SendAsync(Guid agentUid, string resource, string version, CancellationToken ct)
    {
        try
        {
            return await proxy.GetAsync(agentUid, "api/v1/" + resource, version, ct);
        }
        // An HTTP timeout is an OperationCanceledException too. It is the server's failure, not our cancellation.
        catch (Exception exception) when (exception is HttpRequestException || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new VbrUnavailableException(exception is HttpRequestException ? "The connection to VSPC failed." : "The request timed out.", exception);
        }
    }

    private static JsonNode? Parse(VbrResponse response)
    {
        try
        {
            return JsonNode.Parse(response.Body);
        }
        catch (JsonException exception)
        {
            throw new VbrUnavailableException("The answer is not valid JSON.", exception);
        }
    }
}
