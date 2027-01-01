using System.Security.Cryptography;
using System.Text.Json;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api;

/// <summary>Creates the first admin on an empty database, plus a full demo city when Seed:Demo is true.</summary>
public static class Seeder
{
    private sealed record D(string Name, string Desc, int Price, string Icon, bool Popular = false, string Opt = "", int Old = 0, int Cal = 0);
    private sealed record Shop(string Name, string Desc, int Cat, string Icon, string Color, double DLat, double DLng, int Prep, int Min, bool Star, string Area, (string Section, D[] Items)[] Menu);

    private static readonly OptionGroup Size = new("size", "الحجم", 1, 1, [new("s-m", "وسط", 0), new("s-l", "كبير", 40000)]);
    private static readonly OptionGroup Extras = new("extra", "إضافات", 0, 4, [new("x-cheese", "جبن", 20000), new("x-chili", "بسباس", 5000), new("x-sauce", "ثومية", 10000), new("x-fries", "بطاطس داخلها", 15000)]);
    private static readonly OptionGroup Spice = new("spice", "البسباس", 1, 1, [new("p-mild", "بدون", 0), new("p-mid", "وسط", 0), new("p-hot", "حار", 0)]);
    private static readonly OptionGroup Rice = new("rice", "نوع الأرز", 1, 1, [new("r-mandi", "مندي", 0), new("r-zurb", "زربيان", 20000), new("r-white", "أبيض", 0)]);
    private static readonly OptionGroup Portion = new("portion", "الكمية", 1, 1, [new("n-half", "نص نفر", 0), new("n-one", "نفر", 80000), new("n-two", "نفرين", 220000)]);
    private static readonly OptionGroup Sugar = new("sugar", "السكر", 1, 1, [new("g-mid", "وسط", 0), new("g-less", "قليل", 0), new("g-none", "بدون", 0)]);

    public static void Run(Database db, IConfiguration cfg, ILogger log)
    {
        db.Write(s =>
        {
            if (s.Scalar<long>("SELECT COUNT(*) FROM Users") > 0) return;
            var pass = cfg["Admin:Password"];
            if (string.IsNullOrWhiteSpace(pass))
            {
                pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
                log.LogWarning("First run. Admin phone {Phone}, temporary password {Password}. Sign in and change it now.", cfg["Admin:Phone"], pass);
            }
            s.Insert("Users", new User { Role = Role.Admin, Realm = "staff", Name = cfg["Admin:Name"] ?? "المدير", Phone = Text.Phone(cfg["Admin:Phone"]!), PasswordHash = AuthService.HashPassword(pass), CreatedAt = Clock.Now });
            if (cfg.GetValue<bool>("Seed:Demo")) Demo(s);
        });
        if (cfg.GetValue<bool>("Seed:Demo")) db.Write(Art);
    }

    /// <summary>Adds the demo pictures once, also to a demo database made by an earlier version.</summary>
    private static void Art(Session s)
    {
        if (s.Scalar<long>("SELECT COUNT(*) FROM Settings WHERE Key='demoArt'") > 0) return;
        s.Exec("INSERT INTO Settings (Key,Value) VALUES ('demoArt','1')");
        var now = Clock.Now;
        void Add(string url, string kind, long? rid, int w, int h) => s.Exec("INSERT OR IGNORE INTO Media (Url,RestaurantId,Kind,Bytes,Width,Height,CreatedAt) VALUES (@url,@rid,@kind,40000,@w,@h,@now)", new { url, rid, kind, w, h, now });
        long? Rid(string name) => s.One<Restaurant>("SELECT Id FROM Restaurants WHERE Name=@name", new { name })?.Id;
        foreach (var (name, key) in new[] { ("حَرَضة", "harada"), ("موقد سبأ", "saba"), ("زُربيان الميناء", "mina"), ("شاورما الدائري", "dairi"), ("برجر نُقُم", "nuqum"), ("مخبازة تهامة", "tihama"), ("بيتزا عطّان", "attan"), ("سمن وعسل", "samn"), ("بُن حراز", "haraz"), ("عصائر بلقيس", "bilqis"), ("فطور الصافية", "safiya") })
        {
            if (Rid(name) is not { } id) continue;
            string logo = $"/seed/{key}-logo.webp", cover = $"/seed/{key}-cover.webp";
            s.Exec("UPDATE Restaurants SET ImageUrl=COALESCE(ImageUrl,@logo), CoverUrl=COALESCE(CoverUrl,@cover) WHERE Id=@id", new { logo, cover, id });
            Add(logo, "logo", id, 512, 512); Add(cover, "cover", id, 1280, 720);
        }
        s.Exec("UPDATE Banners SET Layout='photo', ImageUrl='/seed/nuqum-ad.webp', Color='#C4461A' WHERE CouponCode='AHLAN' AND ImageUrl IS NULL");
        s.Exec("UPDATE Banners SET Layout='photo', ImageUrl='/seed/saba-ad.webp', OwnerId=RestaurantId WHERE Icon='curry' AND ImageUrl IS NULL");
        Add("/seed/nuqum-ad.webp", "banner", null, 1280, 640); Add("/seed/saba-ad.webp", "banner", Rid("موقد سبأ"), 1280, 640);
        s.Exec("UPDATE Banners SET Views=640+Id*211, Clicks=38+Id*17, CreatedAt=@now", new { now });
        if (Rid("بيتزا عطّان") is { } n) { s.Insert("Banners", new Banner { Title = "بيتزا الخميس", Subtitle = "الثانية بنصف السعر", Icon = "pizza", Color = "#A3281E", Layout = "full", ImageUrl = "/seed/attan-ad.webp", RestaurantId = n, OwnerId = n, Sort = 4, Views = 512, Clicks = 61, CreatedAt = now }); Add("/seed/attan-ad.webp", "banner", n, 1280, 640); }
        if (Rid("سمن وعسل") is { } g) { s.Insert("Banners", new Banner { Title = "بنت الصحن للعزومة", Subtitle = "تُخبز في يومها بالسمن والعسل", Icon = "honey", Color = "#A8446B", Layout = "photo", ImageUrl = "/seed/samn-ad.webp", RestaurantId = g, OwnerId = g, Status = AdStatus.Pending, Sort = 50, CreatedAt = now }); Add("/seed/samn-ad.webp", "banner", g, 1280, 640); }
        if (Rid("حَرَضة") is { } o) Add("/seed/harada-ad.webp", "banner", o, 1280, 640);
    }

    private static void Demo(Session s)
    {
        var set = new AppSettings(); var rnd = new Random(20); var now = Clock.Now;
        string[] cats = ["شعبي:pot", "مندي وحنيذ:curry", "عدني:rice", "شاورما:wrap", "برجر:burger", "أسماك:fish", "بيتزا:pizza", "حلويات:honey", "قهوة وشاي:coffee", "عصائر:mango", "فطور:egg"];
        for (var i = 0; i < cats.Length; i++) s.Insert("Categories", new Category { Name = cats[i].Split(':')[0], Icon = cats[i].Split(':')[1], Sort = i + 1 });

        // Invented restaurants. Prices are in minor units (160000 = 1,600 rials) and follow what menus in Sana'a showed at the end of 2026.
        Shop[] shops =
        [
            new("حَرَضة", "سلتة وفحسة تصل وهي تفور في حرضتها", 1, "pot", "#8E2B1F", .012, .008, 15, 100000, true, "شارع هائل",
                [("من الحرضة", [new("سلتة بلدي", "مرق لحم وحلبة وسحاوق، مع خبز ملوج", 90000, "pot", true, "portion", 0, 620), new("فحسة لحم عجل", "لحم مفتت يُطهى أربع ساعات وحلبة مخفوقة", 170000, "pot", true, "portion", 0, 780), new("عقدة دجاج", "دجاج وطماطم وبصل وبسباس في الحرضة", 180000, "pot", false, "spice", 0, 540), new("عصيد بالمرق", "عصيد بُر ومرق لحم", 140000, "bowl", false, "", 0, 690)]),
                 ("جنب السفرة", [new("خبز ملوج", "رغيف كبير من التنور", 20000, "flatbread", true), new("شفوت", "لحوح ولبن وخضرة", 70000, "salad", false, "", 0, 310), new("سحاوق بالجبن", "طماطم وبسباس وجبن بلدي", 40000, "tomato")])]),
            new("موقد سبأ", "مندي وحنيذ من تحت الأرض إلى بيتك", 2, "curry", "#B26A12", -.018, .006, 25, 150000, true, "شارع الستين",
                [("من الموقد", [new("نص دجاج مندي", "نصف دجاجة مع أرز مندي وسحاوق", 190000, "chicken", true, "rice", 230000, 860), new("نفر لحم مندي", "لحم غنم بلدي وأرز بالزعفران", 460000, "curry", true, "rice", 0, 1120), new("حنيذ لحم", "لحم ملفوف بورق الموز ومطهو على مهل", 480000, "meat", true, "rice", 0, 1060), new("مضبي دجاج", "دجاج على الحجر الساخن", 210000, "chicken", false, "rice", 0, 820)]),
                 ("صواني", [new("صينية العيلة", "دجاجة وربع لحم وأرز لخمسة أشخاص", 1350000, "plate", false, "", 1500000, 4800), new("رز مندي", "نفر", 60000, "rice"), new("مرق", "مرق لحم صافي", 30000, "bowl")])]),
            new("زُربيان الميناء", "طعم عدن: زربيان وصانونة وشاي ملبّن", 3, "rice", "#1D5C73", -.030, -.012, 22, 150000, true, "حي الأصبحي",
                [("أطباق عدنية", [new("زربيان لحم", "أرز وبطاط ولحم بالبهارات العدنية", 390000, "rice", true, "spice", 0, 1040), new("زربيان دجاج", "دجاج متبّل بالزبادي وأرز", 250000, "curry", true, "spice", 0, 880), new("صانونة سمك", "ديرك بصلصة التمر الهندي", 320000, "pot", false, "spice", 0, 610)]),
                 ("مع الشاي", [new("شاي عدني", "ملبّن بالهيل والقرنفل", 30000, "tea", true, "sugar", 0, 140), new("مقصقص", "ست حبات بالهيل", 50000, "donut", false, "", 0, 420), new("باجية", "عشر حبات مع بسباس", 60000, "falafel", false, "", 0, 390)])]),
            new("شاورما الدائري", "صاروخ وعربي وصحون، إلى آخر الليل", 4, "wrap", "#9A5B13", .006, -.014, 12, 100000, true, "الشارع الدائري",
                [("شاورما", [new("شاورما صاروخ", "خبز صاج كبير وثومية وبطاطس", 80000, "wrap", true, "extra", 0, 650), new("شاورما عربي", "مقطعة مع بطاطس ومخلل", 130000, "wrap", true, "extra", 0, 720), new("صحن شاورما عائلي", "نص كيلو مع كل الإضافات", 420000, "plate", false, "", 480000, 2100)]),
                 ("خفايف", [new("بطاطس", "مقرمشة مع كتشب", 50000, "fries", false, "size", 0, 410), new("ساندويتش كبدة", "كبدة بلدي وبسباس", 70000, "baguette", false, "spice", 0, 380)])]),
            new("برجر نُقُم", "لحم بلدي يُفرم كل صباح وخبز طري", 5, "burger", "#C4461A", .009, .021, 18, 150000, true, "حي شعوب",
                [("برجر", [new("نُقُم المزدوج", "قطعتا لحم وجبن شيدر وبصل مكرمل", 240000, "burger", true, "extra", 0, 920), new("برجر دجاج مقرمش", "صدر دجاج وملفوف وصوص حار", 180000, "burger", true, "extra", 210000, 760), new("برجر لحم كلاسيك", "قطعة لحم وخس وطماطم", 150000, "burger", false, "extra", 0, 640)]),
                 ("مع البرجر", [new("بطاطس بالجبن", "جبن سائل وبسباس", 110000, "fries", true, "size", 0, 540), new("أجنحة دجاج", "ثماني قطع مع صوص", 190000, "chicken", false, "spice", 0, 610), new("ميلك شيك", "فانيلا أو شوكولاتة", 120000, "shake", false, "size", 0, 480)])]),
            new("مخبازة تهامة", "سمك يُشوى في التنور مع خبز وعسل", 6, "fish", "#1F6E68", -.012, .024, 24, 200000, false, "حي السبعين",
                [("من التنور", [new("سمك مخبازة", "ديرك كامل مشوي مع خبز رطب وسحاوق", 520000, "fish", true, "spice", 0, 740), new("جمبري مقلي", "ربع كيلو مع ليمون", 430000, "shrimp", true, "spice", 0, 520), new("فتة موز بالعسل", "خبز تنور وموز وعسل وسمن", 180000, "honey", false, "", 0, 690)])]),
            new("بيتزا عطّان", "عجينة تختمر يومًا كاملًا وجبن كثير", 7, "pizza", "#A3281E", -.022, -.020, 22, 150000, false, "حي عطّان",
                [("بيتزا", [new("مارغريتا", "صلصة طماطم وموزاريلا وريحان", 220000, "pizza", true, "size", 0, 780), new("بيتزا شاورما", "شاورما دجاج وثومية وجبن", 290000, "pizza", true, "size", 340000, 940), new("بيتزا خضار", "فلفل وزيتون وطماطم وبصل", 240000, "pizza", false, "size", 0, 700)]),
                 ("فطائر", [new("فطيرة جبن بالعسل", "عجينة طرية وعسل بلدي", 90000, "flatbread", false, "", 0, 430), new("معكرونة بالبشاميل", "لحم وجبن ذائب", 200000, "pasta", false, "", 0, 810)])]),
            new("سمن وعسل", "بنت الصحن وكنافة وحلويات تُخبز في يومها", 8, "honey", "#A8446B", .020, -.006, 20, 120000, true, "حي الحصبة",
                [("يمني", [new("بنت الصحن", "طبقات رقيقة بالسمن البلدي والعسل والحبة السوداء", 260000, "honey", true, "", 0, 980), new("معصوب ملكي", "موز وخبز وقشطة وعسل", 150000, "custard", true, "", 0, 720)]),
                 ("شرقي وغربي", [new("كنافة بالجبن", "ساخنة مع قطر", 130000, "pie", false, "", 0, 540), new("كيك الفراولة", "قطعة بكريمة طازجة", 90000, "cake", true, "", 0, 460), new("كوكيز", "ثلاث حبات بالشوكولاتة", 70000, "cookie", false, "", 0, 390)])]),
            new("بُن حراز", "بن خولاني وحرازي يُحمّص في المحل كل أسبوع", 9, "coffee", "#5A3A24", -.006, -.006, 8, 70000, true, "حي حدة",
                [("ساخن", [new("قهوة قشر", "قشر البن بالزنجبيل", 40000, "coffee", true, "sugar", 0, 60), new("بُن مقطّر", "حراز تجفيف طبيعي", 110000, "coffee", true, "", 0, 10), new("لاتيه", "إسبريسو يمني وحليب", 120000, "coffee", false, "sugar", 0, 180), new("شاي حليب", "بالهيل", 30000, "tea", false, "sugar", 0, 150)]),
                 ("بارد ومخبوزات", [new("آيس لاتيه", "بارد بحليب طازج", 140000, "iced", true, "sugar", 0, 210), new("كعك بالسمن", "أربع حبات", 50000, "cookie"), new("كرواسون", "بالزبدة", 80000, "croissant", false, "", 0, 270)])]),
            new("عصائر بلقيس", "فواكه طازجة من تهامة والجوف، تُعصر عند الطلب", 10, "mango", "#4C7A2E", .003, .014, 8, 70000, false, "حي التحرير",
                [("عصائر", [new("مانجو تهامي", "كثيف دون سكر مضاف", 80000, "mango", true, "size", 0, 190), new("ليمون ونعناع", "بارد ومنعش", 60000, "lemon", true, "size", 0, 90), new("عصير مشكل", "طبقات فواكه وقشطة", 120000, "juice", false, "size", 0, 340), new("بطيخ", "موسمي", 60000, "watermelon", false, "size", 0, 110)])]),
            new("فطور الصافية", "فول وفاصوليا ومطبّق من بعد الفجر", 11, "egg", "#B07A10", -.008, .013, 12, 80000, false, "حي الصافية",
                [("الصبوح", [new("فول قلابة", "فول بالطماطم والبسباس مع خبز", 80000, "pot", true, "spice", 0, 420), new("فاصوليا بالبيض", "في المقلاة مع خبز ملوج", 100000, "egg", true, "spice", 0, 480), new("شكشوكة", "بيض وطماطم وفلفل", 90000, "egg", false, "spice", 0, 380), new("مطبّق لحم", "عجينة رقيقة ولحم وبيض وكراث", 110000, "sandwich", false, "", 0, 560)])]),
        ];
        var items = new Dictionary<long, List<MenuItem>>(); var rest = new List<Restaurant>();
        foreach (var x in shops)
        {
            var count = rnd.Next(60, 220);
            var r = new Restaurant { Name = x.Name, Description = x.Desc, CategoryId = x.Cat, Icon = x.Icon, Color = x.Color, Phone = $"01000{rest.Count + 100}", Address = x.Area, Lat = set.CenterLat + x.DLat, Lng = set.CenterLng + x.DLng, PrepMinutes = x.Prep, MinOrder = x.Min, IsFeatured = x.Star, CommissionBp = rnd.Next(12, 20) * 100, RatingCount = count, RatingSum = (long)(count * (4.2 + rnd.NextDouble() * .7)), CreatedAt = now - 90 * 86400000L };
            r.Id = s.Insert("Restaurants", r); rest.Add(r); items[r.Id] = [];
            var sec = 0;
            foreach (var (name, dishes) in x.Menu)
            {
                var sid = s.Insert("MenuSections", new MenuSection { RestaurantId = r.Id, Name = name, Sort = ++sec });
                var k = 0;
                foreach (var d in dishes)
                {
                    List<OptionGroup> o = d.Opt switch { "size" => [Size], "extra" => [Extras], "spice" => [Spice], "rice" => [Rice, Spice], "portion" => [Portion, Spice], "sugar" => [Sugar], _ => [] };
                    var m = new MenuItem { RestaurantId = r.Id, SectionId = sid, Name = d.Name, Description = d.Desc, Price = d.Price, OldPrice = d.Old, Icon = d.Icon, Calories = d.Cal, IsPopular = d.Popular, Sort = ++k, OptionsJson = JsonSerializer.Serialize(o, Json.Web) };
                    m.Id = s.Insert("MenuItems", m); items[r.Id].Add(m);
                }
            }
        }

        string cap = AuthService.HashPassword("Captain@123"), staff = AuthService.HashPassword("Admin@123");
        s.Insert("Users", new User { Role = Role.Support, Realm = "staff", Name = "أروى الدعم", Phone = "770000001", PasswordHash = staff, CreatedAt = now });
        s.Insert("Users", new User { Role = Role.Manager, Realm = "staff", Name = "مدير برجر نُقُم", Phone = "770000002", PasswordHash = staff, RestaurantId = rest[4].Id, CreatedAt = now });

        string[] capNames = ["صادق الريمي", "وليد الآنسي", "عمار المقطري", "ياسين الحرازي", "هشام العمري", "معاذ الشرعبي"]; var caps = new List<long>();
        for (var i = 0; i < capNames.Length; i++)
        {
            var id = s.Insert("Users", new User { Role = Role.Captain, Realm = "captain", Name = capNames[i], Phone = $"73300000{i + 1}", PasswordHash = cap, CreatedAt = now - (60 - i) * 86400000L });
            var ok = i < 5; if (ok) caps.Add(id);
            s.Insert("Captains", new Captain { UserId = id, Vehicle = i % 3 == 2 ? "car" : "motorcycle", PlateNo = $"{rnd.Next(1000, 9999)}/{i + 1}", NationalId = $"0000000000{i + 1}", Status = ok ? CaptainStatus.Approved : CaptainStatus.Pending, RatingCount = ok ? 40 + i * 9 : 0, RatingSum = ok ? (long)((40 + i * 9) * 4.7) : 0 });
        }

        string[] first = ["أروى", "خالد", "بلقيس", "عبدالله", "هند", "طه", "أمة الرحمن", "فؤاد", "منى", "بدر", "تقوى", "سلطان"], last = ["الحميري", "الصلوي", "القدسي", "اليافعي", "الكبسي", "الحضرمي", "السقاف", "الأهدل"], areas = ["حي حدة، شارع إيران", "حي الأصبحي، شارع المقالح", "حي السبعين، جوار الحديقة", "حي شعوب، الشارع العام", "شارع هائل", "حي الصافية، شارع تعز"], marks = ["جوار المسجد، الباب الأخضر", "فوق الصيدلية، الدور الثاني", "عمارة بيضاء خلف المدرسة", "مقابل البقالة، الباب الحديدي"];
        var customers = new List<Address>();
        for (var i = 0; i < 40; i++)
        {
            var demo = i == 0;
            var id = s.Insert("Users", new User { Role = Role.Customer, Realm = "customer", Name = demo ? "سلوى الحميري" : $"{first[rnd.Next(first.Length)]} {last[rnd.Next(last.Length)]}", Phone = demo ? "777000001" : $"7770001{i:00}", CreatedAt = now - rnd.Next(1, 60) * 86400000L });
            var a = new Address { UserId = id, Label = "البيت", Line = areas[rnd.Next(areas.Length)], Details = marks[rnd.Next(marks.Length)], Lat = set.CenterLat + (rnd.NextDouble() - .5) * .05, Lng = set.CenterLng + (rnd.NextDouble() - .5) * .05, IsDefault = true };
            a.Id = s.Insert("Addresses", a); customers.Add(a);
            if (demo)
            {
                OrderService.Wallet(s, id, 1500000, "رصيد ترحيبي", null);
                s.Insert("Addresses", new Address { UserId = id, Label = "العمل", Line = "شارع الزبيري", Details = "العمارة الزجاجية، الدور الثالث", Lat = set.CenterLat + .006, Lng = set.CenterLng - .01 });
                s.Exec("INSERT INTO Favorites (UserId,RestaurantId) VALUES (@id,@a),(@id,@b)", new { id, a = rest[0].Id, b = rest[8].Id });
            }
        }

        s.Insert("Coupons", new Coupon { Code = "AHLAN", Description = "خصم 25% على طلبك الأول", Kind = CouponKind.Percent, Value = 25, MinOrder = 200000, MaxDiscount = 150000, PerUserLimit = 1, EndsAt = now + 60 * 86400000L });
        s.Insert("Coupons", new Coupon { Code = "TAWSEEL", Description = "توصيل مجاني للطلبات الكبيرة", Kind = CouponKind.FreeDelivery, MinOrder = 400000, PerUserLimit = 3, EndsAt = now + 30 * 86400000L });
        s.Insert("Coupons", new Coupon { Code = "GHADA500", Description = "خصم 500 ريال على الغداء", Kind = CouponKind.Fixed, Value = 50000, MinOrder = 300000, UsageLimit = 500, PerUserLimit = 2, EndsAt = now + 14 * 86400000L });
        s.Insert("Banners", new Banner { Title = "ربع الحساب علينا", Subtitle = "خصم 25% على أول طلب", Icon = "burger", Color = "#C4461A", CouponCode = "AHLAN", Sort = 1 });
        s.Insert("Banners", new Banner { Title = "غداك من تحت الأرض", Subtitle = "مندي وحنيذ من موقد سبأ", Icon = "curry", Color = "#B26A12", RestaurantId = rest[1].Id, Sort = 2 });
        s.Insert("Banners", new Banner { Title = "التوصيل علينا الليلة", Subtitle = "للطلبات من 4,000 ريال", Icon = "scooter", Color = "#2F6B4F", CouponCode = "TAWSEEL", Sort = 3 });
        // Placeholder accounts: customers must never see these on a real server, so they exist in the demo only.
        set = set with { PayAccounts = [new("الكريمي", "000-DEMO-1", "حساب تجريبي", true), new("جيب", "000-DEMO-2", "حساب تجريبي", true), new("ون كاش", "000-DEMO-3", "حساب تجريبي", true), new("جوالي", "000-DEMO-4", "حساب تجريبي", true), new("فلوسك", "000-DEMO-5", "حساب تجريبي", false)] };
        s.Exec("INSERT INTO Settings (Key,Value) VALUES ('app',@J)", new { J = JsonSerializer.Serialize(set) });
        s.Insert("TopUps", new TopUp { UserId = customers[2].UserId, Provider = "الكريمي", Amount = 1000000, Reference = "DEMO-7741", CreatedAt = now - 3600000 });
        s.Insert("TopUps", new TopUp { UserId = customers[5].UserId, Provider = "جيب", Amount = 500000, Reference = "DEMO-2290", CreatedAt = now - 1800000 });

        // Two weeks of finished orders so reports have something to show.
        string[] good = ["وصل يفور والتغليف مرتب", "الطعم مثل كل مرة، ممتاز", "الكابتن محترم وسريع", "الكمية كبيرة وتستاهل", "أحسن سلتة طلبتها هذا الشهر"], bad = ["تأخر قليلًا لكن الطعم جيد", "نسوا السحاوق"];
        int[] hours = [7, 8, 8, 9, 11, 12, 12, 13, 13, 13, 14, 14, 18, 19, 19, 20, 20, 21, 21, 22]; var day0 = set.DayStart(now); var plan = new List<long>();
        for (var d = 13; d >= 0; d--)
            for (var i = rnd.Next(26, 40) + (13 - d); i > 0; i--)
            {
                var at = day0 - d * 86400000L + hours[rnd.Next(hours.Length)] * 3600000L + rnd.Next(3600) * 1000L;
                if (at < now - 90 * 60000L) plan.Add(at);
            }
        foreach (var at in plan.Order())
        {
            var r = rest[(int)(Math.Pow(rnd.NextDouble(), 1.4) * rest.Count)]; var a = customers[rnd.Next(100) < 9 ? 0 : rnd.Next(1, customers.Count)]; var menu = items[r.Id];
            var lines = Enumerable.Range(0, rnd.Next(1, 4)).Select(_ => menu[rnd.Next(menu.Count)]).DistinctBy(m => m.Id).Select(m => new OrderItem { ItemId = m.Id, Name = m.Name, Icon = m.Icon, Qty = rnd.Next(1, 3), UnitPrice = m.Price }).ToList();
            var dist = Geo.DistanceMeters(r.Lat, r.Lng, a.Lat, a.Lng); var q = Pricing.Calculate(lines.Sum(l => l.UnitPrice * l.Qty), dist, rnd.Next(4) == 0 ? 20000 : 0, set.Tariff, r.CommissionBp, null);
            var cancelled = rnd.Next(100) < 6; var c = caps[rnd.Next(caps.Count)]; var picked = at + (r.PrepMinutes + rnd.Next(2, 9)) * 60000L; var done = picked + (6 + dist / 400 + rnd.Next(8)) * 60000L;
            var o = new Order { Number = Guid.NewGuid().ToString("N"), RequestId = Guid.NewGuid().ToString("N"), CustomerId = a.UserId, RestaurantId = r.Id, CaptainId = cancelled ? null : c, Status = cancelled ? OrderStatus.Cancelled : OrderStatus.Delivered, Payment = PaymentMethod.Cash, Subtotal = q.Subtotal, DeliveryFee = q.DeliveryFee, ServiceFee = q.ServiceFee, Tip = q.Tip, Total = q.Total, CaptainFee = q.CaptainFee, Commission = q.Commission, AddressLine = a.Line, AddressDetails = a.Details, Lat = a.Lat, Lng = a.Lng, DistanceM = dist, DeliveryPin = "0000", EtaMinutes = OrderService.Eta(r, dist), CreatedAt = at, AcceptedAt = at + 60000, ReadyAt = cancelled ? null : picked - 60000, PickedAt = cancelled ? null : picked, DeliveredAt = cancelled ? null : done, CancelledAt = cancelled ? at + 240000 : null, CancelReason = cancelled ? "الصنف غير متوفر" : null };
            o.Id = s.Insert("Orders", o); s.Exec("UPDATE Orders SET Number=@N WHERE Id=@Id", new { N = (10000 + o.Id).ToString(), o.Id });
            foreach (var l in lines) { l.OrderId = o.Id; s.Insert("OrderItems", l); }
            s.Exec("INSERT INTO OrderEvents (OrderId,Status,At,Note) VALUES (@Id,0,@at,''),(@Id,@Status,@end,'')", new { o.Id, at, o.Status, end = o.DeliveredAt ?? o.CancelledAt });
            if (cancelled) continue;
            s.Exec("UPDATE Captains SET CompletedCount=CompletedCount+1, Balance=Balance+@E, CashInHand=CashInHand+@Total WHERE UserId=@c", new { E = o.CaptainFee + o.Tip, o.Total, c });
            s.Exec("INSERT INTO CaptainLedger (CaptainId,OrderId,Kind,Amount,Note,CreatedAt) VALUES (@c,@Id,'earning',@CaptainFee,@N,@done),(@c,@Id,'cash',@Total,@M,@done)", new { c, o.Id, o.CaptainFee, o.Total, N = $"توصيل {10000 + o.Id}", M = $"نقد محصّل {10000 + o.Id}", done });
            if (o.Tip > 0) s.Exec("INSERT INTO CaptainLedger (CaptainId,OrderId,Kind,Amount,Note,CreatedAt) VALUES (@c,@Id,'tip',@Tip,@N,@done)", new { c, o.Id, o.Tip, N = $"إكرامية {10000 + o.Id}", done });
            if (rnd.Next(3) == 0)
            {
                var stars = rnd.Next(10) < 8 ? 5 : rnd.Next(3, 5);
                s.Exec("INSERT INTO Reviews (OrderId,RestaurantId,CaptainId,CustomerId,FoodStars,CaptainStars,Comment,CreatedAt) VALUES (@Id,@RestaurantId,@c,@CustomerId,@stars,5,@Cm,@done)", new { o.Id, o.RestaurantId, c, o.CustomerId, stars, Cm = stars == 5 ? good[rnd.Next(good.Length)] : bad[rnd.Next(bad.Length)], done });
            }
        }
        // Captains settle every midnight, so only today's cash is still with them.
        foreach (var c in caps)
        {
            s.Exec("INSERT INTO CaptainLedger (CaptainId,Kind,Amount,Note,CreatedAt) SELECT CaptainId,'settlement',SUM(CASE WHEN Kind='cash' THEN -Amount ELSE Amount END),'تسوية: سلّم الكابتن النقد',@day0+(CreatedAt-@day0)/86400000*86400000 FROM CaptainLedger WHERE CaptainId=@c AND CreatedAt<@day0 GROUP BY (CreatedAt-@day0)/86400000", new { c, day0 });
            s.Exec("UPDATE Captains SET Balance=(SELECT COALESCE(SUM(CaptainFee+Tip),0) FROM Orders WHERE CaptainId=@c AND Status=5 AND DeliveredAt>=@day0), CashInHand=(SELECT COALESCE(SUM(Total),0) FROM Orders WHERE CaptainId=@c AND Status=5 AND DeliveredAt>=@day0) WHERE UserId=@c", new { c, day0 });
        }
        s.Insert("Notifications", new Notification { UserId = customers[0].UserId, Title = "أهلًا بك في زوّادة", Body = "خصم 25% على أول طلب بالرمز AHLAN", Kind = "offer", CreatedAt = now });
        var tid = s.Insert("Tickets", new Ticket { UserId = customers[3].UserId, Subject = "صنف ناقص من الطلب", CreatedAt = now - 7200000, UpdatedAt = now - 7200000 });
        s.Exec("INSERT INTO TicketMessages (TicketId,SenderId,IsStaff,Body,CreatedAt) VALUES (@tid,@U,0,'وصل الطلب بدون السحاوق والخبز، أرجو المعالجة',@T)", new { tid, U = customers[3].UserId, T = now - 7200000 });
    }
}
