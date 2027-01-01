using System.Text.RegularExpressions;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

public static partial class MediaEndpoints
{
    public sealed record AvatarBody(string? Url);
    private static readonly string[] Kinds = ["logo", "cover", "dish", "banner", "avatar", "receipt"];

    [GeneratedRegex(@"^/(uploads/[0-9a-f]{32}|seed/[a-z0-9-]+)\.(jpg|png|webp)$")] private static partial Regex Known();

    /// <summary>Only pictures that this server stored can be attached to a restaurant, a dish or an ad.</summary>
    public static string? CheckUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        Check.That(Known().IsMatch(url), "ارفع الصورة من التطبيق");
        return url;
    }

    private static string Small(string url) => url.Insert(url.LastIndexOf('.'), "_t");

    private static void DeleteFiles(IConfiguration cfg, string url)
    {
        if (!url.StartsWith("/uploads/")) return;
        foreach (var u in new[] { url, Small(url) }) File.Delete(Path.Combine(AppPaths.Uploads(cfg), Path.GetFileName(u)));
    }

    public static void DropAvatars(Session s, IConfiguration cfg, long userId, string? keep)
    {
        foreach (var m in s.Query<Media>("SELECT * FROM Media WHERE UserId=@userId AND Kind='avatar' AND Url<>@K", new { userId, K = keep ?? "" }))
        {
            s.Exec("DELETE FROM Media WHERE Id=@Id", new { m.Id });
            DeleteFiles(cfg, m.Url);
        }
    }

    private const string Used = "(EXISTS(SELECT 1 FROM Restaurants r WHERE r.ImageUrl=m.Url OR r.CoverUrl=m.Url) OR EXISTS(SELECT 1 FROM Banners b WHERE b.ImageUrl=m.Url) OR EXISTS(SELECT 1 FROM MenuItems i WHERE i.ImagesJson LIKE '%'||m.Url||'%'))";

    public static void MapMedia(this RouteGroupBuilder api)
    {
        // The phone sends the finished picture and a small copy together, so lists never load full-size photos.
        api.MapPost("/media", async (HttpRequest req, HttpContext c, Database db, IConfiguration cfg) =>
        {
            var me = c.Me();
            Check.That(req.HasFormContentType, "الصورة غير موجودة");
            var form = await req.ReadFormAsync(c.RequestAborted);
            var kind = form["kind"].ToString();
            Check.That(Kinds.Contains(kind), "نوع الصورة غير معروف");
            if (kind is not ("avatar" or "receipt") && !me.IsStaff) throw AppException.Forbidden();
            long? rid = long.TryParse(form["restaurantId"], out var r) && r > 0 ? r : null;
            if (me.Role == Role.Manager) rid = me.RestaurantId;
            var file = form.Files["file"]; var small = form.Files["thumb"];
            Check.That(file is { Length: > 0 and <= 5 * 1024 * 1024 }, "حجم الصورة حتى 5 ميجابايت");
            Check.That(small is null or { Length: > 0 and <= 512 * 1024 }, "النسخة المصغرة كبيرة");
            async Task<byte[]> Bytes(IFormFile f) { using var ms = new MemoryStream(); await f.CopyToAsync(ms, c.RequestAborted); return ms.ToArray(); }
            var big = await Bytes(file!); var info = ImageInfo.Read(big);
            Check.That(info is not null, "استخدم صورة JPG أو PNG أو WebP");
            var (ext, w, h) = info!.Value;
            Check.That(Math.Min(w, h) >= 100, "الصورة صغيرة جدًا، اختر صورة أوضح"); Check.That(Math.Max(w, h) <= 6000, "أبعاد الصورة كبيرة جدًا");
            var tiny = small is null ? big : await Bytes(small);
            Check.That(ImageInfo.Read(tiny)?.Ext == ext, "النسخة المصغرة غير صالحة");
            var hidden = kind == "receipt";
            var m = new Media { Url = $"{(hidden ? "/private" : "/uploads")}/{Guid.NewGuid():N}.{ext}", UserId = me.Id, RestaurantId = kind is "avatar" or "receipt" ? null : rid, Kind = kind, Bytes = big.Length, Width = w, Height = h, CreatedAt = Clock.Now };
            var dir = hidden ? AppPaths.Private(cfg) : AppPaths.Uploads(cfg);
            await File.WriteAllBytesAsync(Path.Combine(dir, Path.GetFileName(m.Url)), big);
            await File.WriteAllBytesAsync(Path.Combine(dir, Path.GetFileName(Small(m.Url))), tiny);
            m.Id = db.Write(s => s.Insert("Media", m));
            return new { m.Id, m.Url, m.Width, m.Height, m.Bytes };
        }).RequireAuthorization().RequireRateLimiting("upload").DisableAntiforgery();

        // Receipts show people's transfers, so they are never public: only their owner and the office can open one.
        api.MapGet("/media/private/{name}", (string name, HttpContext c, Database db, IConfiguration cfg) =>
        {
            var me = c.Me(); var full = name.Replace("_t.", ".");
            var m = db.Read(s => s.One<Media>("SELECT * FROM Media WHERE Url=@U AND Kind='receipt'", new { U = "/private/" + full }));
            if (m is null || (!me.IsOffice && m.UserId != me.Id)) throw AppException.NotFound("الصورة");
            return Results.File(Path.Combine(AppPaths.Private(cfg), Path.GetFileName(name)), name.EndsWith("png") ? "image/png" : name.EndsWith("webp") ? "image/webp" : "image/jpeg");
        }).RequireAuthorization();

        api.MapPut("/me/avatar", (AvatarBody b, HttpContext c, Database db, IConfiguration cfg) => db.Write(s =>
        {
            var id = c.Me().Id;
            Check.That(b.Url is null || s.Scalar<long>("SELECT COUNT(*) FROM Media WHERE Url=@Url AND UserId=@id AND Kind='avatar'", new { b.Url, id }) == 1, "ارفع الصورة من التطبيق");
            s.Exec("UPDATE Users SET AvatarUrl=@Url WHERE Id=@id", new { b.Url, id });
            DropAvatars(s, cfg, id, b.Url);
            return AuthService.View(s.One<User>("SELECT * FROM Users WHERE Id=@id", new { id })!);
        })).RequireAuthorization();

        // ---------- library: every picture a restaurant uploaded, ready to use again ----------
        var staff = api.MapGroup("/admin/media").RequireAuthorization().Only(Role.Admin, Role.Support, Role.Manager);
        staff.MapGet("", (long? restaurantId, string? kind, int? page, HttpContext c, Database db) =>
        {
            var me = c.Me(); var rid = me.Role == Role.Manager ? me.RestaurantId ?? -1 : restaurantId ?? 0;
            return db.Read(s => s.Page($"SELECT m.*, {Used} AS InUse FROM Media m WHERE m.Kind NOT IN ('avatar','receipt') AND (@rid=0 OR m.RestaurantId=@rid) AND (@k='' OR m.Kind=@k) ORDER BY m.Id DESC", new { rid, k = kind ?? "" }, page));
        });
        staff.MapDelete("/{id:long}", (long id, HttpContext c, Database db, IConfiguration cfg) =>
        {
            var me = c.Me();
            var url = db.Write(s =>
            {
                var m = s.One<Media>("SELECT * FROM Media WHERE Id=@id AND Kind NOT IN ('avatar','receipt')", new { id }) ?? throw AppException.NotFound("الصورة");
                if (me.Role == Role.Manager && m.RestaurantId != me.RestaurantId) throw AppException.Forbidden();
                Check.That(s.Scalar<long>($"SELECT {Used} FROM Media m WHERE m.Id=@id", new { id }) == 0, "الصورة مستخدمة الآن، أزلها من مكانها أولًا");
                s.Exec("DELETE FROM Media WHERE Id=@id", new { id });
                return m.Url;
            });
            DeleteFiles(cfg, url);
        });
    }
}
