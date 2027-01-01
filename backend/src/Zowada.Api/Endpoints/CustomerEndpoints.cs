using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

public static class CustomerEndpoints
{
    public sealed record AddressBody(string Label, string Line, string? Details, double Lat, double Lng, bool IsDefault);
    public sealed record ReasonBody(string? Reason);
    public sealed record ReviewBody(int FoodStars, int CaptainStars, string? Comment);
    public sealed record TextBody(string Body);
    public sealed record TicketBody(string Subject, string Body, long? OrderId);

    private static object Card(Restaurant r, AppSettings cfg, double? lat, double? lng, HashSet<long>? favs)
    {
        int? d = lat is { } a && lng is { } b && Geo.Valid(a, b) ? Geo.DistanceMeters(r.Lat, r.Lng, a, b) : null;
        return new
        {
            r.Id, r.Name, r.Description, r.CategoryId, r.Icon, r.Color, r.ImageUrl, r.CoverUrl, r.IsFeatured, r.MinOrder, r.RatingCount,
            rating = r.RatingCount == 0 ? 0 : Math.Round((double)r.RatingSum / r.RatingCount, 1),
            isOpen = r.IsOpenAt(cfg.MinuteOfDay(Clock.Now)), r.OpenFrom, r.OpenTo, distanceM = d,
            etaMinutes = OrderService.Eta(r, d ?? 0),
            deliveryFee = Pricing.Calculate(0, d ?? 0, 0, cfg.Tariff, 0, null).DeliveryFee,
            inRange = d is null || d <= cfg.MaxRadiusKm * 1000,
            isFavorite = favs?.Contains(r.Id) ?? false
        };
    }

    private static object ItemView(MenuItem m) => new { m.Id, m.RestaurantId, m.SectionId, m.Name, m.Description, m.Price, m.OldPrice, m.Icon, m.ImageUrl, m.Calories, m.IsAvailable, m.IsPopular, m.Sort, options = Json.Options(m.OptionsJson), images = Json.Strings(m.ImagesJson) };

    private static HashSet<long> Favs(Session s, HttpContext c) =>
        c.Items["me"] is Me m ? s.Query<Restaurant>("SELECT RestaurantId AS Id FROM Favorites WHERE UserId=@Id", new { m.Id }).Select(x => x.Id).ToHashSet() : [];

    public static void MapCustomer(this RouteGroupBuilder api)
    {
        // ---------- browsing works without an account ----------
        api.MapGet("/config", (SettingsService st, IConfiguration conf) => { var c = st.Get(); return new { demo = conf.GetValue<bool>("Seed:Demo"), c.AppName, c.Currency, c.SupportPhone, c.CenterLat, c.CenterLng, c.MapTileUrl, c.MapAttribution, c.OrdersPaused, c.PausedMessage, c.OfferSeconds, c.UtcOffsetMinutes }; });

        api.MapGet("/home", (HttpContext c, double? lat, double? lng, Database db, SettingsService st) => db.Read(s =>
        {
            var cfg = st.Get(); var favs = Favs(s, c);
            var rs = s.Query<Restaurant>("SELECT * FROM Restaurants WHERE IsActive=1 ORDER BY IsFeatured DESC, RatingSum*1.0/MAX(1,RatingCount) DESC");
            return new
            {
                categories = s.Query<Category>("SELECT * FROM Categories WHERE IsActive=1 ORDER BY Sort"),
                banners = s.Rows("SELECT Id,Title,Subtitle,Icon,Color,RestaurantId,CouponCode,ImageUrl,Layout FROM Banners WHERE IsActive=1 AND Status=0 AND StartsAt<=@Now AND (EndsAt=0 OR EndsAt>@Now) ORDER BY Sort,Id DESC LIMIT 12", new { Clock.Now }),
                restaurants = rs.Select(r => Card(r, cfg, lat, lng, favs)),
                popular = s.Rows("SELECT m.Id,m.RestaurantId,m.Name,m.Price,m.OldPrice,m.Icon,m.ImageUrl,r.Name AS RestaurantName FROM MenuItems m JOIN Restaurants r ON r.Id=m.RestaurantId WHERE m.IsPopular=1 AND m.IsAvailable=1 AND r.IsActive=1 ORDER BY (SELECT COALESCE(SUM(Qty),0) FROM OrderItems i WHERE i.ItemId=m.Id) DESC LIMIT 12")
            };
        }));

        api.MapGet("/restaurants/{id:long}", (long id, HttpContext c, double? lat, double? lng, Database db, SettingsService st) => db.Read(s =>
        {
            var r = s.One<Restaurant>("SELECT * FROM Restaurants WHERE Id=@id AND IsActive=1", new { id }) ?? throw AppException.NotFound("المطعم");
            return new
            {
                restaurant = Card(r, st.Get(), lat, lng, Favs(s, c)), r.Address, r.Phone,
                sections = s.Query<MenuSection>("SELECT * FROM MenuSections WHERE RestaurantId=@id ORDER BY Sort,Id", new { id }),
                items = s.Query<MenuItem>("SELECT * FROM MenuItems WHERE RestaurantId=@id ORDER BY Sort,Id", new { id }).Select(ItemView)
            };
        }));

        api.MapGet("/restaurants/{id:long}/reviews", (long id, int? page, Database db) => db.Read(s => s.Page("SELECT v.OrderId AS Id,v.FoodStars,v.Comment,v.CreatedAt,u.Name FROM Reviews v JOIN Users u ON u.Id=v.CustomerId WHERE v.RestaurantId=@id AND v.IsHidden=0 AND v.Comment<>'' ORDER BY v.CreatedAt DESC, v.OrderId DESC", new { id }, page)));

        api.MapGet("/search", (string q, HttpContext c, double? lat, double? lng, Database db, SettingsService st) => db.Read(s =>
        {
            var n = Text.Normalize(q); var cfg = st.Get(); var favs = Favs(s, c);
            if (n.Length < 2) return new { restaurants = Array.Empty<object>(), items = Array.Empty<object>() };
            var cats = s.Query<Category>("SELECT * FROM Categories").ToDictionary(x => x.Id, x => x.Name);
            var rs = s.Query<Restaurant>("SELECT * FROM Restaurants WHERE IsActive=1");
            var names = rs.ToDictionary(r => r.Id, r => r.Name);
            var hit = rs.Where(r => Text.Normalize(r.Name + " " + r.Description + " " + cats.GetValueOrDefault(r.CategoryId)).Contains(n)).Select(r => Card(r, cfg, lat, lng, favs)).ToArray();
            var items = s.Query<MenuItem>("SELECT * FROM MenuItems WHERE IsAvailable=1").Where(m => names.ContainsKey(m.RestaurantId) && Text.Normalize(m.Name + " " + m.Description).Contains(n)).Take(30)
                .Select(m => (object)new { m.Id, m.RestaurantId, m.Name, m.Price, m.OldPrice, m.Icon, m.ImageUrl, restaurantName = names[m.RestaurantId] }).ToArray();
            return new { restaurants = hit, items };
        }));

        // ---------- customer account ----------
        var u = api.MapGroup("").RequireAuthorization().Only(Role.Customer);
        u.MapGet("/addresses", (HttpContext c, Database db) => db.Read(s => s.Query<Address>("SELECT * FROM Addresses WHERE UserId=@Id ORDER BY IsDefault DESC, Id DESC", new { c.Me().Id })));
        u.MapPost("/addresses", (AddressBody b, HttpContext c, Database db) => SaveAddress(db, c.Me().Id, null, b));
        u.MapPut("/addresses/{id:long}", (long id, AddressBody b, HttpContext c, Database db) => SaveAddress(db, c.Me().Id, id, b));
        u.MapDelete("/addresses/{id:long}", (long id, HttpContext c, Database db) => db.Write(s =>
        {
            s.Exec("DELETE FROM Addresses WHERE Id=@id AND UserId=@U", new { id, U = c.Me().Id });
            s.Exec("UPDATE Addresses SET IsDefault=1 WHERE Id=(SELECT MAX(Id) FROM Addresses WHERE UserId=@U) AND NOT EXISTS (SELECT 1 FROM Addresses WHERE UserId=@U AND IsDefault=1)", new { U = c.Me().Id });
        }));

        u.MapPut("/favorites/{id:long}", (long id, HttpContext c, Database db) => db.Write(s => { s.Exec("INSERT OR IGNORE INTO Favorites (UserId,RestaurantId) SELECT @U,Id FROM Restaurants WHERE Id=@id", new { U = c.Me().Id, id }); }));
        u.MapDelete("/favorites/{id:long}", (long id, HttpContext c, Database db) => db.Write(s => { s.Exec("DELETE FROM Favorites WHERE UserId=@U AND RestaurantId=@id", new { U = c.Me().Id, id }); }));

        u.MapGet("/wallet", (HttpContext c, int? page, Database db) => db.Read(s => new
        {
            balance = s.Scalar<long>("SELECT WalletBalance FROM Users WHERE Id=@Id", new { c.Me().Id }),
            page = s.Page("SELECT Id,Amount,Note,OrderId,CreatedAt FROM WalletTx WHERE UserId=@Id ORDER BY Id DESC", new { c.Me().Id }, page)
        }));
        u.MapGet("/coupons", (Database db) => db.Read(s => s.Query<Coupon>("SELECT * FROM Coupons WHERE IsActive=1 AND StartsAt<=@Now AND (EndsAt=0 OR EndsAt>@Now) AND (UsageLimit=0 OR UsedCount<UsageLimit) ORDER BY Id", new { Clock.Now })
            .Select(k => new { k.Code, k.Description, k.Kind, k.Value, k.MinOrder, k.EndsAt })));

        u.MapPost("/cart/quote", (CartRequest q, HttpContext c, OrderService o) => o.QuoteCart(c.Me().Id, q));
        u.MapPost("/orders", (CartRequest q, HttpContext c, OrderService o) => o.Place(c.Me().Id, q));
        u.MapGet("/orders", (HttpContext c, int? page, bool? active, OrderService o) => o.Page($"o.CustomerId=@Id{(active == true ? " AND o.Status<5" : "")}", new { c.Me().Id }, page));
        u.MapPost("/orders/{id:long}/cancel", (long id, ReasonBody b, HttpContext c, OrderService o) => o.ChangeStatus(id, OrderStatus.Cancelled, c.Me(), b.Reason));
        u.MapPost("/orders/{id:long}/review", (long id, ReviewBody b, HttpContext c, Database db) => db.Write(s =>
        {
            Check.That(b.FoodStars is >= 1 and <= 5 && b.CaptainStars is >= 0 and <= 5, "اختر من نجمة إلى خمس نجوم");
            var o = s.One<Order>("SELECT * FROM Orders WHERE Id=@id AND CustomerId=@U", new { id, U = c.Me().Id }) ?? throw AppException.NotFound("الطلب");
            Check.That(o.Status == OrderStatus.Delivered, "يمكنك التقييم بعد استلام الطلب");
            Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Reviews WHERE OrderId=@id", new { id }) == 0, "قيّمت هذا الطلب من قبل");
            s.Exec("INSERT INTO Reviews (OrderId,RestaurantId,CaptainId,CustomerId,FoodStars,CaptainStars,Comment,CreatedAt) VALUES (@id,@RestaurantId,@CaptainId,@CustomerId,@FoodStars,@CaptainStars,@C,@Now)",
                new { id, o.RestaurantId, o.CaptainId, o.CustomerId, b.FoodStars, b.CaptainStars, C = Check.Text(b.Comment, "التعليق", 500, false), Clock.Now });
            s.Exec("UPDATE Restaurants SET RatingSum=RatingSum+@FoodStars, RatingCount=RatingCount+1 WHERE Id=@RestaurantId", new { b.FoodStars, o.RestaurantId });
            if (b.CaptainStars > 0) s.Exec("UPDATE Captains SET RatingSum=RatingSum+@CaptainStars, RatingCount=RatingCount+1 WHERE UserId=@CaptainId", new { b.CaptainStars, o.CaptainId });
        }));

        // ---------- shared by everyone who can see the order ----------
        var any = api.MapGroup("").RequireAuthorization();
        any.MapGet("/orders/{id:long}", (long id, HttpContext c, OrderService o) => o.Detail(id, c.Me()));
        any.MapGet("/orders/{id:long}/messages", (long id, HttpContext c, Database db, OrderService os) => db.Read(s =>
        {
            OrderService.EnsureVisible(os.Load(s, id), c.Me());
            return s.Rows("SELECT m.Id,m.SenderId,u.Name AS SenderName,m.Body,m.CreatedAt FROM Messages m JOIN Users u ON u.Id=m.SenderId WHERE m.OrderId=@id ORDER BY m.Id", new { id });
        }));
        any.MapPost("/orders/{id:long}/messages", (long id, TextBody b, HttpContext c, Database db, OrderService os, Live live) =>
        {
            var me = c.Me(); var body = Check.Text(b.Body, "الرسالة", 500); Order o = null!;
            var msg = db.Write(s =>
            {
                o = os.Load(s, id); OrderService.EnsureVisible(o, me);
                if (me.Role == Role.Manager) throw AppException.Forbidden();
                Check.That(OrderFlow.IsActive(o.Status), "انتهت المحادثة باكتمال الطلب");
                Check.That(o.CaptainId is not null, "تبدأ المحادثة بعد تعيين الكابتن");
                var now = Clock.Now;
                s.Exec("INSERT INTO Messages (OrderId,SenderId,Body,CreatedAt) VALUES (@id,@S,@body,@now)", new { id, S = me.Id, body, now });
                return new { id = s.Scalar<long>("SELECT last_insert_rowid()"), orderId = id, senderId = me.Id, senderName = me.Name, body, createdAt = now };
            });
            foreach (var to in new[] { o.CustomerId, o.CaptainId!.Value })
            {
                live.ToUser(to, "message", msg);
                if (to != me.Id) live.Notify(to, $"رسالة من {me.Name}", body, "chat", id);
            }
            if (me.IsOffice) live.ToUser(me.Id, "message", msg); else live.ToStaff("message", msg);
            return msg;
        });

        // ---------- support (customers and captains) ----------
        var t = api.MapGroup("/tickets").RequireAuthorization();
        t.MapGet("", (HttpContext c, int? page, Database db) => db.Read(s => s.Page("SELECT * FROM Tickets WHERE UserId=@Id ORDER BY UpdatedAt DESC, Id DESC", new { c.Me().Id }, page, r => r["status"] = ((TicketStatus)(long)r["status"]!).ToString())));
        t.MapPost("", (TicketBody b, HttpContext c, Database db, Live live) =>
        {
            var me = c.Me(); var subject = Check.Text(b.Subject, "عنوان المشكلة", 100); var body = Check.Text(b.Body, "تفاصيل المشكلة", 1000);
            var id = db.Write(s =>
            {
                if (b.OrderId is { } oid) { var o = s.One<Order>("SELECT * FROM Orders WHERE Id=@oid", new { oid }) ?? throw AppException.NotFound("الطلب"); OrderService.EnsureVisible(o, me); }
                var tid = s.Insert("Tickets", new Ticket { UserId = me.Id, OrderId = b.OrderId, Subject = subject, CreatedAt = Clock.Now, UpdatedAt = Clock.Now });
                s.Exec("INSERT INTO TicketMessages (TicketId,SenderId,IsStaff,Body,CreatedAt) VALUES (@tid,@S,0,@body,@Now)", new { tid, S = me.Id, body, Clock.Now });
                return tid;
            });
            live.NotifyStaff("تذكرة دعم جديدة", subject, "ticket", id);
            return new { id };
        });
        t.MapGet("/{id:long}", (long id, HttpContext c, Database db) => db.Read(s => TicketView(s, id, c.Me())));
        t.MapPost("/{id:long}/messages", (long id, TextBody b, HttpContext c, Database db, Live live) =>
        {
            var me = c.Me(); var body = Check.Text(b.Body, "الرسالة", 1000); Ticket tk = null!;
            db.Write(s =>
            {
                tk = s.One<Ticket>("SELECT * FROM Tickets WHERE Id=@id", new { id }) ?? throw AppException.NotFound("التذكرة");
                if (!me.IsOffice && tk.UserId != me.Id) throw AppException.NotFound("التذكرة");
                s.Exec("INSERT INTO TicketMessages (TicketId,SenderId,IsStaff,Body,CreatedAt) VALUES (@id,@S,@St,@body,@Now)", new { id, S = me.Id, St = me.IsOffice, body, Clock.Now });
                s.Exec("UPDATE Tickets SET Status=@S, UpdatedAt=@Now WHERE Id=@id", new { id, S = me.IsOffice ? TicketStatus.Answered : TicketStatus.Open, Clock.Now });
            });
            if (me.IsOffice) live.Notify(tk.UserId, "رد من الدعم", tk.Subject, "ticket", id); else live.NotifyStaff("رد جديد على تذكرة", tk.Subject, "ticket", id);
        });
    }

    public static object TicketView(Session s, long id, Me me)
    {
        var tk = s.One<Ticket>("SELECT * FROM Tickets WHERE Id=@id", new { id });
        if (tk is null || (!me.IsOffice && tk.UserId != me.Id)) throw AppException.NotFound("التذكرة");
        return new
        {
            ticket = tk,
            user = s.Rows("SELECT Id,Name,Phone,Realm FROM Users WHERE Id=@UserId", new { tk.UserId })[0],
            messages = s.Rows("SELECT m.Id,m.IsStaff,m.Body,m.CreatedAt,u.Name AS SenderName FROM TicketMessages m JOIN Users u ON u.Id=m.SenderId WHERE m.TicketId=@id ORDER BY m.Id", new { id })
        };
    }

    private static object SaveAddress(Database db, long userId, long? id, AddressBody b) => db.Write(s =>
    {
        Check.Point(b.Lat, b.Lng);
        var a = new Address { UserId = userId, Label = Check.Text(b.Label, "اسم العنوان", 30), Line = Check.Text(b.Line, "العنوان", 160), Details = Check.Text(b.Details, "التفاصيل", 160, false), Lat = b.Lat, Lng = b.Lng, IsDefault = b.IsDefault };
        if (s.Scalar<long>("SELECT COUNT(*) FROM Addresses WHERE UserId=@userId AND Id<>@X", new { userId, X = id ?? 0 }) == 0) a.IsDefault = true;
        if (a.IsDefault) s.Exec("UPDATE Addresses SET IsDefault=0 WHERE UserId=@userId", new { userId });
        if (id is { } i)
        {
            if (s.Scalar<long>("SELECT COUNT(*) FROM Addresses WHERE Id=@i AND UserId=@userId", new { i, userId }) == 0) throw AppException.NotFound("العنوان");
            a.Id = i; s.Update("Addresses", a);
        }
        else a.Id = s.Insert("Addresses", a);
        return a;
    });
}
