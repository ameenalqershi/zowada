using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Endpoints;

public static class AuthEndpoints
{
    public sealed record PhoneBody(string Phone);
    public sealed record VerifyBody(string Phone, string Code, string? Name);
    public sealed record LoginBody(string Phone, string Password, string Realm);
    public sealed record TokenBody(string RefreshToken);
    public sealed record NameBody(string Name);
    public sealed record PasswordBody(string Current, string Next);
    public sealed record CaptainApply(string Name, string Phone, string Password, string Vehicle, string PlateNo, string NationalId);

    public static void MapAuth(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/auth").RequireRateLimiting("auth");
        g.MapPost("/otp", (PhoneBody b, AuthService a) => a.SendOtp(b.Phone));
        g.MapPost("/otp/verify", (VerifyBody b, AuthService a) => a.VerifyOtp(b.Phone, b.Code, b.Name));
        g.MapPost("/login", (LoginBody b, AuthService a) => a.Login(b.Phone, b.Password, b.Realm));
        g.MapPost("/captain/apply", (CaptainApply b, Database db, AuthService a, Live live) =>
        {
            var phone = Text.Phone(b.Phone);
            var name = Check.Text(b.Name, "الاسم", 60);
            var plate = Check.Text(b.PlateNo, "رقم اللوحة", 20);
            var nid = Check.Text(b.NationalId, "رقم الهوية", 20);
            if (b.Vehicle is not ("motorcycle" or "car" or "bicycle")) throw new AppException("vehicle", "اختر نوع المركبة");
            var hash = AuthService.HashPassword(b.Password);
            var t = db.Write(s =>
            {
                if (s.Scalar<long>("SELECT COUNT(*) FROM Users WHERE Phone=@phone AND Realm='captain'", new { phone }) > 0) throw new AppException("exists", "يوجد حساب كابتن بهذا الرقم، سجّل الدخول");
                var u = new User { Role = Role.Captain, Realm = "captain", Name = name, Phone = phone, PasswordHash = hash, CreatedAt = Clock.Now };
                u.Id = s.Insert("Users", u);
                s.Insert("Captains", new Captain { UserId = u.Id, Vehicle = b.Vehicle, PlateNo = plate, NationalId = nid, Status = CaptainStatus.Pending });
                return a.Issue(s, u);
            });
            live.NotifyStaff("طلب انضمام كابتن", name, "captain", null);
            return t;
        });
        api.MapPost("/auth/refresh", (TokenBody b, AuthService a) => a.Refresh(b.RefreshToken));
        api.MapPost("/auth/logout", (TokenBody b, AuthService a) => a.Logout(b.RefreshToken));

        var me = api.MapGroup("/me").RequireAuthorization();
        me.MapGet("", (HttpContext c, Database db) => db.Read(s => AuthService.View(s.One<User>("SELECT * FROM Users WHERE Id=@Id", new { c.Me().Id })!)));
        me.MapPut("", (NameBody b, HttpContext c, Database db) => db.Write(s =>
        {
            s.Exec("UPDATE Users SET Name=@N WHERE Id=@Id", new { N = Check.Text(b.Name, "الاسم", 60), c.Me().Id });
            return AuthService.View(s.One<User>("SELECT * FROM Users WHERE Id=@Id", new { c.Me().Id })!);
        }));
        me.MapPut("/password", (PasswordBody b, HttpContext c, AuthService a) => a.ChangePassword(c.Me().Id, b.Current, b.Next));
        me.MapGet("/notifications", (HttpContext c, int? page, Database db) => db.Read(s => new
        {
            unread = s.Scalar<long>("SELECT COUNT(*) FROM Notifications WHERE UserId=@Id AND IsRead=0", new { c.Me().Id }),
            page = s.Page("SELECT Id,Title,Body,Kind,RefId,IsRead,CreatedAt FROM Notifications WHERE UserId=@Id ORDER BY Id DESC", new { c.Me().Id }, page)
        }));
        me.MapPost("/notifications/read", (HttpContext c, Database db) => db.Write(s => { s.Exec("UPDATE Notifications SET IsRead=1 WHERE UserId=@Id AND IsRead=0", new { c.Me().Id }); }));
        // Closing an account: personal details are removed, order records stay for accounting.
        me.MapDelete("", (HttpContext c, Database db, IConfiguration cfg) => db.Write(s =>
        {
            var m = c.Me();
            if (m.Role != Role.Customer) throw new AppException("role", "تواصل مع الإدارة لإغلاق هذا الحساب");
            if (s.Scalar<long>("SELECT COUNT(*) FROM Orders WHERE CustomerId=@Id AND Status<5", new { m.Id }) > 0) throw new AppException("active", "لديك طلب جارٍ، انتظر حتى يكتمل");
            s.Exec("DELETE FROM Addresses WHERE UserId=@Id", new { m.Id });
            s.Exec("DELETE FROM Favorites WHERE UserId=@Id", new { m.Id });
            s.Exec("DELETE FROM Notifications WHERE UserId=@Id", new { m.Id });
            s.Exec("UPDATE Orders SET AddressLine='', AddressDetails='', Lat=0, Lng=0, Notes='' WHERE CustomerId=@Id", new { m.Id });
            MediaEndpoints.DropAvatars(s, cfg, m.Id, null);
            s.Exec("UPDATE Users SET AvatarUrl=NULL, Name='حساب محذوف', Phone='deleted-'||Id, IsActive=0 WHERE Id=@Id", new { m.Id });
            AuthService.EndSessions(s, m.Id);
        }));
    }
}

public static class Check
{
    public static string Text(string? s, string field, int max, bool required = true)
    {
        s = (s ?? "").Trim();
        if (required && s.Length == 0) throw new AppException("required", $"اكتب {field}");
        if (s.Length > max) throw new AppException("long", $"{field} أطول من {max} حرفًا");
        return s;
    }
    public static void Point(double lat, double lng) { if (!Geo.Valid(lat, lng)) throw new AppException("point", "حدد الموقع على الخريطة"); }
    public static void That(bool ok, string message) { if (!ok) throw new AppException("invalid", message); }
}
