using System.Security.Cryptography;
using System.Text.Json;
using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Services;

public sealed record CartLine(long ItemId, int Qty, string[]? OptionIds, string? Notes);
public sealed record CartRequest(long RestaurantId, List<CartLine> Lines, long? AddressId, string? CouponCode, long Tip, PaymentMethod Payment, string? Notes, string? RequestId);

public static class Json
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    public static List<string> Strings(string json) => JsonSerializer.Deserialize<List<string>>(json) ?? [];
    public static List<OptionGroup> Options(string json) => JsonSerializer.Deserialize<List<OptionGroup>>(json, Web) ?? [];
}

public sealed class OrderService(Database db, SettingsService settings, Live live)
{
    // ---------- cart ----------

    private sealed record Priced(Restaurant R, List<OrderItem> Items, Quote Quote, Coupon? Coupon, string? CouponError, Address? Address, int DistanceM, int Eta);

    /// <summary>Prices are always taken from the database; the phone only sends ids and quantities.</summary>
    private Priced Price(Session s, long customerId, CartRequest q)
    {
        var cfg = settings.Get();
        var r = s.One<Restaurant>("SELECT * FROM Restaurants WHERE Id=@RestaurantId AND IsActive=1", new { q.RestaurantId }) ?? throw AppException.NotFound("المطعم");
        if (q.Lines is null || q.Lines.Count == 0) throw new AppException("empty", "السلة فارغة");
        if (q.Lines.Count > 60) throw new AppException("lines", "عدد الأصناف كبير جدًا");
        if (q.Tip is < 0 or > 1000000) throw new AppException("tip", "قيمة الإكرامية غير صحيحة");
        var items = new List<OrderItem>();
        foreach (var l in q.Lines)
        {
            if (l.Qty is < 1 or > 50) throw new AppException("qty", "الكمية بين 1 و 50");
            var m = s.One<MenuItem>("SELECT * FROM MenuItems WHERE Id=@ItemId AND RestaurantId=@RestaurantId", new { l.ItemId, q.RestaurantId }) ?? throw AppException.NotFound("أحد الأصناف");
            if (!m.IsAvailable) throw new AppException("unavailable", $"«{m.Name}» غير متوفر الآن، أزله من السلة لتكمل");
            var ids = (l.OptionIds ?? []).Distinct().ToList();
            var price = m.Price; var texts = new List<string>(); var used = 0;
            foreach (var g in Json.Options(m.OptionsJson))
            {
                var picked = g.Choices.Where(c => ids.Contains(c.Id)).ToList();
                if (picked.Count < g.Min || picked.Count > Math.Max(1, g.Max)) throw new AppException("options", $"راجع اختيار «{g.Name}» في {m.Name}");
                price += picked.Sum(c => c.Price); used += picked.Count;
                texts.AddRange(picked.Select(c => c.Name));
            }
            if (used != ids.Count) throw new AppException("options", $"تغيّرت خيارات «{m.Name}»، أضفه من جديد");
            items.Add(new OrderItem { ItemId = m.Id, Name = m.Name, Icon = m.Icon, ImageUrl = m.ImageUrl, Qty = l.Qty, UnitPrice = price, OptionsText = string.Join("، ", texts), OptionIds = string.Join(",", ids), Notes = Cut(l.Notes, 200) });
        }
        var subtotal = items.Sum(i => i.UnitPrice * i.Qty);
        var addr = q.AddressId is null ? null : s.One<Address>("SELECT * FROM Addresses WHERE Id=@AddressId AND UserId=@customerId", new { q.AddressId, customerId }) ?? throw AppException.NotFound("العنوان");
        var dist = addr is null ? 0 : Geo.DistanceMeters(r.Lat, r.Lng, addr.Lat, addr.Lng);
        Coupon? coupon = null; string? err = null;
        if (!string.IsNullOrWhiteSpace(q.CouponCode))
        {
            coupon = s.One<Coupon>("SELECT * FROM Coupons WHERE Code=@C", new { C = q.CouponCode.Trim().ToUpperInvariant() });
            if (coupon is null) err = "لا يوجد كوبون بهذا الرمز";
            else
            {
                var used = s.Scalar<int>("SELECT COUNT(*) FROM Orders WHERE CustomerId=@customerId AND CouponCode=@Code AND Status<>6", new { customerId, coupon.Code });
                err = Pricing.WhyInvalid(coupon, subtotal, used, Clock.Now);
                if (err is not null) coupon = null;
            }
        }
        var quote = Pricing.Calculate(subtotal, dist, q.Tip, cfg.Tariff, r.CommissionBp, coupon);
        return new(r, items, quote, coupon, err, addr, dist, Eta(r, dist));
    }

    public static int Eta(Restaurant r, int distanceM) => r.PrepMinutes + 5 + (int)Math.Ceiling(distanceM / 1000d / 25 * 60);
    private static string Cut(string? s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s[..n] : s; }

    public object QuoteCart(long customerId, CartRequest q)
    {
        using var s = db.Open();
        var p = Price(s, customerId, q);
        var cfg = settings.Get();
        return new { p.Quote, p.CouponError, coupon = p.Coupon?.Code, etaMinutes = p.Eta, p.DistanceM, belowMinimum = p.Quote.Subtotal < p.R.MinOrder ? p.R.MinOrder : 0, outOfRange = p.DistanceM > cfg.MaxRadiusKm * 1000 };
    }

    public object Place(long customerId, CartRequest q)
    {
        var cfg = settings.Get();
        if (cfg.OrdersPaused) throw new AppException("paused", cfg.PausedMessage);
        if (string.IsNullOrWhiteSpace(q.RequestId) || q.RequestId.Length > 64) throw new AppException("request", "حدّث التطبيق ثم أعد المحاولة");
        var fresh = true;
        var o = db.Write(s =>
        {
            // The same tap sent twice (weak network) returns the first order.
            if (s.One<Order>("SELECT * FROM Orders WHERE CustomerId=@customerId AND RequestId=@RequestId", new { customerId, q.RequestId }) is { } dup) { fresh = false; return dup; }
            var p = Price(s, customerId, q);
            if (!p.R.IsOpenAt(cfg.MinuteOfDay(Clock.Now))) throw new AppException("closed", "المطعم مغلق الآن");
            if (p.Address is null) throw new AppException("address", "اختر عنوان التوصيل");
            if (p.DistanceM > cfg.MaxRadiusKm * 1000) throw new AppException("range", "العنوان خارج نطاق توصيل هذا المطعم");
            if (p.CouponError is not null) throw new AppException("coupon", p.CouponError);
            if (p.Quote.Subtotal < p.R.MinOrder) throw new AppException("minimum", $"الحد الأدنى للطلب {p.R.MinOrder / 100m:#,0.##} {cfg.Currency}");
            var o = new Order
            {
                RequestId = q.RequestId, Number = "", CustomerId = customerId, RestaurantId = p.R.Id, Status = OrderStatus.Placed, Payment = q.Payment,
                Subtotal = p.Quote.Subtotal, DeliveryFee = p.Quote.DeliveryFee, ServiceFee = p.Quote.ServiceFee, Discount = p.Quote.Discount, Tip = p.Quote.Tip, Total = p.Quote.Total,
                CaptainFee = p.Quote.CaptainFee, Commission = p.Quote.Commission, CouponCode = p.Coupon?.Code, Notes = Cut(q.Notes, 300),
                AddressLine = p.Address.Line, AddressDetails = p.Address.Details, Lat = p.Address.Lat, Lng = p.Address.Lng, DistanceM = p.DistanceM,
                DeliveryPin = RandomNumberGenerator.GetInt32(1000, 10000).ToString(), EtaMinutes = p.Eta, CreatedAt = Clock.Now
            };
            o.Number = Guid.NewGuid().ToString("N");
            o.Id = s.Insert("Orders", o);
            o.Number = (10000 + o.Id).ToString();
            s.Exec("UPDATE Orders SET Number=@Number WHERE Id=@Id", new { o.Number, o.Id });
            foreach (var i in p.Items) { i.OrderId = o.Id; s.Insert("OrderItems", i); }
            if (o.Payment == PaymentMethod.Wallet) Wallet(s, customerId, -o.Total, $"دفع الطلب {o.Number}", o.Id);
            if (p.Coupon is not null) s.Exec("UPDATE Coupons SET UsedCount=UsedCount+1 WHERE Id=@Id", new { p.Coupon.Id });
            Event(s, o, customerId, "");
            return o;
        });
        if (fresh)
        {
            live.OrderChanged(o);
            live.NotifyStaff($"طلب جديد {o.Number}", $"بقيمة {o.Total / 100m:#,0.##} {cfg.Currency}", "order", o.Id, o.RestaurantId);
        }
        return new { o.Id, o.Number };
    }

    public static void Wallet(Session s, long userId, long amount, string note, long? orderId)
    {
        if (s.Exec("UPDATE Users SET WalletBalance=WalletBalance+@amount WHERE Id=@userId AND WalletBalance+@amount>=0", new { amount, userId }) == 0)
            throw new AppException("wallet", "رصيد المحفظة لا يكفي");
        s.Exec("INSERT INTO WalletTx (UserId,Amount,Note,OrderId,CreatedAt) VALUES (@userId,@amount,@note,@orderId,@Now)", new { userId, amount, note, orderId, Clock.Now });
    }

    private static void Event(Session s, Order o, long? by, string note) =>
        s.Exec("INSERT INTO OrderEvents (OrderId,Status,At,ByUserId,Note) VALUES (@Id,@Status,@Now,@by,@note)", new { o.Id, o.Status, Clock.Now, by, note });

    // ---------- status ----------

    public Order Load(Session s, long id) => s.One<Order>("SELECT * FROM Orders WHERE Id=@id", new { id }) ?? throw AppException.NotFound("الطلب");

    /// <summary>Who may see an order: its customer, its captain, its restaurant's managers, and office staff.</summary>
    public static void EnsureVisible(Order o, Me me)
    {
        var ok = me.IsOffice || o.CustomerId == me.Id || (me.Role == Role.Captain && o.CaptainId == me.Id) || (me.Role == Role.Manager && me.RestaurantId == o.RestaurantId);
        if (!ok) throw AppException.NotFound("الطلب");
    }

    public void ChangeStatus(long id, OrderStatus to, Me me, string? reason = null, string? pin = null)
    {
        string? pinError = null;
        var o = db.Write(s =>
        {
            var o = Load(s, id);
            EnsureVisible(o, me);
            if (!OrderFlow.Can(o.Status, to, me.Role))
                throw new AppException("flow", to == OrderStatus.Cancelled ? "لا يمكن إلغاء الطلب في هذه المرحلة، تواصل مع الدعم" : $"الطلب الآن «{OrderFlow.Label(o.Status)}» ولا يمكن نقله إلى «{OrderFlow.Label(to)}»", 409);
            if (to is OrderStatus.OnTheWay or OrderStatus.Arrived or OrderStatus.Delivered && o.CaptainId is null)
                throw new AppException("captain", "عيّن كابتن للطلب أولًا", 409);
            if (to == OrderStatus.Delivered && me.Role == Role.Captain)
            {
                if (o.PinAttempts >= 6) throw new AppException("pin_locked", "محاولات كثيرة، اطلب من الدعم إنهاء الطلب", 429);
                if (pin != o.DeliveryPin)
                {
                    s.Exec("UPDATE Orders SET PinAttempts=PinAttempts+1 WHERE Id=@id", new { id });
                    pinError = "رمز التسليم غير صحيح، اطلبه من العميل";
                    return o;
                }
            }
            var now = Clock.Now;
            o.Status = to;
            switch (to)
            {
                case OrderStatus.Preparing: o.AcceptedAt = now; break;
                case OrderStatus.Ready: o.ReadyAt = now; break;
                case OrderStatus.OnTheWay: o.PickedAt = now; break;
                case OrderStatus.Delivered: o.DeliveredAt = now; Settle(s, o); break;
                case OrderStatus.Cancelled: o.CancelledAt = now; o.CancelReason = Cut(reason, 200); Undo(s, o); break;
            }
            s.Update("Orders", o);
            Event(s, o, me.Id, Cut(reason, 200));
            return o;
        });
        if (pinError is not null) throw new AppException("pin", pinError);
        Announce(o, me.Role);
    }

    private static void Settle(Session s, Order o)
    {
        var cash = o.Payment == PaymentMethod.Cash ? o.Total : 0;
        s.Exec("UPDATE Captains SET Balance=Balance+@Earn, CashInHand=CashInHand+@cash, CompletedCount=CompletedCount+1 WHERE UserId=@CaptainId", new { Earn = o.CaptainFee + o.Tip, cash, o.CaptainId });
        Ledger(s, o.CaptainId!.Value, o.Id, "earning", o.CaptainFee, $"توصيل {o.Number}");
        if (o.Tip > 0) Ledger(s, o.CaptainId.Value, o.Id, "tip", o.Tip, $"إكرامية {o.Number}");
        if (cash > 0) Ledger(s, o.CaptainId.Value, o.Id, "cash", cash, $"نقد محصّل {o.Number}");
    }

    public static void Ledger(Session s, long captainId, long? orderId, string kind, long amount, string note) =>
        s.Exec("INSERT INTO CaptainLedger (CaptainId,OrderId,Kind,Amount,Note,CreatedAt) VALUES (@captainId,@orderId,@kind,@amount,@note,@Now)", new { captainId, orderId, kind, amount, note, Clock.Now });

    private static void Undo(Session s, Order o)
    {
        if (o.Payment == PaymentMethod.Wallet) Wallet(s, o.CustomerId, o.Total, $"استرجاع الطلب {o.Number}", o.Id);
        if (o.CouponCode is not null) s.Exec("UPDATE Coupons SET UsedCount=MAX(0,UsedCount-1) WHERE Code=@CouponCode", new { o.CouponCode });
        s.Exec("UPDATE Offers SET State=3 WHERE OrderId=@Id AND State=0", new { o.Id });
    }

    private void Announce(Order o, Role by)
    {
        live.OrderChanged(o);
        var (title, body) = o.Status switch
        {
            OrderStatus.Preparing => ("بدأ تحضير طلبك", "نبحث لك عن أقرب كابتن"),
            OrderStatus.Ready => ("طلبك جاهز", "بانتظار أن يستلمه الكابتن من المطعم"),
            OrderStatus.OnTheWay => ("طلبك في الطريق", "تابع الكابتن على الخريطة"),
            OrderStatus.Arrived => ("وصل الكابتن", $"أعطه رمز التسليم {o.DeliveryPin}"),
            OrderStatus.Delivered => ("بالعافية!", "كيف كانت الوجبة؟ قيّم طلبك"),
            _ => ("أُلغي الطلب", string.IsNullOrEmpty(o.CancelReason) ? $"الطلب {o.Number}" : o.CancelReason)
        };
        if (!(o.Status == OrderStatus.Cancelled && by == Role.Customer)) live.Notify(o.CustomerId, title, body, "order", o.Id);
        if (o.CaptainId is { } c && o.Status == OrderStatus.Ready) live.Notify(c, "الطلب جاهز للاستلام", $"الطلب {o.Number}", "order", o.Id);
        if (o.CaptainId is { } c2 && o.Status == OrderStatus.Cancelled) live.Notify(c2, "أُلغي الطلب", $"الطلب {o.Number}، لا تكمل التوصيل", "order", o.Id);
        if (o.Status == OrderStatus.Cancelled && by == Role.Customer) live.NotifyStaff($"ألغى العميل الطلب {o.Number}", o.CancelReason ?? "", "order", o.Id, o.RestaurantId);
        if (o.Status == OrderStatus.Cancelled) live.ToStaff("offerGone", new { orderId = o.Id });
    }

    public void AutoCancel()
    {
        var m = settings.Get().AutoCancelMinutes;
        if (m == 0) return;
        var old = db.Read(s => s.Query<Order>("SELECT Id FROM Orders WHERE Status=0 AND CreatedAt<@T", new { T = Clock.Now - m * 60000L }));
        foreach (var o in old) ChangeStatus(o.Id, OrderStatus.Cancelled, new Me(0, Role.Admin, "النظام", null), "لم يؤكد المطعم الطلب في الوقت المحدد");
    }

    // ---------- captain assignment ----------

    public void Assign(long orderId, long captainId, Me by)
    {
        long? previous = null;
        var o = db.Write(s =>
        {
            var o = Load(s, orderId);
            if (o.Status is not (OrderStatus.Preparing or OrderStatus.Ready or OrderStatus.OnTheWay)) throw new AppException("flow", "لا يمكن تعيين كابتن في هذه المرحلة", 409);
            _ = s.One<Captain>("SELECT * FROM Captains WHERE UserId=@captainId AND Status=1", new { captainId }) ?? throw AppException.NotFound("الكابتن");
            previous = o.CaptainId;
            Take(s, o, captainId, by.Id, "تعيين من الإدارة");
            return o;
        });
        live.OrderChanged(o);
        live.Notify(captainId, "أُسند إليك طلب", $"الطلب {o.Number}", "order", o.Id);
        if (previous is { } p && p != captainId) { live.ToUser(p, "order", new { o.Id, o.Number, o.Status, o.CaptainId, o.RestaurantId }); live.Notify(p, "نُقل الطلب إلى كابتن آخر", $"الطلب {o.Number}", "info"); }
        live.Notify(o.CustomerId, "كابتن طلبك جاهز", "تابع وصوله إلى المطعم", "order", o.Id);
    }

    private static void Take(Session s, Order o, long captainId, long by, string note)
    {
        o.CaptainId = captainId;
        s.Exec("UPDATE Orders SET CaptainId=@captainId, NoCaptainAlerted=0 WHERE Id=@Id", new { captainId, o.Id });
        s.Exec("UPDATE Offers SET State=3 WHERE OrderId=@Id AND State=0", new { o.Id });
        Event(s, o, by, note);
    }

    public Order AcceptOffer(long offerId, long captainId)
    {
        var o = db.Write(s =>
        {
            var f = s.One<Offer>("SELECT * FROM Offers WHERE Id=@offerId AND CaptainId=@captainId", new { offerId, captainId }) ?? throw AppException.NotFound("العرض");
            var o = Load(s, f.OrderId);
            if (f.State != OfferState.Pending || f.ExpiresAt < Clock.Now || o.CaptainId is not null || o.Status is not (OrderStatus.Preparing or OrderStatus.Ready))
                throw new AppException("gone", "انتهى هذا العرض", 409);
            Take(s, o, captainId, captainId, "قبل الكابتن الطلب");
            s.Exec("UPDATE Offers SET State=1 WHERE Id=@offerId", new { offerId });
            return o;
        });
        live.OrderChanged(o);
        live.Notify(o.CustomerId, "كابتن طلبك جاهز", "تابع وصوله إلى المطعم", "order", o.Id);
        return o;
    }

    public void RejectOffer(long offerId, long captainId) =>
        db.Write(s => { s.Exec("UPDATE Offers SET State=2 WHERE Id=@offerId AND CaptainId=@captainId AND State=0", new { offerId, captainId }); });

    /// <summary>The captain gives the order back before picking it up; the search for a captain starts again.</summary>
    public void Release(long orderId, long captainId)
    {
        var o = db.Write(s =>
        {
            var o = Load(s, orderId);
            if (o.CaptainId != captainId) throw AppException.NotFound("الطلب");
            if (o.Status is not (OrderStatus.Preparing or OrderStatus.Ready)) throw new AppException("flow", "استلمت الطلب بالفعل، تواصل مع الدعم", 409);
            o.CaptainId = null;
            s.Exec("UPDATE Orders SET CaptainId=NULL WHERE Id=@orderId", new { orderId });
            s.Exec("UPDATE Offers SET State=2 WHERE OrderId=@orderId AND CaptainId=@captainId", new { orderId, captainId });
            Event(s, o, captainId, "اعتذر الكابتن عن الطلب");
            return o;
        });
        live.OrderChanged(o);
        live.ToUser(captainId, "order", new { o.Id, o.Number, o.Status, o.CaptainId, o.RestaurantId });
    }

    // ---------- views ----------

    private const string ListSql = """
        SELECT o.Id,o.Number,o.Status,o.Payment,o.Total,o.Tip,o.CaptainFee,o.CreatedAt,o.DeliveredAt,o.CancelReason,o.EtaMinutes,o.DistanceM,o.AddressLine,o.Lat,o.Lng,o.RestaurantId,o.CaptainId,
          r.Name AS RestaurantName,r.Icon AS RestaurantIcon,r.Color AS RestaurantColor,r.ImageUrl AS RestaurantImage,r.Address AS RestaurantAddress,r.Lat AS RestaurantLat,r.Lng AS RestaurantLng,
          c.Name AS CustomerName,k.Name AS CaptainName,k.AvatarUrl AS CaptainAvatar,r.CoverUrl AS RestaurantCover,
          (SELECT SUM(Qty) FROM OrderItems i WHERE i.OrderId=o.Id) AS ItemCount,
          (SELECT GROUP_CONCAT(i.Qty||'× '||i.Name,'، ') FROM OrderItems i WHERE i.OrderId=o.Id) AS Summary,
          (SELECT FoodStars FROM Reviews v WHERE v.OrderId=o.Id) AS FoodStars
        FROM Orders o JOIN Restaurants r ON r.Id=o.RestaurantId JOIN Users c ON c.Id=o.CustomerId LEFT JOIN Users k ON k.Id=o.CaptainId
        """;

    private static void Names(Dictionary<string, object?> d)
    {
        d["status"] = ((OrderStatus)(long)d["status"]!).ToString();
        d["payment"] = ((PaymentMethod)(long)d["payment"]!).ToString();
    }

    public List<Dictionary<string, object?>> List(string where, object args, int limit = 40, int offset = 0)
    {
        var rows = db.Read(s => s.Rows($"{ListSql} WHERE {where} ORDER BY o.Id DESC LIMIT {limit} OFFSET {offset}", args));
        rows.ForEach(Names);
        return rows;
    }

    public PageOf Page(string where, object args, int? page) => db.Read(s => s.Page($"{ListSql} WHERE {where} ORDER BY o.Id DESC", args, page, Names));

    public object Detail(long id, Me me)
    {
        using var s = db.Open();
        var o = Load(s, id);
        EnsureVisible(o, me);
        var d = s.Rows($"{ListSql} WHERE o.Id=@id", new { id })[0];
        Names(d);
        foreach (var (k, v) in new Dictionary<string, object?>
        {
            ["subtotal"] = o.Subtotal, ["deliveryFee"] = o.DeliveryFee, ["serviceFee"] = o.ServiceFee, ["discount"] = o.Discount, ["couponCode"] = o.CouponCode,
            ["notes"] = o.Notes, ["addressDetails"] = o.AddressDetails, ["acceptedAt"] = o.AcceptedAt, ["readyAt"] = o.ReadyAt, ["pickedAt"] = o.PickedAt, ["cancelledAt"] = o.CancelledAt,
        }) d[k] = v;
        d["items"] = s.Query<OrderItem>("SELECT * FROM OrderItems WHERE OrderId=@id", new { id });
        d["events"] = s.Rows("SELECT e.Status,e.At,e.Note,u.Name AS ByName FROM OrderEvents e LEFT JOIN Users u ON u.Id=e.ByUserId WHERE e.OrderId=@id ORDER BY e.Id", new { id })
            .Select(e => { e["status"] = ((OrderStatus)(long)e["status"]!).ToString(); return e; }).ToList();
        d["unread"] = 0;
        var active = OrderFlow.IsActive(o.Status);
        d["restaurantPhone"] = s.Scalar<string>("SELECT Phone FROM Restaurants WHERE Id=@RestaurantId", new { o.RestaurantId });
        // Contact details are only shared while the order is running (office staff always see them).
        if (o.CaptainId is { } cid && (active || me.IsOffice || me.Role == Role.Captain))
            d["captain"] = s.Rows("SELECT u.Id,u.Name,u.Phone,u.AvatarUrl,c.Vehicle,c.PlateNo,c.Lat,c.Lng,c.LocationAt,c.RatingSum,c.RatingCount,c.CompletedCount FROM Captains c JOIN Users u ON u.Id=c.UserId WHERE u.Id=@cid", new { cid }).FirstOrDefault();
        if (me.IsOffice || (me.Role == Role.Captain && active)) d["customerPhone"] = s.Scalar<string>("SELECT Phone FROM Users WHERE Id=@CustomerId", new { o.CustomerId });
        if (me.Role == Role.Customer || me.IsOffice) d["deliveryPin"] = o.DeliveryPin;
        if (me.IsOffice || me.Role == Role.Manager) d["commission"] = o.Commission;
        if (me.Role is Role.Customer or Role.Manager) { d.Remove("captainFee"); }
        d["review"] = s.Rows("SELECT FoodStars,CaptainStars,Comment FROM Reviews WHERE OrderId=@id", new { id }).FirstOrDefault();
        return d;
    }
}
