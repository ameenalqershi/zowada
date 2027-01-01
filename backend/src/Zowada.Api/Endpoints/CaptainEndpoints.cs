using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

public static class CaptainEndpoints
{
    public sealed record OnlineBody(bool Online, double? Lat, double? Lng);
    public sealed record PointBody(double Lat, double Lng);
    public sealed record AdvanceBody(OrderStatus To, string? Pin);

    public static void MapCaptain(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/captain").RequireAuthorization().Only(Role.Captain);

        g.MapGet("/state", (HttpContext c, Database db, OrderService os, SettingsService st) =>
        {
            var id = c.Me().Id;
            var active = os.List("o.CaptainId=@id AND o.Status IN (1,2,3,4)", new { id });
            return db.Read(s =>
            {
                var cap = s.One<Captain>("SELECT * FROM Captains WHERE UserId=@id", new { id })!;
                var day = st.Get().DayStart(Clock.Now);
                var f = s.One<Offer>("SELECT * FROM Offers WHERE CaptainId=@id AND State=0 AND ExpiresAt>@Now ORDER BY Id DESC LIMIT 1", new { id, Clock.Now });
                object? offer = null;
                if (f is not null)
                {
                    var o = s.Rows("SELECT o.Id AS OrderId,o.Number,o.DistanceM,o.CaptainFee,o.Tip,o.Total,o.Payment,o.AddressLine,o.Lat,o.Lng,r.Name AS RestaurantName,r.Icon AS RestaurantIcon,r.Address AS RestaurantAddress,r.Lat AS RestaurantLat,r.Lng AS RestaurantLng,(SELECT SUM(Qty) FROM OrderItems i WHERE i.OrderId=o.Id) AS ItemCount FROM Orders o JOIN Restaurants r ON r.Id=o.RestaurantId WHERE o.Id=@OrderId", new { f.OrderId })[0];
                    o["payment"] = ((PaymentMethod)(long)o["payment"]!).ToString();
                    o["id"] = f.Id; o["remainingMs"] = f.ExpiresAt - Clock.Now; o["totalMs"] = f.ExpiresAt - f.CreatedAt;
                    o["toRestaurantM"] = cap.Lat is { } la ? Geo.DistanceMeters(la, cap.Lng!.Value, (double)o["restaurantLat"]!, (double)o["restaurantLng"]!) : null;
                    offer = o;
                }
                return new
                {
                    captain = cap, offer, active,
                    today = s.Rows("SELECT COUNT(*) AS Count, COALESCE(SUM(CaptainFee+Tip),0) AS Earned FROM Orders WHERE CaptainId=@id AND Status=5 AND DeliveredAt>=@day", new { id, day })[0],
                    cashLimit = st.Get().CashLimit
                };
            });
        });

        g.MapPost("/online", (OnlineBody b, HttpContext c, Database db, Live live) =>
        {
            var id = c.Me().Id;
            db.Write(s =>
            {
                var cap = s.One<Captain>("SELECT * FROM Captains WHERE UserId=@id", new { id })!;
                if (b.Online && cap.Status != CaptainStatus.Approved) throw new AppException("status", "حسابك لم يُعتمد بعد", 403);
                if (!b.Online && s.Scalar<long>("SELECT COUNT(*) FROM Orders WHERE CaptainId=@id AND Status IN (1,2,3,4)", new { id }) > 0) throw new AppException("active", "أكمل الطلب الحالي قبل إيقاف الاستقبال");
                if (b is { Online: true, Lat: { } la, Lng: { } ln }) { Check.Point(la, ln); s.Exec("UPDATE Captains SET Lat=@la,Lng=@ln,LocationAt=@Now WHERE UserId=@id", new { la, ln, id, Clock.Now }); }
                s.Exec("UPDATE Captains SET IsOnline=@Online WHERE UserId=@id", new { b.Online, id });
                if (!b.Online) s.Exec("UPDATE Offers SET State=3 WHERE CaptainId=@id AND State=0", new { id });
            });
            live.ToStaff("captain", new { id, online = b.Online, b.Lat, b.Lng });
        });

        g.MapPost("/location", (PointBody b, HttpContext c, Database db, Live live) =>
        {
            Check.Point(b.Lat, b.Lng);
            var id = c.Me().Id;
            var orders = db.Write(s =>
            {
                s.Exec("UPDATE Captains SET Lat=@Lat,Lng=@Lng,LocationAt=@Now WHERE UserId=@id", new { b.Lat, b.Lng, id, Clock.Now });
                return s.Query<Order>("SELECT Id,CustomerId FROM Orders WHERE CaptainId=@id AND Status IN (1,2,3,4)", new { id });
            });
            foreach (var o in orders) live.ToUser(o.CustomerId, "location", new { orderId = o.Id, b.Lat, b.Lng });
            live.ToStaff("captain", new { id, online = true, b.Lat, b.Lng });
        });

        g.MapPost("/offers/{id:long}/accept", (long id, HttpContext c, OrderService os) => new { orderId = os.AcceptOffer(id, c.Me().Id).Id });
        g.MapPost("/offers/{id:long}/reject", (long id, HttpContext c, OrderService os) => os.RejectOffer(id, c.Me().Id));
        g.MapPost("/orders/{id:long}/advance", (long id, AdvanceBody b, HttpContext c, OrderService os) => os.ChangeStatus(id, b.To, c.Me(), null, b.Pin));
        g.MapPost("/orders/{id:long}/release", (long id, HttpContext c, OrderService os) => os.Release(id, c.Me().Id));
        g.MapGet("/history", (HttpContext c, int? page, OrderService os) => os.Page("o.CaptainId=@Id AND o.Status IN (5,6)", new { c.Me().Id }, page));

        g.MapGet("/earnings", (HttpContext c, Database db, SettingsService st) => db.Read(s =>
        {
            var id = c.Me().Id; var cfg = st.Get(); var off = cfg.UtcOffsetMinutes * 60000L; var from = cfg.DayStart(Clock.Now) - 6 * 86400000L;
            var days = s.Rows("SELECT (DeliveredAt+@off)/86400000 AS Day, COUNT(*) AS Count, SUM(CaptainFee+Tip) AS Earned FROM Orders WHERE CaptainId=@id AND Status=5 AND DeliveredAt>=@from GROUP BY 1", new { id, off, from }).ToDictionary(r => (long)r["day"]!);
            return new
            {
                days = Enumerable.Range(0, 7).Select(i => { var start = from + i * 86400000L; var k = (start + off) / 86400000; return new { at = start, count = days.TryGetValue(k, out var r) ? r["count"] : 0L, earned = r is null ? 0L : r["earned"] }; }),
                captain = s.One<Captain>("SELECT * FROM Captains WHERE UserId=@id", new { id })
            };
        }));
        g.MapGet("/ledger", (HttpContext c, int? page, Database db) => db.Read(s => s.Page("SELECT Id,Kind,Amount,Note,CreatedAt FROM CaptainLedger WHERE CaptainId=@Id ORDER BY CreatedAt DESC, Id DESC", new { c.Me().Id }, page)));
    }
}
