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
            .Where(user => user.Id != userId)
            .Select(user => users.GetUserDto(user))
            .Where(user => user.Policy is { IsDisabled: false })
            .ToDictionary(user => user.Id);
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
            var owners = VisibleNames(requests.Where(request => request.OwnerId != userId).Select(request => request.OwnerId), includeHidden: true);
            if (owners.Length > 0)
            {
                incoming.Add(new WatchListItem(itemId, title, hasImage, owners));
            }

            var mine = requests.FirstOrDefault(request => request.OwnerId == userId);
            if (mine is not null)
            {
                outgoing.Add(new WatchListItem(itemId, title, hasImage, VisibleNames(mine.ViewerIds, includeHidden: false)));
            }

            string[] VisibleNames(IEnumerable<Guid> ids, bool includeHidden) => ids.Distinct()
                .Where(id => enabledUsers.TryGetValue(id, out var user)
                    && (includeHidden || user.Policy is { IsHidden: false }) && CanAccess(itemId, id))
                .Select(id => enabledUsers[id].Name)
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
            .Where(request => request.OwnerId == userId || request.ViewerIds.Contains(userId))
            .Select(request => (Request: request, Owner: RequestOwnerName(request.OwnerId)))
            .Where(entry => entry.Owner is not null)
            .Select(entry => new RequestSummary(
                entry.Owner!,
                entry.Request.ViewerIds.Where(names.ContainsKey).Select(id => names[id]).ToArray()))
            .OrderBy(request => request.Owner, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mine = stored.FirstOrDefault(request => request.OwnerId == userId);
        return new ItemRequests(requests, eligible, mine?.ViewerIds.Where(names.ContainsKey).ToArray());

        string? RequestOwnerName(Guid ownerId)
        {
            if (names.TryGetValue(ownerId, out var name))
            {
                return name;
            }

            // A hidden user may choose to identify themselves by sending a request.
            var owner = ownerId == Guid.Empty ? null : users.GetUserById(ownerId);
            return owner is not null && users.GetUserDto(owner).Policy is { IsDisabled: false } && CanAccess(itemId, ownerId)
                ? owner.Username : null;
        }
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
            if (policy is { IsDisabled: false, IsHidden: false } && CanAccess(itemId, user.Id))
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
