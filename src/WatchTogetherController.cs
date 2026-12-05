using System.Text.Json.Serialization;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTogether;

[ApiController]
[Route("WatchTogether")]
[Authorize]
public sealed class WatchTogetherController(
    ILibraryManager library, IUserManager users, RequestStore store) : ControllerBase
{
    private Guid CurrentUserId => Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out var id)
        ? id
        : Guid.Empty;

    [HttpGet("client.js")]
    [AllowAnonymous]
    public IActionResult ClientScript() =>
        File(typeof(Plugin).Assembly.GetManifestResourceStream("WatchTogether.client.js")!, "text/javascript");

    [HttpGet("Requests")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<WatchList> ListRequests()
    {
        var userId = CurrentUserId;
        if (userId == Guid.Empty || users.GetUserById(userId) is null)
        {
            return Forbid();
        }

        var relevant = store.ReadForUser(userId);
        var enabledUsers = users.GetUsers()
            .Where(user => user.Id != userId && users.GetUserDto(user).Policy is { IsDisabled: false })
            .ToDictionary(user => user.Id, user => user.Username);
        var incoming = new List<WatchListItem>();
        var outgoing = new List<WatchListItem>();
        foreach (var (itemId, requests) in relevant)
        {
            var item = GetAccessibleItem(itemId, userId);
            if (item is null)
            {
                continue;
            }

            var title = item is Episode { SeriesName: { Length: > 0 } series } ? $"{series} — {item.Name}" : item.Name;
            var hasImage = item.HasImage(ImageType.Primary);
            var owners = VisibleNames(requests.Where(request => request.OwnerId != userId).Select(request => request.OwnerId));
            if (owners.Length > 0)
            {
                incoming.Add(new WatchListItem(itemId, title, hasImage, owners));
            }

            var mine = requests.FirstOrDefault(request => request.OwnerId == userId);
            if (mine is not null)
            {
                outgoing.Add(new WatchListItem(itemId, title, hasImage, VisibleNames(mine.ViewerIds)));
            }

            string[] VisibleNames(IEnumerable<Guid> ids) => ids.Distinct()
                .Where(id => enabledUsers.ContainsKey(id) && CanAccess(itemId, id))
                .Select(id => enabledUsers[id])
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        return new WatchList(
            incoming.OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase).ToArray(),
            outgoing.OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    [HttpGet("Items/{itemId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<ItemRequests> Get(Guid itemId)
    {
        var userId = CurrentUserId;
        if (userId == Guid.Empty)
        {
            return Forbid();
        }

        if (!CanAccess(itemId, userId))
        {
            return NotFound();
        }

        var eligible = EligibleViewers(itemId, userId).ToArray();
        var requester = users.GetUserById(userId);
        if (requester is null)
        {
            return Forbid();
        }

        var names = eligible.Append(new Viewer(userId, requester.Username)).ToDictionary(viewer => viewer.Id, viewer => viewer.Name);
        var stored = store.Read(itemId);
        var requests = stored
            .Where(request => names.ContainsKey(request.OwnerId))
            .Select(request => new RequestSummary(
                names[request.OwnerId],
                request.ViewerIds.Where(names.ContainsKey).Select(id => names[id]).ToArray()))
            .OrderBy(request => request.Owner, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mine = stored.FirstOrDefault(request => request.OwnerId == userId);
        return new ItemRequests(requests, eligible, mine?.ViewerIds.Where(names.ContainsKey).ToArray());
    }

    [HttpPut("Items/{itemId:guid}")]
    public IActionResult Save(Guid itemId, SaveRequest request)
    {
        var userId = CurrentUserId;
        if (userId == Guid.Empty)
        {
            return Forbid();
        }

        if (!CanAccess(itemId, userId))
        {
            return NotFound();
        }

        if (request.ViewerIds is null)
        {
            return BadRequest();
        }

        var availableIds = EligibleViewers(itemId, userId).Select(viewer => viewer.Id).ToHashSet();
        var selected = request.ViewerIds.Distinct().ToArray();
        if (selected.Any(id => !availableIds.Contains(id)))
        {
            return BadRequest("One or more selected users are unavailable.");
        }

        store.Update(itemId, userId, selected);
        return NoContent();
    }

    [HttpDelete("Items/{itemId:guid}")]
    public IActionResult Remove(Guid itemId)
    {
        var userId = CurrentUserId;
        if (userId == Guid.Empty)
        {
            return Forbid();
        }

        if (!CanAccess(itemId, userId))
        {
            return NotFound();
        }

        store.Update(itemId, userId, null);
        return NoContent();
    }

    private bool CanAccess(Guid itemId, Guid userId) => GetAccessibleItem(itemId, userId) is not null;

    private BaseItem? GetAccessibleItem(Guid itemId, Guid userId)
    {
        var item = itemId == Guid.Empty ? null : library.GetItemById<BaseItem>(itemId, userId);
        return item is Movie or Series or Episode ? item : null;
    }

    private IEnumerable<Viewer> EligibleViewers(Guid itemId, Guid requesterId)
    {
        foreach (var user in users.GetUsers().OrderBy(user => user.Username, StringComparer.OrdinalIgnoreCase))
        {
            if (user.Id == requesterId)
            {
                continue;
            }

            var policy = users.GetUserDto(user).Policy;
            if (policy is { IsDisabled: false } && CanAccess(itemId, user.Id))
            {
                yield return new Viewer(user.Id, user.Username);
            }
        }
    }

    public sealed record Viewer(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("name")] string Name);

    public sealed record RequestSummary(
        [property: JsonPropertyName("owner")] string Owner,
        [property: JsonPropertyName("viewers")] string[] Viewers);

    public sealed record ItemRequests(
        [property: JsonPropertyName("requests")] RequestSummary[] Requests,
        [property: JsonPropertyName("eligibleViewers")] Viewer[] EligibleViewers,
        [property: JsonPropertyName("myViewerIds"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] Guid[]? MyViewerIds);

    public sealed record SaveRequest([property: JsonPropertyName("viewerIds")] Guid[]? ViewerIds);

    public sealed record WatchList(
        [property: JsonPropertyName("incoming")] WatchListItem[] Incoming,
        [property: JsonPropertyName("outgoing")] WatchListItem[] Outgoing);

    public sealed record WatchListItem(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("hasImage")] bool HasImage,
        [property: JsonPropertyName("people")] string[] People);
}
