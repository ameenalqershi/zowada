using Zowada.Api.Realtime;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Services;

/// <summary>
/// Finds a captain for each order that is being prepared: one captain at a time, nearest to the restaurant first.
/// If everyone nearby declined or let it time out, the office is alerted once and captains who timed out are tried again.
/// </summary>
public sealed class Dispatcher(Database db, SettingsService settings, Live live, OrderService orders, ILogger<Dispatcher> log) : BackgroundService
{
    private const long LocationFreshMs = 5 * 60_000, RetryAfterMs = 45_000;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.5));
        while (await timer.WaitForNextTickAsync(stop))
        {
            try { ExpireOffers(); if (settings.Get().AutoDispatch) SendOffers(); orders.AutoCancel(); }
            catch (Exception e) { log.LogError(e, "Dispatch tick failed"); }
        }
    }

    private void ExpireOffers()
    {
        var old = db.Read(s => s.Query<Offer>("SELECT * FROM Offers WHERE State=0 AND ExpiresAt<@Now", new { Clock.Now }));
        if (old.Count == 0) return;
        db.Write(s => { s.Exec("UPDATE Offers SET State=3 WHERE State=0 AND ExpiresAt<@Now", new { Clock.Now }); });
        foreach (var o in old) live.ToUser(o.CaptainId, "offerGone", new { o.Id });
    }

    private void SendOffers()
    {
        var waiting = db.Read(s => s.Query<Order>("SELECT * FROM Orders WHERE CaptainId IS NULL AND Status IN (1,2) AND NOT EXISTS (SELECT 1 FROM Offers f WHERE f.OrderId=Orders.Id AND f.State=0) ORDER BY Id"));
        foreach (var o in waiting) TryOffer(o);
    }

    private void TryOffer(Order o)
    {
        var cfg = settings.Get();
        var alert = false;
        var offer = db.Write(s =>
        {
            var r = s.One<Restaurant>("SELECT * FROM Restaurants WHERE Id=@RestaurantId", new { o.RestaurantId })!;
            var best = s.Query<Captain>("""
                SELECT c.* FROM Captains c JOIN Users u ON u.Id=c.UserId
                WHERE u.IsActive=1 AND c.Status=1 AND c.IsOnline=1 AND c.Lat IS NOT NULL AND c.LocationAt>@Fresh
                  AND (@CashLimit=0 OR c.CashInHand<@CashLimit)
                  AND NOT EXISTS (SELECT 1 FROM Offers f WHERE f.CaptainId=c.UserId AND f.State=0)
                  AND NOT EXISTS (SELECT 1 FROM Offers f WHERE f.CaptainId=c.UserId AND f.OrderId=@Id AND (f.State=2 OR (f.State=3 AND f.ExpiresAt>@Retry)))
                  AND (SELECT COUNT(*) FROM Orders a WHERE a.CaptainId=c.UserId AND a.Status IN (1,2,3,4)) < @MaxActivePerCaptain
                """, new { Fresh = Clock.Now - LocationFreshMs, cfg.CashLimit, o.Id, Retry = Clock.Now - RetryAfterMs, cfg.MaxActivePerCaptain })
                .Select(c => (c, d: Geo.DistanceMeters(c.Lat!.Value, c.Lng!.Value, r.Lat, r.Lng)))
                .Where(x => x.d <= cfg.DispatchRadiusKm * 1000).OrderBy(x => x.d).Select(x => x.c).FirstOrDefault();
            if (best is null)
            {
                if (!o.NoCaptainAlerted && Clock.Now - (o.AcceptedAt ?? o.CreatedAt) > 60_000)
                    alert = s.Exec("UPDATE Orders SET NoCaptainAlerted=1 WHERE Id=@Id AND NoCaptainAlerted=0", new { o.Id }) > 0;
                return null;
            }
            var f = new Offer { OrderId = o.Id, CaptainId = best.UserId, State = OfferState.Pending, CreatedAt = Clock.Now, ExpiresAt = Clock.Now + cfg.OfferSeconds * 1000L };
            f.Id = s.Insert("Offers", f);
            return f;
        });
        if (offer is not null)
        {
            live.ToUser(offer.CaptainId, "offer", new { offer.Id });
            log.LogInformation("Order {Order} offered to captain {Captain}", o.Id, offer.CaptainId);
        }
        if (alert) live.NotifyStaff($"لا يوجد كابتن للطلب {o.Number}", "عيّن كابتن يدويًا من شاشة الطلب", "order", o.Id);
    }
}
