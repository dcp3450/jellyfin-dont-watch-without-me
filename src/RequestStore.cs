using System.Text.Json;
using MediaBrowser.Controller.Configuration;

namespace Jellyfin.Plugin.WatchTogether;

public sealed record WatchRequest(Guid OwnerId, Guid[] ViewerIds);

public sealed class RequestStore
{
    private readonly object gate = new();
    private readonly string path;
    private Dictionary<Guid, WatchRequest[]>? items;

    public RequestStore(IServerConfigurationManager configuration)
    {
        path = Path.Combine(configuration.ApplicationPaths.DataPath, "watch-together.json");
    }

    public WatchRequest[] Read(Guid itemId)
    {
        lock (gate)
        {
            return Load().GetValueOrDefault(itemId)?.Where(request => request.ViewerIds.Length > 0).ToArray() ?? [];
        }
    }

    public KeyValuePair<Guid, WatchRequest[]>[] ReadForUser(Guid userId)
    {
        lock (gate)
        {
            return Load()
                .Select(item => KeyValuePair.Create(item.Key, item.Value
                    .Where(request => request.ViewerIds.Length > 0
                        && (request.OwnerId == userId || request.ViewerIds.Contains(userId)))
                    .ToArray()))
                .Where(item => item.Value.Length > 0)
                .ToArray();
        }
    }

    public void Update(Guid itemId, Guid ownerId, Guid[]? viewerIds)
    {
        lock (gate)
        {
            var current = Load();
            var requests = (current.GetValueOrDefault(itemId) ?? []).Where(request => request.OwnerId != ownerId);
            if (viewerIds is { Length: > 0 })
            {
                requests = requests.Append(new WatchRequest(ownerId, viewerIds));
            }

            var updated = new Dictionary<Guid, WatchRequest[]>(current);
            var itemRequests = requests.ToArray();
            if (itemRequests.Length == 0)
            {
                updated.Remove(itemId);
            }
            else
            {
                updated[itemId] = itemRequests;
            }

            var temporaryPath = path + ".tmp";
            using (var stream = File.Create(temporaryPath))
            {
                JsonSerializer.Serialize(stream, updated);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, path, overwrite: true);
            items = updated;
        }
    }

    private Dictionary<Guid, WatchRequest[]> Load()
    {
        if (items is null)
        {
            using var stream = File.Exists(path) ? File.OpenRead(path) : null;
            items = stream is null ? [] : JsonSerializer.Deserialize<Dictionary<Guid, WatchRequest[]>>(stream) ?? [];
        }

        return items;
    }
}
