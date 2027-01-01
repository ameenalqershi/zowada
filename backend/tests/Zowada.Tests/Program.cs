// Runs with `dotnet run --project tests/Zowada.Tests`: domain rules first, then full journeys over HTTP
// against a real server started on a temporary database. No test framework package is needed.
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zowada.Domain;

int passed = 0, failed = 0;
async Task Test(string name, Func<Task> body)
{
    try { await body(); passed++; Console.WriteLine($"  ok    {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"  FAIL  {name}\n        {e.Message}"); }
}
void Eq<T>(T expected, T actual, string what = "") { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{what}: expected {expected}, got {actual}"); }
void True(bool ok, string what) { if (!ok) throw new Exception(what); }

Console.WriteLine("Domain");
var tariff = new Tariff(900, 150, 2, 300, 800, 120, 25);
await Test("delivery is the base fee inside the free distance", () => { Eq(900L, Pricing.Calculate(5000, 1500, 0, tariff, 1500, null).DeliveryFee); return Task.CompletedTask; });
await Test("totals add up", () => { var q = Pricing.Calculate(5000, 6000, 300, tariff, 1500, new Coupon { Kind = CouponKind.Percent, Value = 25, MaxDiscount = 1000 }); Eq(1500L, q.DeliveryFee, "delivery"); Eq(1000L, q.Discount, "cap"); Eq(5000L + 1500 + 150 - 1000 + 300, q.Total, "total"); Eq(800L, q.Commission, "commission"); return Task.CompletedTask; });
await Test("every total is payable in 50-rial notes", () => { var y = new Tariff(50000, 10000, 2, 300, 40000, 8000); for (var d = 500; d < 15000; d += 777) { var q = Pricing.Calculate(185000, d, 10000, y, 1700, new Coupon { Kind = CouponKind.Percent, Value = 13 }); True(q.Total % 5000 == 0 && q.CaptainFee % 5000 == 0, $"{d} m gives {q.Total}"); } return Task.CompletedTask; });
await Test("a fixed coupon never exceeds the food price", () => { Eq(700L, Pricing.DiscountFor(new Coupon { Kind = CouponKind.Fixed, Value = 5000 }, 700, 900)); return Task.CompletedTask; });
await Test("opening hours that cross midnight", () => { var r = new Restaurant { OpenFrom = 18 * 60, OpenTo = 2 * 60 }; True(r.IsOpenAt(23 * 60) && r.IsOpenAt(60) && !r.IsOpenAt(12 * 60), "hours"); return Task.CompletedTask; });
await Test("a customer cannot cancel once cooking starts", () => { True(OrderFlow.Can(OrderStatus.Placed, OrderStatus.Cancelled, Role.Customer), "placed"); True(!OrderFlow.Can(OrderStatus.Preparing, OrderStatus.Cancelled, Role.Customer), "preparing"); return Task.CompletedTask; });
await Test("nobody can skip a step", () => { True(!OrderFlow.Can(OrderStatus.Placed, OrderStatus.Delivered, Role.Admin), "skip"); return Task.CompletedTask; });
await Test("Arabic search and phone digits are normalised", () => { Eq(Text.Normalize("برجر"), Text.Normalize("بُرغر")); foreach (var s in new[] { "777000001", "+967 777 000 001", "00967777000001", "0777000001", "٧٧٧٠٠٠٠٠١" }) Eq("777000001", Text.Phone(s), s); foreach (var s in new[] { "0550000009", "77700000", "757000001", "", "01234567" }) { try { Text.Phone(s); } catch (AppException) { continue; } throw new Exception("accepted " + s); } return Task.CompletedTask; });

var dir = Directory.CreateTempSubdirectory("zowada-test").FullName;
var url = $"http://127.0.0.1:{Random.Shared.Next(20000, 40000)}";
var psi = new ProcessStartInfo("dotnet", $"\"{Path.Combine(AppContext.BaseDirectory, "Zowada.Api.dll")}\"") { RedirectStandardOutput = true, RedirectStandardError = true };
foreach (var (k, v) in new Dictionary<string, string> { ["DataPath"] = dir, ["Urls"] = url, ["Seed__Demo"] = "true", ["Admin__Phone"] = "770000000", ["Admin__Password"] = "Admin@123", ["Otp__ExposeCode"] = "true", ["AuthRequestsPerMinute"] = "1000", ["ASPNETCORE_ENVIRONMENT"] = "Production" }) psi.Environment[k] = v;
using var server = Process.Start(psi)!;
var log = new System.Text.StringBuilder();
server.OutputDataReceived += (_, e) => log.AppendLine(e.Data); server.ErrorDataReceived += (_, e) => log.AppendLine(e.Data);
server.BeginOutputReadLine(); server.BeginErrorReadLine();
using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = new Uri(url) };

async Task<(int Code, JsonNode? Body)> Call(HttpMethod m, string path, object? body = null, string? token = null)
{
    using var r = new HttpRequestMessage(m, "/api" + path);
    if (body is not null) r.Content = JsonContent.Create(body);
    if (token is not null) r.Headers.Authorization = new("Bearer", token);
    using var res = await http.SendAsync(r);
    var t = await res.Content.ReadAsStringAsync();
    return ((int)res.StatusCode, t.Length == 0 ? null : JsonNode.Parse(t));
}
async Task<JsonNode> Ok(HttpMethod m, string path, object? body = null, string? token = null)
{
    var (c, b) = await Call(m, path, body, token);
    if (c >= 300) throw new Exception($"{m} {path} answered {c}: {b?["message"]}");
    return b ?? new JsonObject();
}
Task<JsonNode> Get(string p, string? t = null) => Ok(HttpMethod.Get, p, null, t);
Task<JsonNode> Post(string p, object b, string? t = null) => Ok(HttpMethod.Post, p, b, t);
async Task Refused(int code, HttpMethod m, string p, object? b, string? t) { var (c, body) = await Call(m, p, b, t); Eq(code, c, $"{m} {p} ({body?["message"]})"); }
async Task<T> Until<T>(Func<Task<T?>> f, string what) where T : class { for (var i = 0; i < 60; i++) { if (await f() is { } x) return x; await Task.Delay(200); } throw new Exception("timed out: " + what); }

try
{
    for (var i = 0; ; i++) { try { await Get("/health"); break; } catch when (i < 100) { await Task.Delay(200); } }
    Console.WriteLine("Journeys");
    string admin = "", support = "", manager = "", cust = "", cap1 = "", cap2 = "", other = ""; long cap1Id = 0, addr = 0, burger = 0, itemId = 0;
    string[] opts = [];
    async Task<string> Login(string phone, string pass, string realm) => (await Post("/auth/login", new { phone, password = pass, realm }))["accessToken"]!.GetValue<string>();
    async Task<string> Otp(string phone, string? name = null) { var code = (await Post("/auth/otp", new { phone }))["devCode"]!.GetValue<string>(); return (await Post("/auth/otp/verify", new { phone, code, name }))["accessToken"]!.GetValue<string>(); }
    object Cart(string pay = "Cash", string? coupon = null, int qty = 1, string? rid = null, long tip = 0) => new { restaurantId = burger, lines = new[] { new { itemId, qty, optionIds = opts, notes = "" } }, addressId = addr, couponCode = coupon, tip, payment = pay, notes = "", requestId = rid ?? Guid.NewGuid().ToString() };
    async Task<long> Place(object cart) => (await Post("/orders", cart, cust))["id"]!.GetValue<long>();
    async Task<string> Status(long id) => (await Get($"/orders/{id}", admin))["status"]!.GetValue<string>();

    await Test("sign in for every role", async () =>
    {
        admin = await Login("770000000", "Admin@123", "staff"); support = await Login("770000001", "Admin@123", "staff"); manager = await Login("770000002", "Admin@123", "staff");
        cap1 = await Login("733000001", "Captain@123", "captain"); cap2 = await Login("733000002", "Captain@123", "captain");
        cust = await Otp("777000001"); other = await Otp("711999999", "عميل جديد");
        cap1Id = (await Get("/me", cap1))["id"]!.GetValue<long>();
    });
    await Test("wrong password and wrong code are refused", async () =>
    {
        await Refused(401, HttpMethod.Post, "/auth/login", new { phone = "770000000", password = "nope", realm = "staff" }, null);
        await Post("/auth/otp", new { phone = "701111111" });
        await Refused(400, HttpMethod.Post, "/auth/otp/verify", new { phone = "701111111", code = "0000", name = "x" }, null);
    });
    await Test("browse and search", async () =>
    {
        var home = await Get("/home?lat=15.35&lng=44.2"); Eq(11, home["restaurants"]!.AsArray().Count, "restaurants"); Eq(11, home["categories"]!.AsArray().Count, "categories");
        burger = (await Get("/search?q=برغر نقم"))["restaurants"]![0]!["id"]!.GetValue<long>();
        var menu = await Get($"/restaurants/{burger}"); itemId = menu["items"]![0]!["id"]!.GetValue<long>(); opts = ["x-cheese"];
        addr = (await Get("/addresses", cust))[0]!["id"]!.GetValue<long>();
    });
    await Test("the server prices the cart and ignores nothing", async () =>
    {
        var q = await Post("/cart/quote", Cart(), cust); Eq(260000L, q["quote"]!["subtotal"]!.GetValue<long>(), "2400 + 200 cheese");
        await Refused(400, HttpMethod.Post, "/cart/quote", new { restaurantId = burger, lines = new[] { new { itemId, qty = 1, optionIds = new[] { "fake" } } }, tip = 0, payment = "Cash" }, cust);
        await Refused(400, HttpMethod.Post, "/cart/quote", new { restaurantId = burger, lines = new[] { new { itemId, qty = -3, optionIds = opts } }, tip = 0, payment = "Cash" }, cust);
    });
    await Test("roles are kept apart", async () =>
    {
        await Refused(401, HttpMethod.Get, "/admin/orders", null, null); await Refused(403, HttpMethod.Get, "/admin/orders", null, cust); await Refused(403, HttpMethod.Get, "/admin/orders", null, cap1);
        await Refused(403, HttpMethod.Get, "/admin/settings", null, support); await Refused(403, HttpMethod.Get, "/admin/captains", null, manager);
        await Refused(403, HttpMethod.Post, $"/admin/restaurants/{burger + 1}/open", new { isActive = false }, manager);
        await Refused(403, HttpMethod.Get, "/captain/state", null, admin);
    });

    long id = 0;
    await Test("double tap creates one order", async () => { var c = Cart(rid: "same"); id = await Place(c); Eq(id, await Place(c), "same id"); });
    await Test("another customer cannot see the order", async () => await Refused(404, HttpMethod.Get, $"/orders/{id}", null, other));
    await Test("cash order from kitchen to door, with automatic dispatch", async () =>
    {
        await Post("/captain/online", new { online = true, lat = 15.3550, lng = 44.2210 }, cap1);
        await Refused(409, HttpMethod.Post, $"/admin/orders/{id}/status", new { to = "Ready" }, manager);
        await Post($"/admin/orders/{id}/status", new { to = "Preparing" }, manager);
        var offer = await Until(async () => (await Get("/captain/state", cap1))["offer"], "offer");
        Eq(id, offer["orderId"]!.GetValue<long>());
        await Refused(404, HttpMethod.Post, $"/captain/offers/{offer["id"]}/accept", new { }, cap2);
        await Post($"/captain/offers/{offer["id"]}/accept", new { }, cap1);
        await Refused(409, HttpMethod.Post, $"/captain/orders/{id}/advance", new { to = "OnTheWay" }, cap1);
        await Post($"/admin/orders/{id}/status", new { to = "Ready" }, manager);
        await Post($"/captain/orders/{id}/advance", new { to = "OnTheWay" }, cap1);
        await Post("/captain/location", new { lat = 15.35, lng = 44.215 }, cap1);
        await Post($"/captain/orders/{id}/advance", new { to = "Arrived" }, cap1);
        True((await Get($"/orders/{id}", cap1))["deliveryPin"] is null, "the captain must not see the pin");
        await Refused(400, HttpMethod.Post, $"/captain/orders/{id}/advance", new { to = "Delivered", pin = "0" }, cap1);
        var before = (await Get("/captain/state", cap1))["captain"]!; var o = await Get($"/orders/{id}", cust);
        await Post($"/captain/orders/{id}/advance", new { to = "Delivered", pin = o["deliveryPin"]!.GetValue<string>() }, cap1);
        var after = (await Get("/captain/state", cap1))["captain"]!;
        Eq(o["total"]!.GetValue<long>(), after["cashInHand"]!.GetValue<long>() - before["cashInHand"]!.GetValue<long>(), "cash in hand");
        True(after["balance"]!.GetValue<long>() > before["balance"]!.GetValue<long>(), "earnings");
        Eq("Delivered", await Status(id));
    });
    await Test("review once, after delivery only", async () => { await Post($"/orders/{id}/review", new { foodStars = 5, captainStars = 4, comment = "ممتاز" }, cust); await Refused(400, HttpMethod.Post, $"/orders/{id}/review", new { foodStars = 5, captainStars = 4 }, cust); });
    await Test("wallet pays, refunds on cancel, and cannot go negative", async () =>
    {
        async Task<long> Bal() => (await Get("/wallet", cust))["balance"]!.GetValue<long>();
        var b0 = await Bal(); var w = await Place(Cart("Wallet")); True(await Bal() < b0, "charged"); await Post($"/orders/{w}/cancel", new { reason = "غيرت رأيي" }, cust); Eq(b0, await Bal(), "refund");
        await Refused(400, HttpMethod.Post, "/orders", Cart("Wallet", qty: 20), cust); Eq(b0, await Bal(), "unchanged");
    });
    await Test("coupon works once and frees up after cancel", async () =>
    {
        var c = await Place(Cart(coupon: "ahlan")); Eq(65000L, (await Get($"/orders/{c}", cust))["discount"]!.GetValue<long>(), "25%");
        await Refused(400, HttpMethod.Post, "/orders", Cart(coupon: "AHLAN"), cust); await Post($"/orders/{c}/cancel", new { }, cust); await Post($"/orders/{await Place(Cart(coupon: "AHLAN"))}/cancel", new { }, cust);
    });
    await Test("a declined offer moves to the next captain; release searches again", async () =>
    {
        await Post("/captain/online", new { online = true, lat = 15.37, lng = 44.23 }, cap2);
        var x = await Place(Cart()); await Post($"/admin/orders/{x}/status", new { to = "Preparing" }, admin);
        var f = await Until(async () => (await Get("/captain/state", cap1))["offer"], "first offer"); await Post($"/captain/offers/{f["id"]}/reject", new { }, cap1);
        var g = await Until(async () => (await Get("/captain/state", cap2))["offer"], "second offer"); await Post($"/captain/offers/{g["id"]}/accept", new { }, cap2);
        await Refused(400, HttpMethod.Post, "/captain/online", new { online = false }, cap2);
        await Post($"/orders/{x}/messages", new { body = "الباب الأيمن" }, cust); Eq(1, (await Get($"/orders/{x}/messages", cap2)).AsArray().Count, "chat"); await Refused(404, HttpMethod.Get, $"/orders/{x}/messages", null, cap1);
        await Post($"/captain/orders/{x}/release", new { }, cap2); await Post($"/admin/orders/{x}/assign", new { captainId = cap1Id }, support);
        await Post($"/admin/orders/{x}/status", new { to = "Cancelled", reason = "اختبار" }, support);
    });
    await Test("only one of two racing captains gets an order", async () =>
    {
        var x = await Place(Cart()); await Post($"/admin/orders/{x}/status", new { to = "Preparing" }, admin);
        var f = await Until(async () => (await Get("/captain/state", cap1))["offer"] ?? (await Get("/captain/state", cap2))["offer"], "offer");
        var r = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Call(HttpMethod.Post, $"/captain/offers/{f["id"]}/accept", new { }, i % 2 == 0 ? cap1 : cap2)));
        Eq(1, r.Count(z => z.Code == 200), "winners"); await Post($"/admin/orders/{x}/status", new { to = "Cancelled", reason = "اختبار" }, admin);
    });
    await Test("captain application, approval, settlement", async () =>
    {
        var n = await Post("/auth/captain/apply", new { name = "كابتن جديد", phone = "733999999", password = "Secret#99", vehicle = "car", plateNo = "أ ب ج 1", nationalId = "1012345678" });
        var t = n["accessToken"]!.GetValue<string>(); var nid = n["user"]!["id"]!.GetValue<long>();
        await Refused(403, HttpMethod.Post, "/captain/online", new { online = true }, t); await Post($"/admin/captains/{nid}/status", new { status = "Approved" }, support); await Post("/captain/online", new { online = true }, t);
        await Post($"/admin/captains/{cap1Id}/settle", new { }, admin); Eq(0L, (await Get("/captain/state", cap1))["captain"]!["cashInHand"]!.GetValue<long>(), "cash");
    });
    await Test("menu edits reach customers", async () =>
    {
        var menu = await Get($"/admin/restaurants/{burger}/menu", manager); var sec = menu["sections"]![0]!["id"]!.GetValue<long>();
        var made = await Post("/admin/items", new { restaurantId = burger, sectionId = sec, name = "صنف اختبار", price = 1000, oldPrice = 0, icon = "burger", calories = 0, isAvailable = true, isPopular = false, sort = 9, options = new[] { new { id = "", name = "الحجم", min = 1, max = 1, choices = new[] { new { id = "", name = "صغير", price = 0 } } } } }, manager);
        True((await Get($"/restaurants/{burger}"))["items"]!.AsArray().Any(i => i!["name"]!.GetValue<string>() == "صنف اختبار"), "visible"); await Ok(HttpMethod.Delete, $"/admin/items/{made["id"]}", null, manager);
        await Refused(403, HttpMethod.Post, "/admin/items", new { restaurantId = burger + 1, sectionId = 1, name = "x", price = 1, icon = "burger" }, manager);
    });
    // The smallest valid PNG header with a chosen size is enough: the server reads the size from the bytes.
    byte[] Png(int w, int h) { var b = new byte[64]; new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0); b[18] = (byte)(w >> 8); b[19] = (byte)w; b[22] = (byte)(h >> 8); b[23] = (byte)h; return b; }
    async Task<(int Code, JsonNode? Body)> Up(byte[] d, string kind, string? token, long? rid = null)
    {
        using var f = new MultipartFormDataContent { { new StringContent(kind), "kind" }, { new ByteArrayContent(d), "file", "a.png" }, { new ByteArrayContent(d.Length > 40 ? Png(100, 100) : d), "thumb", "t.png" } };
        if (rid is not null) f.Add(new StringContent(rid.ToString()!), "restaurantId");
        using var r = new HttpRequestMessage(HttpMethod.Post, "/api/media") { Content = f }; if (token is not null) r.Headers.Authorization = new("Bearer", token);
        var res = await http.SendAsync(r); var t = await res.Content.ReadAsStringAsync(); return ((int)res.StatusCode, t.Length == 0 ? null : JsonNode.Parse(t));
    }
    await Test("pictures: type and size come from the bytes, roles are respected, a small copy is stored", async () =>
    {
        Eq(400, (await Up("<html><script>alert(1)</script></html>          "u8.ToArray(), "dish", admin)).Code, "html"); Eq(400, (await Up(Png(40, 40), "dish", admin)).Code, "tiny"); Eq(401, (await Up(Png(400, 300), "dish", null)).Code, "guest");
        Eq(403, (await Up(Png(400, 300), "dish", cust)).Code, "customer"); Eq(400, (await Up(Png(400, 300), "other", admin)).Code, "kind");
        var (c, m) = await Up(Png(400, 300), "dish", manager, burger + 1); Eq(200, c, "manager"); Eq(400, m!["width"]!.GetValue<int>(), "width"); var u = m["url"]!.GetValue<string>();
        Eq(200, (int)(await http.GetAsync(u)).StatusCode, "file"); Eq(200, (int)(await http.GetAsync(u.Replace(".png", "_t.png"))).StatusCode, "small copy");
        var lib = await Get("/admin/media", manager); True(lib["items"]!.AsArray().Any(x => x!["url"]!.GetValue<string>() == u && x["restaurantId"]!.GetValue<long>() == burger), "forced to the manager's own restaurant"); True(lib["items"]!.AsArray().All(x => x!["restaurantId"]!.GetValue<long>() == burger), "sees only its own");
        var menu = await Get($"/admin/restaurants/{burger}/menu", manager); var it = menu["items"]![1]!; it["images"] = new JsonArray(u);
        await Ok(HttpMethod.Put, $"/admin/items/{it["id"]}", it, manager); var seen = (await Get($"/restaurants/{burger}"))["items"]![1]!; Eq(u, seen["imageUrl"]!.GetValue<string>(), "main picture");
        await Refused(400, HttpMethod.Delete, $"/admin/media/{m["id"]}", null, manager); it["images"] = new JsonArray(); await Ok(HttpMethod.Put, $"/admin/items/{it["id"]}", it, manager); await Ok(HttpMethod.Delete, $"/admin/media/{m["id"]}", null, manager);
        Eq(404, (int)(await http.GetAsync(u)).StatusCode, "gone from disk");
        it["images"] = new JsonArray("https://evil.example/x.png"); await Refused(400, HttpMethod.Put, $"/admin/items/{it["id"]}", it, manager);
    });
    await Test("avatars: own picture only, the old one is removed", async () =>
    {
        var a = (await Up(Png(200, 200), "avatar", cust)).Body!["url"]!.GetValue<string>(); await Ok(HttpMethod.Put, "/me/avatar", new { url = a }, cust); await Refused(400, HttpMethod.Put, "/me/avatar", new { url = a }, other);
        var b = (await Up(Png(200, 200), "avatar", cust)).Body!["url"]!.GetValue<string>(); Eq(b, (await Ok(HttpMethod.Put, "/me/avatar", new { url = b }, cust))["avatarUrl"]!.GetValue<string>()); Eq(404, (int)(await http.GetAsync(a)).StatusCode, "old");
    });
    await Test("restaurant ads need approval, follow their dates, and count clicks", async () =>
    {
        async Task<bool> Shown(string title) => (await Get("/home"))["banners"]!.AsArray().Any(x => x!["title"]!.GetValue<string>() == title);
        var pic = (await Up(Png(1000, 500), "banner", manager)).Body!["url"]!.GetValue<string>(); object Ad(long id, long from = 0, long to = 0) => new { id, title = "إعلان اختبار", subtitle = "", icon = "burger", color = "#112233", layout = "photo", imageUrl = pic, restaurantId = burger + 1, couponCode = "X", sort = 1, isActive = true, startsAt = from, endsAt = to };
        await Refused(403, HttpMethod.Post, "/admin/banners", Ad(0), support); var id = (await Post("/admin/banners", Ad(0), manager))["id"]!.GetValue<long>(); True(!await Shown("إعلان اختبار"), "hidden while pending");
        await Refused(403, HttpMethod.Post, $"/admin/banners/{id}/review", new { approve = true }, manager); await Post($"/admin/banners/{id}/review", new { approve = true }, admin); True(await Shown("إعلان اختبار"), "live");
        var row = (await Get("/admin/banners", manager)).AsArray().Single(x => x!["id"]!.GetValue<long>() == id)!; Eq(burger, row["restaurantId"]!.GetValue<long>(), "opens its own restaurant"); True(row["couponCode"] is null, "no coupon"); True((await Get("/admin/banners", manager)).AsArray().All(x => x!["ownerId"]!.GetValue<long>() == burger), "own ads only");
        await Post("/banners/seen", new { ids = new[] { id } }, cust); await Post($"/banners/{id}/click", new { }, cust); row = (await Get("/admin/banners", admin)).AsArray().Single(x => x!["id"]!.GetValue<long>() == id)!; Eq(1L, row["views"]!.GetValue<long>(), "views"); Eq(1L, row["clicks"]!.GetValue<long>(), "clicks");
        await Post("/admin/banners", Ad(id, Clock.Now + 86400000), admin); True(!await Shown("إعلان اختبار"), "not before its date"); await Refused(400, HttpMethod.Post, "/admin/banners", Ad(id, 1000, 500), admin);
        await Post($"/admin/banners/{id}/review", new { approve = false, reason = "الصورة غير واضحة" }, admin); await Ok(HttpMethod.Delete, $"/admin/banners/{id}", null, manager);
    });
    await Test("a transfer tops up the wallet once, after review", async () =>
    {
        async Task<long> Bal() => (await Get("/wallet", cust))["balance"]!.GetValue<long>();
        var o = await Get("/wallet/topups/options", cust); var provider = o["accounts"]![0]!["name"]!.GetValue<string>(); var b0 = await Bal(); True(o["accounts"]!.AsArray().All(a => a!["name"]!.GetValue<string>() != "فلوسك"), "inactive accounts stay hidden");
        object T(long amount, string reference, string? p = null, string? pic = null) => new { provider = p ?? provider, amount, reference, receiptUrl = pic };
        await Refused(400, HttpMethod.Post, "/wallet/topups", T(50, "AB12345"), cust); await Refused(400, HttpMethod.Post, "/wallet/topups", T(500050, "AB12345"), cust); await Refused(400, HttpMethod.Post, "/wallet/topups", T(500000, "AB12345", "بنك مجهول"), cust); await Refused(400, HttpMethod.Post, "/wallet/topups", T(500000, "x"), cust);
        var (code, m) = await Up(Png(300, 400), "receipt", cust); Eq(200, code); var pic = m!["url"]!.GetValue<string>(); True(pic.StartsWith("/private/"), "private"); Eq(404, (int)(await http.GetAsync(pic)).StatusCode, "no public link");
        async Task<int> See(string? t) { using var r = new HttpRequestMessage(HttpMethod.Get, "/api/media" + pic); if (t is not null) r.Headers.Authorization = new("Bearer", t); return (int)(await http.SendAsync(r)).StatusCode; }
        Eq(401, await See(null), "guest"); Eq(404, await See(other), "someone else"); Eq(200, await See(cust), "owner"); Eq(200, await See(support), "office"); Eq(404, await See(manager), "manager");
        await Refused(400, HttpMethod.Post, "/wallet/topups", T(500000, "STOLEN1", null, pic), other);
        var id1 = (await Post("/wallet/topups", T(500000, "ab ١٢٣٤٥", null, pic), cust))["id"]; await Refused(400, HttpMethod.Post, "/wallet/topups", T(500000, "AB12345"), other); Eq(b0, await Bal(), "nothing before review");
        await Refused(403, HttpMethod.Post, $"/admin/topups/{id1}/review", new { approve = true }, support); await Post($"/admin/topups/{id1}/review", new { approve = true }, admin); Eq(b0 + 500000, await Bal(), "added");
        var race = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Call(HttpMethod.Post, $"/admin/topups/{id1}/review", new { approve = true }, admin))); True(race.All(x => x.Code == 409), "only once"); Eq(b0 + 500000, await Bal(), "still once");
        var id2 = (await Post("/wallet/topups", T(700000, "ZZ-999"), cust))["id"]; await Refused(400, HttpMethod.Post, $"/admin/topups/{id2}/review", new { approve = false }, admin); await Post($"/admin/topups/{id2}/review", new { approve = false, reason = "لم تصل" }, admin); Eq(b0 + 500000, await Bal(), "rejected adds nothing"); await Post("/wallet/topups", T(700000, "ZZ-999"), cust);
    });
    await Test("every long list pages without gaps or repeats", async () =>
    {
        async Task Walk(string path, string token, Func<JsonNode, JsonNode>? pick = null, string key = "id")
        {
            var seen = new HashSet<string>(); long last = 0;
            for (var n = 0; ; n++) { var r = await Get(path + (path.Contains('?') ? "&" : "?") + "page=" + n, token); var p = pick is null ? r : pick(r); var items = p["items"]!.AsArray(); foreach (var i in items) True(seen.Add(i![key]!.ToString()), $"{path} repeats {i[key]}"); last += items.Count; var more = p["more"]!.GetValue<bool>(); Eq(more, more && items.Count == 30, path + " full page"); if (!more) break; True(n < 200, "endless"); }
            True(last > 0, path + " is empty");
        }
        for (var i = 0; i < 34; i++) await Post($"/admin/customers/{(await Get("/me", cust))["id"]}/wallet", new { amount = 100, note = "ترحيل " + i }, admin);
        foreach (var p in new[] { "orders", "orders?group=done", "customers", "reviews", "reviews?low=true", "tickets", "audit", "media", "topups", $"captains/{cap1Id}/ledger" }) await Walk("/admin/" + p, admin, null, p.StartsWith("reviews") ? "orderId" : "id");
        await Walk("/orders", cust); await Walk("/wallet", cust, r => r["page"]!); await Walk("/me/notifications", cust, r => r["page"]!); await Walk("/captain/history", cap1); await Walk("/captain/ledger", cap1); await Walk("/restaurants/1/reviews", cust);
    });
    await Test("support tickets", async () => { var t = (await Post("/tickets", new { subject = "استفسار", body = "متى يصل؟" }, cust))["id"]; await Post($"/tickets/{t}/messages", new { body = "في الطريق" }, support); Eq(2, (await Get($"/tickets/{t}", cust))["messages"]!.AsArray().Count, "messages"); await Refused(404, HttpMethod.Get, $"/tickets/{t}", null, other); });
    await Test("dashboard, reports and every admin list open", async () => { foreach (var p in new[] { "dashboard?days=14", "orders", "orders?group=active&q=ل", "captains", "customers?q=055", "restaurants", "categories", "coupons", "banners", "reviews", "tickets", "reports?days=30", "staff", "settings", "audit" }) await Get("/admin/" + p, admin); await Get("/admin/dashboard", manager); await Get("/captain/earnings", cap1); await Get("/captain/history", cap1); });
    await Test("report totals balance", async () => { var t = (await Get("/admin/reports?days=30", admin))["totals"]!; long V(string k) => t[k]!.GetValue<long>(); Eq(V("total"), V("food") + V("delivery") + V("service") - V("discount") + V("tips"), "total"); Eq(V("total"), V("cash") + V("wallet"), "payment split"); });
    await Test("blocking a customer ends access at once; refresh tokens rotate", async () =>
    {
        await Refused(400, HttpMethod.Post, "/auth/otp/verify", new { phone = "711999999", code = "1234" }, null);
        var oid = (await Get("/me", other))["id"]!.GetValue<long>(); await Post($"/admin/customers/{oid}/active", new { isActive = false }, support); await Refused(401, HttpMethod.Get, "/me", null, other);
        var l = await Post("/auth/login", new { phone = "733000003", password = "Captain@123", realm = "captain" }); var rt = l["refreshToken"]!.GetValue<string>();
        await Post("/auth/refresh", new { refreshToken = rt }); await Refused(401, HttpMethod.Post, "/auth/refresh", new { refreshToken = rt }, null);
    });
    await Test("sixty parallel requests stay consistent", async () => { var r = await Task.WhenAll(Enumerable.Range(0, 60).Select(i => i % 3 == 0 ? Call(HttpMethod.Post, "/captain/location", new { lat = 15.3 + i / 10000d, lng = 44.2 }, cap1) : Call(HttpMethod.Get, "/home"))); True(r.All(x => x.Code == 200), "all 200"); });
}
catch (Exception e) { failed++; Console.WriteLine("  FAIL  " + e.Message); }
finally { server.Kill(true); await server.WaitForExitAsync(); if (log.ToString().Contains("fail:")) { failed++; Console.WriteLine("  FAIL  the server logged an error\n" + log); } Directory.Delete(dir, true); }
Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
