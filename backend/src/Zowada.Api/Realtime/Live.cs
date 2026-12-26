using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Zowada.Api.Security;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Realtime;

/// <summary>Push-only hub. Each connection joins the groups its role allows; clients never pick a group.</summary>
[Authorize]
public sealed class LiveHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var me = Context.GetHttpContext()!.Me();
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{me.Id}");
        if (me.IsOffice) await Groups.AddToGroupAsync(Context.ConnectionId, "staff");
        if (me is { Role: Role.Manager, RestaurantId: { } r }) await Groups.AddToGroupAsync(Context.ConnectionId, $"restaurant:{r}");
        await base.OnConnectedAsync();
    }
}

public sealed class Live(IHubContext<LiveHub> hub, Database db, ILogger<Live> log)
{
    private void Fire(IEnumerable<string> groups, string name, object payload) =>
        _ = hub.Clients.Groups(groups.ToList()).SendAsync(name, payload)
            .ContinueWith(t => log.LogWarning(t.Exception, "Live push failed"), TaskContinuationOptions.OnlyOnFaulted);

    public void OrderChanged(Order o)
    {
        var g = new List<string> { $"user:{o.CustomerId}", $"restaurant:{o.RestaurantId}", "staff" };
        if (o.CaptainId is { } c) g.Add($"user:{c}");
        Fire(g, "order", new { o.Id, o.Number, o.Status, o.CaptainId, o.RestaurantId });
    }
    public void ToUser(long id, string name, object payload) => Fire([$"user:{id}"], name, payload);
    public void ToStaff(string name, object payload) => Fire(["staff"], name, payload);

    public void Notify(long userId, string title, string body, string kind = "info", long? refId = null)
    {
        var n = new Notification { UserId = userId, Title = title, Body = body, Kind = kind, RefId = refId, CreatedAt = Clock.Now };
        n.Id = db.Write(s => s.Insert("Notifications", n));
        ToUser(userId, "notify", n);
    }

    /// <summary>Office staff always; the restaurant's managers too when a restaurant is given.</summary>
    public void NotifyStaff(string title, string body, string kind, long? refId, long? restaurantId = null, bool office = true)
    {
        var ids = db.Read(s => s.Query<User>("SELECT Id FROM Users WHERE IsActive=1 AND ((@office=1 AND Role IN (3,4)) OR (Role=2 AND RestaurantId=@restaurantId))", new { office, restaurantId }));
        foreach (var u in ids) Notify(u.Id, title, body, kind, refId);
    }
}
