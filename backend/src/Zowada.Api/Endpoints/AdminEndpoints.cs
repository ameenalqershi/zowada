using System.Text.Json;
using System.Text.RegularExpressions;
using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

public static partial class AdminEndpoints
{
    public sealed record StatusBody(OrderStatus To, string? Reason);
    public sealed record AssignBody(long CaptainId);
    public sealed record CaptainStatusBody(CaptainStatus Status);
    public sealed record ActiveBody(bool IsActive);
    public sealed record AmountBody(long Amount, string? Note);
    public sealed record ItemBody(long RestaurantId, long SectionId, string Name, string? Description, long Price, long OldPrice, string Icon, string? ImageUrl, int Calories, bool IsAvailable, bool IsPopular, int Sort, List<OptionGroup>? Options, List<string>? Images);
    public sealed record StaffBody(string Name, string Phone, string? Password, Role Role, long? RestaurantId, bool IsActive);
    public sealed record BroadcastBody(string Audience, string Title, string Body);
    public sealed record PasswordOnly(string Password);
    public sealed record TicketStatusBody(TicketStatus Status);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")] private static partial Regex Hex();

    private static void Audit(Session s, Me me, string action, string details) =>
        s.Exec("INSERT INTO Audit (UserId,UserName,Action,Details,CreatedAt) VALUES (@Id,@Name,@action,@details,@Now)", new { me.Id, me.Name, action, details, Clock.Now });

    private static string? Image(string? url) => MediaEndpoints.CheckUrl(url);

    public static void MapAdmin(this RouteGroupBuilder api)
    {
        // Three levels: everyone on staff, the office (support + admin), and the admin alone.
        var staff = api.MapGroup("/admin").RequireAuthorization().Only(Role.Admin, Role.Support, Role.Manager);
        var office = api.MapGroup("/admin").RequireAuthorization().Only(Role.Admin, Role.Support);
        var admin = api.MapGroup("/admin").RequireAuthorization().Only(Role.Admin);

        // ---------- dashboard ----------
        staff.MapGet("/dashboard", (HttpContext c, int? days, Database db, SettingsService st) => db.Read(s =>
        {
            var me = c.Me(); var cfg = st.Get(); var n = Math.Clamp(days ?? 7, 1, 90); var off = cfg.UtcOffsetMinutes * 60000L; var today = cfg.DayStart(Clock.Now);
            var a = new { R = me.Role == Role.Manager ? me.RestaurantId ?? -1 : 0, off, today, from = today - (n - 1) * 86400000L, prev = today - 86400000L, Clock.Now };
            const string scope = "(@R=0 OR o.RestaurantId=@R)";
            Dictionary<string, object?> Sum(string range) => s.Rows($"SELECT COUNT(*) AS Orders, COALESCE(SUM(CASE WHEN Status=5 THEN Total END),0) AS Sales, COALESCE(SUM(CASE WHEN Status=5 THEN Commission+ServiceFee+DeliveryFee-CaptainFee-Discount END),0) AS Net, COALESCE(SUM(Status=5),0) AS Delivered, COALESCE(SUM(Status=6),0) AS Cancelled, COALESCE(AVG(CASE WHEN Status=5 THEN (DeliveredAt-CreatedAt)/60000.0 END),0) AS AvgMinutes FROM Orders o WHERE {scope} AND {range}", a)[0];
            var byDay = s.Rows($"SELECT (o.CreatedAt+@off)/86400000 AS Day, COUNT(*) AS Orders, COALESCE(SUM(CASE WHEN Status=5 THEN Total END),0) AS Sales FROM Orders o WHERE {scope} AND o.CreatedAt>=@from GROUP BY 1", a).ToDictionary(r => (long)r["day"]!);
            var byHour = s.Rows($"SELECT ((o.CreatedAt+@off)/3600000)%24 AS Hour, COUNT(*) AS Orders FROM Orders o WHERE {scope} AND o.CreatedAt>=@from GROUP BY 1", a).ToDictionary(r => (long)r["hour"]!, r => (long)r["orders"]!);
            var r = new Dictionary<string, object?>
            {
                ["today"] = Sum("o.CreatedAt>=@today"),
                // Compared with the same hours of yesterday, so a half day is not set against a full one.
                ["yesterday"] = Sum("o.CreatedAt>=@prev AND o.CreatedAt<@Now-86400000"),
                ["period"] = Sum("o.CreatedAt>=@from"),
                ["series"] = Enumerable.Range(0, n).Select(i => { var at = a.from + i * 86400000L; byDay.TryGetValue((at + off) / 86400000, out var d); return new { at, orders = d?["orders"] ?? 0L, sales = d?["sales"] ?? 0L }; }),
                ["hours"] = Enumerable.Range(0, 24).Select(h => byHour.GetValueOrDefault(h)),
                ["live"] = s.Rows($"SELECT Status, COUNT(*) AS Count FROM Orders o WHERE {scope} AND Status<5 GROUP BY 1", a).ToDictionary(x => ((OrderStatus)(long)x["status"]!).ToString(), x => x["count"]),
                ["topItems"] = s.Rows($"SELECT i.Name,i.Icon,SUM(i.Qty) AS Qty,SUM(i.Qty*i.UnitPrice) AS Sales FROM OrderItems i JOIN Orders o ON o.Id=i.OrderId WHERE {scope} AND o.Status=5 AND o.CreatedAt>=@from GROUP BY i.ItemId ORDER BY Qty DESC LIMIT 5", a),
            };
            if (me.IsOffice)
            {
                r["topRestaurants"] = s.Rows("SELECT r.Id,r.Name,r.Icon,COUNT(*) AS Orders,SUM(o.Total) AS Sales FROM Orders o JOIN Restaurants r ON r.Id=o.RestaurantId WHERE o.Status=5 AND o.CreatedAt>=@from GROUP BY r.Id ORDER BY Sales DESC LIMIT 5", a);
                r["counts"] = s.Rows("SELECT (SELECT COUNT(*) FROM Captains WHERE IsOnline=1 AND Status=1) AS Online,(SELECT COUNT(*) FROM Captains WHERE Status=1) AS Captains,(SELECT COUNT(*) FROM Captains WHERE Status=0) AS PendingCaptains,(SELECT COUNT(*) FROM Tickets WHERE Status=0) AS OpenTickets,(SELECT COUNT(*) FROM Banners WHERE Status=1) AS PendingAds,(SELECT COUNT(*) FROM TopUps WHERE Status=0) AS PendingTopUps,(SELECT COUNT(*) FROM Users WHERE Realm='customer') AS Customers,(SELECT COUNT(*) FROM Orders WHERE Status IN (1,2) AND CaptainId IS NULL) AS Unassigned")[0];
            }
            return r;
        }));

        // ---------- orders ----------
        staff.MapGet("/orders", (HttpContext c, string? group, string? q, int? page, OrderService os) =>
        {
            var me = c.Me();
            var w = group switch { "new" => "o.Status=0", "preparing" => "o.Status IN (1,2)", "delivery" => "o.Status IN (3,4)", "active" => "o.Status<5", "done" => "o.Status=5", "cancelled" => "o.Status=6", _ => "1=1" };
            var text = (q ?? "").Trim();
            return os.Page($"{w} AND (@R=0 OR o.RestaurantId=@R) AND (@text='' OR o.Number=@text OR c.Name LIKE '%'||@text||'%' OR r.Name LIKE '%'||@text||'%' OR (@R=0 AND c.Phone LIKE '%'||@text||'%'))",
                new { R = me.Role == Role.Manager ? me.RestaurantId ?? -1 : 0, text }, page);
        });
        staff.MapPost("/orders/{id:long}/status", (long id, StatusBody b, HttpContext c, OrderService os, Database db) =>
        {
            if (b.To == OrderStatus.Cancelled) Check.Text(b.Reason, "سبب الإلغاء", 200);
            os.ChangeStatus(id, b.To, c.Me(), b.Reason);
            db.Write(s => Audit(s, c.Me(), $"نقل الطلب إلى «{OrderFlow.Label(b.To)}»", $"الطلب {10000 + id} {b.Reason}"));
        });
        office.MapPost("/orders/{id:long}/assign", (long id, AssignBody b, HttpContext c, OrderService os, Database db) =>
        {
            os.Assign(id, b.CaptainId, c.Me());
            db.Write(s => Audit(s, c.Me(), "تعيين كابتن", $"الطلب {10000 + id}"));
        });

        // ---------- captains ----------
        office.MapGet("/captains", (Database db) => db.Read(s => s.Rows("SELECT u.Id,u.Name,u.Phone,u.AvatarUrl,u.IsActive,u.CreatedAt,c.Vehicle,c.PlateNo,c.NationalId,c.Status,c.IsOnline,c.Lat,c.Lng,c.LocationAt,c.CashInHand,c.Balance,c.RatingSum,c.RatingCount,c.CompletedCount,(SELECT COUNT(*) FROM Orders o WHERE o.CaptainId=u.Id AND o.Status IN (1,2,3,4)) AS ActiveOrders FROM Captains c JOIN Users u ON u.Id=c.UserId ORDER BY c.Status, c.IsOnline DESC, u.Name")
            .Select(r => { r["status"] = ((CaptainStatus)(long)r["status"]!).ToString(); return r; })));
        office.MapGet("/captains/{id:long}/ledger", (long id, int? page, Database db) => db.Read(s => s.Page("SELECT Id,Kind,Amount,Note,CreatedAt FROM CaptainLedger WHERE CaptainId=@id ORDER BY CreatedAt DESC, Id DESC", new { id }, page)));
        office.MapPost("/captains/{id:long}/status", (long id, CaptainStatusBody b, HttpContext c, Database db, Live live) =>
        {
            db.Write(s =>
            {
                Check.That(s.Exec("UPDATE Captains SET Status=@Status, IsOnline=CASE WHEN @Status=1 THEN IsOnline ELSE 0 END WHERE UserId=@id", new { b.Status, id }) > 0, "الكابتن غير موجود");
                Audit(s, c.Me(), "حالة كابتن", $"{s.Scalar<string>("SELECT Name FROM Users WHERE Id=@id", new { id })}: {b.Status}");
            });
            live.Notify(id, b.Status switch { CaptainStatus.Approved => "تم اعتماد حسابك", CaptainStatus.Rejected => "لم يُقبل طلب انضمامك", CaptainStatus.Suspended => "أُوقف حسابك مؤقتًا", _ => "حسابك قيد المراجعة" }, b.Status == CaptainStatus.Approved ? "فعّل الاستقبال لتبدأ العمل" : "تواصل مع الإدارة للتفاصيل", "captain");
        });
        admin.MapPost("/captains/{id:long}/settle", (long id, HttpContext c, Database db, Live live) =>
        {
            var net = db.Write(s =>
            {
                var cap = s.One<Captain>("SELECT * FROM Captains WHERE UserId=@id", new { id }) ?? throw AppException.NotFound("الكابتن");
                Check.That(cap.Balance != 0 || cap.CashInHand != 0, "لا يوجد ما يُسوّى");
                var n = cap.Balance - cap.CashInHand;
                s.Exec("UPDATE Captains SET Balance=0, CashInHand=0 WHERE UserId=@id", new { id });
                OrderService.Ledger(s, id, null, "settlement", n, n >= 0 ? "تسوية: دُفع للكابتن" : "تسوية: سلّم الكابتن النقد");
                Audit(s, c.Me(), "تسوية كابتن", $"{s.Scalar<string>("SELECT Name FROM Users WHERE Id=@id", new { id })}: {n / 100m:#,0.##}");
                return n;
            });
            live.Notify(id, "تمت تسوية حسابك", net >= 0 ? $"المبلغ المدفوع لك {net / 100m:#,0.##}" : $"المبلغ الذي سلّمته {-net / 100m:#,0.##}", "wallet");
            return new { net };
        });

        // ---------- customers ----------
        office.MapGet("/customers", (string? q, int? page, Database db) => db.Read(s => s.Page("SELECT u.Id,u.Name,u.Phone,u.AvatarUrl,u.IsActive,u.WalletBalance,u.CreatedAt,(SELECT COUNT(*) FROM Orders o WHERE o.CustomerId=u.Id) AS Orders,(SELECT COALESCE(SUM(Total),0) FROM Orders o WHERE o.CustomerId=u.Id AND o.Status=5) AS Spent FROM Users u WHERE u.Realm='customer' AND (@t='' OR u.Name LIKE '%'||@t||'%' OR u.Phone LIKE '%'||@t||'%') ORDER BY u.Id DESC", new { t = (q ?? "").Trim() }, page)));
        office.MapGet("/customers/{id:long}/orders", (long id, int? page, OrderService os) => os.Page("o.CustomerId=@id", new { id }, page));
        office.MapPost("/customers/{id:long}/active", (long id, ActiveBody b, HttpContext c, Database db) => db.Write(s =>
        {
            Check.That(s.Exec("UPDATE Users SET IsActive=@IsActive WHERE Id=@id AND Realm='customer'", new { b.IsActive, id }) > 0, "العميل غير موجود");
            if (!b.IsActive) AuthService.EndSessions(s, id);
            Audit(s, c.Me(), b.IsActive ? "تفعيل عميل" : "إيقاف عميل", s.Scalar<string>("SELECT Name FROM Users WHERE Id=@id", new { id })!);
        }));
        admin.MapPost("/customers/{id:long}/wallet", (long id, AmountBody b, HttpContext c, Database db, Live live) =>
        {
            Check.That(b.Amount != 0 && Math.Abs(b.Amount) <= 1_000_000_00, "اكتب مبلغًا صحيحًا لا يتجاوز 1,000,000");
            var note = Check.Text(b.Note, "السبب", 100);
            db.Write(s =>
            {
                Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Users WHERE Id=@id AND Realm='customer'", new { id }) == 1, "العميل غير موجود");
                OrderService.Wallet(s, id, b.Amount, note, null);
                Audit(s, c.Me(), "تعديل محفظة", $"{s.Scalar<string>("SELECT Name FROM Users WHERE Id=@id", new { id })}: {b.Amount / 100m:+#,0.##;-#,0.##} ({note})");
            });
            live.Notify(id, b.Amount > 0 ? "أُضيف رصيد إلى محفظتك" : "خُصم رصيد من محفظتك", $"{Math.Abs(b.Amount) / 100m:#,0.##}: {note}", "wallet");
        });

        // ---------- restaurants and menus ----------
        staff.MapGet("/restaurants", (HttpContext c, Database db) => db.Read(s => s.Query<Restaurant>("SELECT * FROM Restaurants WHERE @R=0 OR Id=@R ORDER BY IsActive DESC, Name", new { R = c.Me().Role == Role.Manager ? c.Me().RestaurantId ?? -1 : 0 })));
        staff.MapPost("/restaurants", (Restaurant b, HttpContext c, Database db) =>
        {
            var me = c.Me();
            b.Name = Check.Text(b.Name, "اسم المطعم", 60); b.Description = Check.Text(b.Description, "الوصف", 200, false); b.Address = Check.Text(b.Address, "عنوان المطعم", 160);
            b.Phone = Check.Text(b.Phone, "الهاتف", 20, false); b.ImageUrl = Image(b.ImageUrl); b.CoverUrl = Image(b.CoverUrl); b.Icon = Check.Text(b.Icon, "الأيقونة", 40);
            Check.Point(b.Lat, b.Lng);
            Check.That(Hex().IsMatch(b.Color), "اختر لونًا"); Check.That(b.OpenFrom is >= 0 and <= 1440 && b.OpenTo is >= 0 and <= 1440, "ساعات العمل غير صحيحة");
            Check.That(b.PrepMinutes is >= 1 and <= 240, "مدة التحضير بين 1 و 240 دقيقة"); Check.That(b.MinOrder >= 0, "الحد الأدنى غير صحيح"); Check.That(b.CommissionBp is >= 0 and <= 5000, "العمولة بين 0 و 50%");
            return db.Write(s =>
            {
                Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Categories WHERE Id=@CategoryId", new { b.CategoryId }) == 1, "اختر تصنيف المطعم");
                if (b.Id == 0)
                {
                    if (!me.IsOffice) throw AppException.Forbidden();
                    b.CreatedAt = Clock.Now; b.RatingSum = b.RatingCount = 0;
                    b.Id = s.Insert("Restaurants", b);
                    s.Insert("MenuSections", new MenuSection { RestaurantId = b.Id, Name = "القائمة", Sort = 1 });
                }
                else
                {
                    me.EnsureRestaurant(b.Id);
                    var old = s.One<Restaurant>("SELECT * FROM Restaurants WHERE Id=@Id", new { b.Id }) ?? throw AppException.NotFound("المطعم");
                    b.CreatedAt = old.CreatedAt; b.RatingSum = old.RatingSum; b.RatingCount = old.RatingCount;
                    // A manager cannot change the contract terms.
                    if (me.Role != Role.Admin) b.CommissionBp = old.CommissionBp;
                    if (!me.IsOffice) { b.IsActive = old.IsActive; b.IsFeatured = old.IsFeatured; }
                    s.Update("Restaurants", b);
                }
                Audit(s, me, "حفظ مطعم", b.Name);
                return b;
            });
        });
        staff.MapPost("/restaurants/{id:long}/open", (long id, ActiveBody b, HttpContext c, Database db) => { c.Me().EnsureRestaurant(id); db.Write(s => { s.Exec("UPDATE Restaurants SET IsOpen=@IsActive WHERE Id=@id", new { b.IsActive, id }); }); });
        staff.MapGet("/restaurants/{id:long}/menu", (long id, HttpContext c, Database db) =>
        {
            c.Me().EnsureRestaurant(id);
            return db.Read(s => new
            {
                sections = s.Query<MenuSection>("SELECT * FROM MenuSections WHERE RestaurantId=@id ORDER BY Sort,Id", new { id }),
                items = s.Query<MenuItem>("SELECT * FROM MenuItems WHERE RestaurantId=@id ORDER BY Sort,Id", new { id }).Select(m => new { m.Id, m.RestaurantId, m.SectionId, m.Name, m.Description, m.Price, m.OldPrice, m.Icon, m.ImageUrl, m.Calories, m.IsAvailable, m.IsPopular, m.Sort, options = Json.Options(m.OptionsJson), images = Json.Strings(m.ImagesJson) })
            });
        });
        staff.MapPost("/sections", (MenuSection b, HttpContext c, Database db) => db.Write(s =>
        {
            c.Me().EnsureRestaurant(b.RestaurantId); b.Name = Check.Text(b.Name, "اسم القسم", 40);
            if (b.Id == 0) b.Id = s.Insert("MenuSections", b);
            else Check.That(s.Exec("UPDATE MenuSections SET Name=@Name, Sort=@Sort WHERE Id=@Id AND RestaurantId=@RestaurantId", b) > 0, "القسم غير موجود");
            return b;
        }));
        staff.MapDelete("/sections/{id:long}", (long id, HttpContext c, Database db) => db.Write(s =>
        {
            var x = s.One<MenuSection>("SELECT * FROM MenuSections WHERE Id=@id", new { id }) ?? throw AppException.NotFound("القسم");
            c.Me().EnsureRestaurant(x.RestaurantId);
            Check.That(s.Scalar<long>("SELECT COUNT(*) FROM MenuItems WHERE SectionId=@id", new { id }) == 0, "انقل أصناف القسم أو احذفها أولًا");
            s.Exec("DELETE FROM MenuSections WHERE Id=@id", new { id });
        }));
        staff.MapPost("/items", (ItemBody b, HttpContext c, Database db) => SaveItem(db, c.Me(), 0, b));
        staff.MapPut("/items/{id:long}", (long id, ItemBody b, HttpContext c, Database db) => SaveItem(db, c.Me(), id, b));
        staff.MapPost("/items/{id:long}/available", (long id, ActiveBody b, HttpContext c, Database db) => db.Write(s =>
        {
            var m = s.One<MenuItem>("SELECT * FROM MenuItems WHERE Id=@id", new { id }) ?? throw AppException.NotFound("الصنف");
            c.Me().EnsureRestaurant(m.RestaurantId);
            s.Exec("UPDATE MenuItems SET IsAvailable=@IsActive WHERE Id=@id", new { b.IsActive, id });
        }));
        staff.MapDelete("/items/{id:long}", (long id, HttpContext c, Database db) => db.Write(s =>
        {
            var m = s.One<MenuItem>("SELECT * FROM MenuItems WHERE Id=@id", new { id }) ?? throw AppException.NotFound("الصنف");
            c.Me().EnsureRestaurant(m.RestaurantId);
            s.Exec("DELETE FROM MenuItems WHERE Id=@id", new { id });
            Audit(s, c.Me(), "حذف صنف", m.Name);
        }));

        // ---------- catalogue extras ----------
        staff.MapGet("/categories", (Database db) => db.Read(s => s.Query<Category>("SELECT * FROM Categories ORDER BY Sort")));
        admin.MapPost("/categories", (Category b, HttpContext c, Database db) => db.Write(s =>
        {
            b.Name = Check.Text(b.Name, "اسم التصنيف", 30); b.Icon = Check.Text(b.Icon, "الأيقونة", 40);
            if (b.Id == 0) b.Id = s.Insert("Categories", b); else s.Update("Categories", b);
            Audit(s, c.Me(), "حفظ تصنيف", b.Name); return b;
        }));
        admin.MapDelete("/categories/{id:long}", (long id, HttpContext c, Database db) => db.Write(s =>
        {
            Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Restaurants WHERE CategoryId=@id", new { id }) == 0, "توجد مطاعم في هذا التصنيف");
            s.Exec("DELETE FROM Categories WHERE Id=@id", new { id }); Audit(s, c.Me(), "حذف تصنيف", id.ToString());
        }));
        office.MapGet("/coupons", (Database db) => db.Read(s => s.Query<Coupon>("SELECT * FROM Coupons ORDER BY Id DESC")));
        admin.MapPost("/coupons", (Coupon b, HttpContext c, Database db) => db.Write(s =>
        {
            b.Code = Check.Text(b.Code, "رمز الكوبون", 20).ToUpperInvariant(); b.Description = Check.Text(b.Description, "وصف الكوبون", 100);
            Check.That(b.Code.All(char.IsLetterOrDigit), "رمز الكوبون حروف وأرقام فقط");
            Check.That(b.Kind == CouponKind.FreeDelivery || b.Value > 0, "اكتب قيمة الخصم"); Check.That(b.Kind != CouponKind.Percent || b.Value <= 100, "النسبة حتى 100%");
            Check.That(b.MinOrder >= 0 && b.MaxDiscount >= 0 && b.UsageLimit >= 0 && b.PerUserLimit >= 0, "القيم لا تكون سالبة"); Check.That(b.EndsAt == 0 || b.EndsAt > b.StartsAt, "تاريخ الانتهاء قبل البداية");
            Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Coupons WHERE Code=@Code AND Id<>@Id", new { b.Code, b.Id }) == 0, "يوجد كوبون بهذا الرمز");
            if (b.Id == 0) { b.UsedCount = 0; b.Id = s.Insert("Coupons", b); }
            else { b.UsedCount = s.Scalar<int>("SELECT UsedCount FROM Coupons WHERE Id=@Id", new { b.Id }); s.Update("Coupons", b); }
            Audit(s, c.Me(), "حفظ كوبون", b.Code); return b;
        }));
        admin.MapDelete("/coupons/{id:long}", (long id, HttpContext c, Database db) => db.Write(s => { s.Exec("DELETE FROM Coupons WHERE Id=@id", new { id }); Audit(s, c.Me(), "حذف كوبون", id.ToString()); }));
        // ---------- reviews, support, messages ----------
        staff.MapGet("/reviews", (HttpContext c, int? page, bool? low, Database db) => db.Read(s => s.Page("SELECT v.*,o.Number,r.Name AS RestaurantName,u.Name AS CustomerName,k.Name AS CaptainName FROM Reviews v JOIN Orders o ON o.Id=v.OrderId JOIN Restaurants r ON r.Id=v.RestaurantId JOIN Users u ON u.Id=v.CustomerId LEFT JOIN Users k ON k.Id=v.CaptainId WHERE (@R=0 OR v.RestaurantId=@R) AND (@L=0 OR v.FoodStars<=3 OR v.CaptainStars BETWEEN 1 AND 3) ORDER BY v.CreatedAt DESC, v.OrderId DESC", new { R = c.Me().Role == Role.Manager ? c.Me().RestaurantId ?? -1 : 0, L = low == true }, page)));
        office.MapPost("/reviews/{id:long}/visible", (long id, ActiveBody b, HttpContext c, Database db) => db.Write(s => { s.Exec("UPDATE Reviews SET IsHidden=@H WHERE OrderId=@id", new { H = !b.IsActive, id }); Audit(s, c.Me(), b.IsActive ? "إظهار تقييم" : "إخفاء تقييم", $"الطلب {10000 + id}"); }));
        office.MapGet("/tickets", (int? page, TicketStatus? status, Database db) => db.Read(s => s.Page("SELECT t.*,u.Name AS UserName,u.Realm FROM Tickets t JOIN Users u ON u.Id=t.UserId WHERE @st IS NULL OR t.Status=@st ORDER BY t.Status, t.UpdatedAt DESC, t.Id DESC", new { st = (long?)status }, page, r => r["status"] = ((TicketStatus)(long)r["status"]!).ToString())));
        office.MapPost("/tickets/{id:long}/status", (long id, TicketStatusBody b, Database db) => db.Write(s => { s.Exec("UPDATE Tickets SET Status=@Status WHERE Id=@id", new { b.Status, id }); }));
        admin.MapPost("/broadcast", (BroadcastBody b, HttpContext c, Database db, Live live) =>
        {
            Check.That(b.Audience is "customer" or "captain", "اختر المستلمين");
            var title = Check.Text(b.Title, "العنوان", 60); var body = Check.Text(b.Body, "نص الإشعار", 200);
            var ids = db.Write(s => { Audit(s, c.Me(), "إشعار جماعي", title); return s.Query<User>("SELECT Id FROM Users WHERE Realm=@Audience AND IsActive=1", new { b.Audience }); });
            foreach (var u in ids) live.Notify(u.Id, title, body, "offer");
            return new { sent = ids.Count };
        });

        // ---------- reports ----------
        office.MapGet("/reports", (int? days, Database db, SettingsService st) => db.Read(s =>
        {
            var a = new { from = st.Get().DayStart(Clock.Now) - (Math.Clamp(days ?? 30, 1, 366) - 1) * 86400000L };
            return new
            {
                totals = s.Rows("SELECT COUNT(*) AS Orders,COALESCE(SUM(Subtotal),0) AS Food,COALESCE(SUM(DeliveryFee),0) AS Delivery,COALESCE(SUM(ServiceFee),0) AS Service,COALESCE(SUM(Discount),0) AS Discount,COALESCE(SUM(Tip),0) AS Tips,COALESCE(SUM(Commission),0) AS Commission,COALESCE(SUM(CaptainFee),0) AS CaptainFees,COALESCE(SUM(Total),0) AS Total,COALESCE(SUM(Commission+ServiceFee+DeliveryFee-CaptainFee-Discount),0) AS Net,COALESCE(SUM(CASE WHEN Payment=0 THEN Total END),0) AS Cash,COALESCE(SUM(CASE WHEN Payment=1 THEN Total END),0) AS Wallet FROM Orders WHERE Status=5 AND DeliveredAt>=@from", a)[0],
                restaurants = s.Rows("SELECT r.Id,r.Name,COUNT(*) AS Orders,SUM(o.Subtotal) AS Food,SUM(o.Commission) AS Commission,SUM(o.Subtotal-o.Commission) AS Due FROM Orders o JOIN Restaurants r ON r.Id=o.RestaurantId WHERE o.Status=5 AND o.DeliveredAt>=@from GROUP BY r.Id ORDER BY Food DESC", a),
                captains = s.Rows("SELECT u.Id,u.Name,COUNT(*) AS Orders,SUM(o.CaptainFee+o.Tip) AS Earned,AVG((o.DeliveredAt-o.PickedAt)/60000.0) AS AvgMinutes FROM Orders o JOIN Users u ON u.Id=o.CaptainId WHERE o.Status=5 AND o.DeliveredAt>=@from GROUP BY u.Id ORDER BY Orders DESC", a)
            };
        }));

        // ---------- team, settings, audit ----------
        admin.MapGet("/staff", (Database db) => db.Read(s => s.Rows("SELECT u.Id,u.Name,u.Phone,u.Role,u.RestaurantId,u.IsActive,r.Name AS RestaurantName FROM Users u LEFT JOIN Restaurants r ON r.Id=u.RestaurantId WHERE u.Realm='staff' ORDER BY u.Role DESC,u.Name")
            .Select(r => { r["role"] = ((Role)(long)r["role"]!).ToString(); return r; })));
        admin.MapPost("/staff", (StaffBody b, HttpContext c, Database db) => SaveStaff(db, c.Me(), 0, b));
        admin.MapPut("/staff/{id:long}", (long id, StaffBody b, HttpContext c, Database db) => SaveStaff(db, c.Me(), id, b));
        admin.MapPost("/captains/{id:long}/password", (long id, PasswordOnly b, HttpContext c, Database db) => db.Write(s =>
        {
            Check.That(s.Exec("UPDATE Users SET PasswordHash=@H WHERE Id=@id AND Realm='captain'", new { H = AuthService.HashPassword(b.Password), id }) > 0, "الكابتن غير موجود");
            AuthService.EndSessions(s, id); Audit(s, c.Me(), "كلمة مرور كابتن", s.Scalar<string>("SELECT Name FROM Users WHERE Id=@id", new { id })!);
        }));
        admin.MapGet("/settings", (SettingsService st) => st.Get());
        admin.MapPut("/settings", (AppSettings b, HttpContext c, SettingsService st, Database db) => { st.Save(b); db.Write(s => Audit(s, c.Me(), "حفظ الإعدادات", "")); return b; });
        admin.MapGet("/audit", (int? page, Database db) => db.Read(s => s.Page("SELECT * FROM Audit ORDER BY Id DESC", new { }, page)));
    }

    private static object SaveItem(Database db, Me me, long id, ItemBody b)
    {
        me.EnsureRestaurant(b.RestaurantId);
        Check.That(b.Price is > 0 and <= 1_000_000_00, "اكتب سعرًا صحيحًا"); Check.That(b.OldPrice == 0 || b.OldPrice > b.Price, "السعر قبل الخصم يجب أن يكون أعلى من السعر الحالي");
        var ids = new HashSet<string>();
        var groups = (b.Options ?? []).Select(g =>
        {
            Check.That(g.Choices is { Count: > 0 and <= 30 }, $"أضف خيارات إلى «{g.Name}»"); Check.That(g.Min >= 0 && g.Max >= Math.Max(1, g.Min) && g.Min <= g.Choices.Count, $"راجع عدد الاختيارات في «{g.Name}»");
            return g with { Id = Key(g.Id), Name = Check.Text(g.Name, "اسم مجموعة الخيارات", 40), Choices = g.Choices.Select(x => { Check.That(x.Price is >= 0 and <= 1_000_000_00, "سعر الخيار غير صحيح"); return x with { Id = Key(x.Id), Name = Check.Text(x.Name, "اسم الخيار", 40) }; }).ToList() };
        }).ToList();
        string Key(string? k) { if (string.IsNullOrWhiteSpace(k) || k.Length > 40 || k.Contains(',') || !ids.Add(k)) { k = Guid.NewGuid().ToString("N")[..8]; ids.Add(k); } return k; }
        var pics = (b.Images ?? (b.ImageUrl is null ? [] : [b.ImageUrl])).Select(u => Image(u)).OfType<string>().Distinct().ToList();
        Check.That(pics.Count <= 6, "حتى 6 صور للصنف");
        return db.Write<object>(s =>
        {
            Check.That(s.Scalar<long>("SELECT COUNT(*) FROM MenuSections WHERE Id=@SectionId AND RestaurantId=@RestaurantId", new { b.SectionId, b.RestaurantId }) == 1, "اختر قسم الصنف");
            var m = new MenuItem { Id = id, RestaurantId = b.RestaurantId, SectionId = b.SectionId, Name = Check.Text(b.Name, "اسم الصنف", 60), Description = Check.Text(b.Description, "الوصف", 300, false), Price = b.Price, OldPrice = b.OldPrice, Icon = Check.Text(b.Icon, "الأيقونة", 40), ImageUrl = pics.FirstOrDefault(), ImagesJson = JsonSerializer.Serialize(pics), Calories = Math.Clamp(b.Calories, 0, 20000), IsAvailable = b.IsAvailable, IsPopular = b.IsPopular, Sort = b.Sort, OptionsJson = JsonSerializer.Serialize(groups, Json.Web) };
            if (id == 0) m.Id = s.Insert("MenuItems", m);
            else
            {
                Check.That(s.Scalar<long>("SELECT COUNT(*) FROM MenuItems WHERE Id=@id AND RestaurantId=@RestaurantId", new { id, b.RestaurantId }) == 1, "الصنف غير موجود");
                s.Update("MenuItems", m);
            }
            Audit(s, me, "حفظ صنف", m.Name);
            return new { m.Id };
        });
    }

    private static object SaveStaff(Database db, Me me, long id, StaffBody b) => db.Write<object>(s =>
    {
        Check.That(b.Role is Role.Admin or Role.Support or Role.Manager, "اختر الصلاحية");
        Check.That(b.Role != Role.Manager || s.Scalar<long>("SELECT COUNT(*) FROM Restaurants WHERE Id=@RestaurantId", new { b.RestaurantId }) == 1, "اختر مطعم المدير");
        Check.That(id != me.Id || (b.Role == Role.Admin && b.IsActive), "لا يمكنك إيقاف حسابك أو تغيير صلاحيته");
        var phone = Text.Phone(b.Phone);
        Check.That(s.Scalar<long>("SELECT COUNT(*) FROM Users WHERE Phone=@phone AND Realm='staff' AND Id<>@id", new { phone, id }) == 0, "يوجد موظف بهذا الرقم");
        var name = Check.Text(b.Name, "الاسم", 60); var rid = b.Role == Role.Manager ? b.RestaurantId : null;
        if (id == 0) id = s.Insert("Users", new User { Role = b.Role, Realm = "staff", Name = name, Phone = phone, PasswordHash = AuthService.HashPassword(b.Password ?? ""), RestaurantId = rid, IsActive = b.IsActive, CreatedAt = Clock.Now });
        else
        {
            Check.That(s.Exec("UPDATE Users SET Name=@name,Phone=@phone,Role=@Role,RestaurantId=@rid,IsActive=@IsActive WHERE Id=@id AND Realm='staff'", new { name, phone, b.Role, rid, b.IsActive, id }) > 0, "الموظف غير موجود");
            if (!string.IsNullOrEmpty(b.Password)) s.Exec("UPDATE Users SET PasswordHash=@H WHERE Id=@id", new { H = AuthService.HashPassword(b.Password), id });
            if (!b.IsActive || (!string.IsNullOrEmpty(b.Password) && id != me.Id)) AuthService.EndSessions(s, id);
        }
        Audit(s, me, "حفظ موظف", name);
        return new { id };
    });
}

public static class AppPaths
{
    public static string Data(IConfiguration c) { var p = Path.GetFullPath(c["DataPath"] ?? "data"); Directory.CreateDirectory(p); return p; }
    public static string Private(IConfiguration c) { var p = Path.Combine(Data(c), "private"); Directory.CreateDirectory(p); return p; }
    public static string Uploads(IConfiguration c) { var p = Path.Combine(Data(c), "uploads"); Directory.CreateDirectory(p); return p; }
}
