using System.Text.RegularExpressions;
using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

/// <summary>Ads at the top of the customer's home. Restaurants send theirs for approval; the platform's own go live at once.</summary>
public static partial class BannerEndpoints
{
    public sealed record BannerBody(long Id, string Title, string? Subtitle, string? Icon, string Color, string Layout, string? ImageUrl, long? RestaurantId, string? CouponCode, int Sort, bool IsActive, long StartsAt, long EndsAt);
    public sealed record ReviewBody(bool Approve, string? Reason);
    public sealed record ActiveBody(bool IsActive);
    public sealed record SeenBody(long[] Ids);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")] private static partial Regex Hex();
    private static void Audit(Session s, Me me, string action, string details) =>
        s.Exec("INSERT INTO Audit (UserId,UserName,Action,Details,CreatedAt) VALUES (@Id,@Name,@action,@details,@Now)", new { me.Id, me.Name, action, details, Clock.Now });

    public static void MapBanners(this RouteGroupBuilder api)
    {
        var staff = api.MapGroup("/admin/banners").RequireAuthorization().Only(Role.Admin, Role.Support, Role.Manager);
        var admin = api.MapGroup("/admin/banners").RequireAuthorization().Only(Role.Admin);
        var editors = api.MapGroup("/admin/banners").RequireAuthorization().Only(Role.Admin, Role.Manager);

        Banner Own(Session s, long id, Me me)
        {
            var b = s.One<Banner>("SELECT * FROM Banners WHERE Id=@id", new { id }) ?? throw AppException.NotFound("الإعلان");
            if (me.Role == Role.Manager && b.OwnerId != me.RestaurantId) throw AppException.Forbidden();
            return b;
        }

        staff.MapGet("", (HttpContext c, Database db) => db.Read(s => s.Rows("SELECT b.*,r.Name AS OwnerName FROM Banners b LEFT JOIN Restaurants r ON r.Id=b.OwnerId WHERE @R=0 OR b.OwnerId=@R ORDER BY b.Status=1 DESC,b.Sort,b.Id DESC", new { R = c.Me().Role == Role.Manager ? c.Me().RestaurantId ?? -1 : 0 })
            .Select(r => { r["status"] = ((AdStatus)(long)r["status"]!).ToString(); r["isActive"] = (long)r["isActive"]! == 1; return r; })));

        editors.MapPost("", (BannerBody x, HttpContext c, Database db, Live live) =>
        {
            var me = c.Me(); var mgr = me.Role == Role.Manager;
            Check.That(x.Layout is "icon" or "photo" or "full", "اختر شكل الإعلان"); Check.That(Hex().IsMatch(x.Color), "اختر لونًا");
            var image = MediaEndpoints.CheckUrl(x.ImageUrl);
            Check.That(x.Layout == "icon" || image is not null, "أضف صورة الإعلان");
            Check.That(x.StartsAt >= 0 && x.EndsAt >= 0 && (x.EndsAt == 0 || x.EndsAt > x.StartsAt), "تاريخ الانتهاء قبل البداية");
            var b = db.Write(s =>
            {
                var b = x.Id == 0 ? new Banner { CreatedAt = Clock.Now, Sort = mgr ? 50 : x.Sort } : Own(s, x.Id, me);
                b.Title = Check.Text(x.Title, "عنوان الإعلان", 50); b.Subtitle = Check.Text(x.Subtitle, "النص", 100, false);
                b.Icon = Check.Text(x.Icon, "الأيقونة", 40, false); if (b.Icon == "") b.Icon = "gift";
                b.Color = x.Color; b.Layout = x.Layout; b.ImageUrl = image; b.IsActive = x.IsActive; b.StartsAt = x.StartsAt; b.EndsAt = x.EndsAt;
                if (mgr) { b.OwnerId = b.RestaurantId = me.RestaurantId; b.CouponCode = null; b.Status = AdStatus.Pending; b.RejectReason = null; }
                else { b.RestaurantId = x.RestaurantId; b.CouponCode = string.IsNullOrWhiteSpace(x.CouponCode) ? null : x.CouponCode; b.Sort = x.Sort; }
                if (b.Id == 0) b.Id = s.Insert("Banners", b); else s.Update("Banners", b);
                Audit(s, me, mgr ? "إرسال إعلان للموافقة" : "حفظ إعلان", b.Title);
                return b;
            });
            if (mgr) live.NotifyStaff("إعلان بانتظار الموافقة", $"{me.Name}: {b.Title}", "ad", b.Id);
            return new { b.Id, b.Status };
        });

        admin.MapPost("/{id:long}/review", (long id, ReviewBody x, HttpContext c, Database db, Live live) =>
        {
            var me = c.Me(); var reason = x.Approve ? null : Check.Text(x.Reason, "سبب الرفض", 200);
            var b = db.Write(s =>
            {
                var b = Own(s, id, me);
                s.Exec("UPDATE Banners SET Status=@S, RejectReason=@reason WHERE Id=@id", new { S = x.Approve ? AdStatus.Approved : AdStatus.Rejected, reason, id });
                Audit(s, me, x.Approve ? "اعتماد إعلان" : "رفض إعلان", b.Title);
                return b;
            });
            if (b.OwnerId is { } o) live.NotifyStaff(x.Approve ? "اعتُمد إعلانك" : "لم يُقبل إعلانك", x.Approve ? $"«{b.Title}» يظهر الآن للعملاء" : reason!, "ad", id, o, office: false);
        });
        // Pausing does not need a new approval.
        editors.MapPost("/{id:long}/active", (long id, ActiveBody x, HttpContext c, Database db) => db.Write(s => { Own(s, id, c.Me()); s.Exec("UPDATE Banners SET IsActive=@IsActive WHERE Id=@id", new { x.IsActive, id }); }));
        editors.MapDelete("/{id:long}", (long id, HttpContext c, Database db) => db.Write(s => { var b = Own(s, id, c.Me()); s.Exec("DELETE FROM Banners WHERE Id=@id", new { id }); Audit(s, c.Me(), "حذف إعلان", b.Title); }));

        var cust = api.MapGroup("/banners").RequireAuthorization().Only(Role.Customer);
        cust.MapPost("/seen", (SeenBody x, Database db) => db.Write(s => { foreach (var id in (x.Ids ?? []).Distinct().Take(12)) s.Exec("UPDATE Banners SET Views=Views+1 WHERE Id=@id", new { id }); }));
        cust.MapPost("/{id:long}/click", (long id, Database db) => db.Write(s => { s.Exec("UPDATE Banners SET Clicks=Clicks+1 WHERE Id=@id", new { id }); }));
    }
}
