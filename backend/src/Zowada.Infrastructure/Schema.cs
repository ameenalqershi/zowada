namespace Zowada.Infrastructure;

/// <summary>Versioned migrations. To change the schema, append a new entry; never edit one that has shipped.</summary>
public static class Schema
{
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, Role INTEGER NOT NULL, Realm TEXT NOT NULL, Name TEXT NOT NULL,
          Phone TEXT NOT NULL, PasswordHash TEXT, RestaurantId INTEGER, WalletBalance INTEGER NOT NULL DEFAULT 0 CHECK (WalletBalance >= 0),
          IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt INTEGER NOT NULL, UNIQUE (Phone, Realm));
        CREATE TABLE Otps (Phone TEXT PRIMARY KEY, CodeHash TEXT NOT NULL, ExpiresAt INTEGER NOT NULL, SentAt INTEGER NOT NULL, Attempts INTEGER NOT NULL DEFAULT 0);
        CREATE TABLE RefreshTokens (Hash TEXT PRIMARY KEY, UserId INTEGER NOT NULL REFERENCES Users(Id) ON DELETE CASCADE, ExpiresAt INTEGER NOT NULL);
        CREATE INDEX IX_Refresh_User ON RefreshTokens(UserId);
        CREATE TABLE Addresses (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id), Label TEXT NOT NULL, Line TEXT NOT NULL,
          Details TEXT NOT NULL, Lat REAL NOT NULL, Lng REAL NOT NULL, IsDefault INTEGER NOT NULL DEFAULT 0);
        CREATE INDEX IX_Addr_User ON Addresses(UserId);
        CREATE TABLE Categories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Icon TEXT NOT NULL, Sort INTEGER NOT NULL, IsActive INTEGER NOT NULL);
        CREATE TABLE Restaurants (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Description TEXT NOT NULL, CategoryId INTEGER NOT NULL REFERENCES Categories(Id),
          Icon TEXT NOT NULL, Color TEXT NOT NULL, ImageUrl TEXT, Phone TEXT NOT NULL, Address TEXT NOT NULL, Lat REAL NOT NULL, Lng REAL NOT NULL,
          IsOpen INTEGER NOT NULL, IsActive INTEGER NOT NULL, IsFeatured INTEGER NOT NULL, OpenFrom INTEGER NOT NULL, OpenTo INTEGER NOT NULL,
          PrepMinutes INTEGER NOT NULL, MinOrder INTEGER NOT NULL, CommissionBp INTEGER NOT NULL, RatingSum INTEGER NOT NULL DEFAULT 0,
          RatingCount INTEGER NOT NULL DEFAULT 0, CreatedAt INTEGER NOT NULL);
        CREATE TABLE MenuSections (Id INTEGER PRIMARY KEY AUTOINCREMENT, RestaurantId INTEGER NOT NULL REFERENCES Restaurants(Id), Name TEXT NOT NULL, Sort INTEGER NOT NULL);
        CREATE TABLE MenuItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, RestaurantId INTEGER NOT NULL REFERENCES Restaurants(Id), SectionId INTEGER NOT NULL REFERENCES MenuSections(Id),
          Name TEXT NOT NULL, Description TEXT NOT NULL, Price INTEGER NOT NULL CHECK (Price >= 0), OldPrice INTEGER NOT NULL DEFAULT 0, Icon TEXT NOT NULL, ImageUrl TEXT,
          Calories INTEGER NOT NULL DEFAULT 0, IsAvailable INTEGER NOT NULL, IsPopular INTEGER NOT NULL, Sort INTEGER NOT NULL, OptionsJson TEXT NOT NULL DEFAULT '[]');
        CREATE INDEX IX_Items_Rest ON MenuItems(RestaurantId);
        CREATE TABLE Captains (UserId INTEGER PRIMARY KEY REFERENCES Users(Id), Vehicle TEXT NOT NULL, PlateNo TEXT NOT NULL, NationalId TEXT NOT NULL, Status INTEGER NOT NULL,
          IsOnline INTEGER NOT NULL DEFAULT 0, Lat REAL, Lng REAL, LocationAt INTEGER NOT NULL DEFAULT 0, CashInHand INTEGER NOT NULL DEFAULT 0, Balance INTEGER NOT NULL DEFAULT 0,
          RatingSum INTEGER NOT NULL DEFAULT 0, RatingCount INTEGER NOT NULL DEFAULT 0, CompletedCount INTEGER NOT NULL DEFAULT 0);
        CREATE TABLE Orders (Id INTEGER PRIMARY KEY AUTOINCREMENT, Number TEXT NOT NULL UNIQUE, RequestId TEXT NOT NULL, CustomerId INTEGER NOT NULL REFERENCES Users(Id),
          RestaurantId INTEGER NOT NULL REFERENCES Restaurants(Id), CaptainId INTEGER REFERENCES Users(Id), Status INTEGER NOT NULL, Payment INTEGER NOT NULL,
          Subtotal INTEGER NOT NULL, DeliveryFee INTEGER NOT NULL, ServiceFee INTEGER NOT NULL, Discount INTEGER NOT NULL, Tip INTEGER NOT NULL, Total INTEGER NOT NULL,
          CaptainFee INTEGER NOT NULL, Commission INTEGER NOT NULL, CouponCode TEXT, Notes TEXT NOT NULL, AddressLine TEXT NOT NULL, AddressDetails TEXT NOT NULL,
          Lat REAL NOT NULL, Lng REAL NOT NULL, DistanceM INTEGER NOT NULL, DeliveryPin TEXT NOT NULL, PinAttempts INTEGER NOT NULL DEFAULT 0, EtaMinutes INTEGER NOT NULL,
          CreatedAt INTEGER NOT NULL, AcceptedAt INTEGER, ReadyAt INTEGER, PickedAt INTEGER, DeliveredAt INTEGER, CancelledAt INTEGER, CancelReason TEXT,
          NoCaptainAlerted INTEGER NOT NULL DEFAULT 0, UNIQUE (CustomerId, RequestId));
        CREATE INDEX IX_Orders_Status ON Orders(Status, CreatedAt);
        CREATE INDEX IX_Orders_Cust ON Orders(CustomerId, CreatedAt);
        CREATE INDEX IX_Orders_Rest ON Orders(RestaurantId, CreatedAt);
        CREATE INDEX IX_Orders_Capt ON Orders(CaptainId, CreatedAt);
        CREATE INDEX IX_Orders_Time ON Orders(CreatedAt);
        CREATE TABLE OrderItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL REFERENCES Orders(Id), ItemId INTEGER NOT NULL, Name TEXT NOT NULL, Icon TEXT NOT NULL,
          ImageUrl TEXT, Qty INTEGER NOT NULL, UnitPrice INTEGER NOT NULL, OptionsText TEXT NOT NULL, OptionIds TEXT NOT NULL, Notes TEXT NOT NULL);
        CREATE INDEX IX_OItems_Order ON OrderItems(OrderId);
        CREATE TABLE OrderEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL REFERENCES Orders(Id), Status INTEGER NOT NULL, At INTEGER NOT NULL, ByUserId INTEGER, Note TEXT NOT NULL);
        CREATE INDEX IX_OEvents_Order ON OrderEvents(OrderId);
        CREATE TABLE Offers (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL REFERENCES Orders(Id), CaptainId INTEGER NOT NULL, State INTEGER NOT NULL, CreatedAt INTEGER NOT NULL, ExpiresAt INTEGER NOT NULL);
        CREATE INDEX IX_Offers_Order ON Offers(OrderId, State);
        CREATE INDEX IX_Offers_Capt ON Offers(CaptainId, State);
        CREATE TABLE Messages (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL REFERENCES Orders(Id), SenderId INTEGER NOT NULL, Body TEXT NOT NULL, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Msg_Order ON Messages(OrderId);
        CREATE TABLE Reviews (OrderId INTEGER PRIMARY KEY REFERENCES Orders(Id), RestaurantId INTEGER NOT NULL, CaptainId INTEGER, CustomerId INTEGER NOT NULL,
          FoodStars INTEGER NOT NULL, CaptainStars INTEGER NOT NULL, Comment TEXT NOT NULL, IsHidden INTEGER NOT NULL DEFAULT 0, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Rev_Rest ON Reviews(RestaurantId);
        CREATE TABLE WalletTx (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id), Amount INTEGER NOT NULL, Note TEXT NOT NULL, OrderId INTEGER, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Wallet_User ON WalletTx(UserId);
        CREATE TABLE CaptainLedger (Id INTEGER PRIMARY KEY AUTOINCREMENT, CaptainId INTEGER NOT NULL, OrderId INTEGER, Kind TEXT NOT NULL, Amount INTEGER NOT NULL, Note TEXT NOT NULL, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Ledger_Capt ON CaptainLedger(CaptainId, CreatedAt);
        CREATE TABLE Coupons (Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Description TEXT NOT NULL, Kind INTEGER NOT NULL, Value INTEGER NOT NULL, MinOrder INTEGER NOT NULL,
          MaxDiscount INTEGER NOT NULL, StartsAt INTEGER NOT NULL, EndsAt INTEGER NOT NULL, UsageLimit INTEGER NOT NULL, PerUserLimit INTEGER NOT NULL, UsedCount INTEGER NOT NULL DEFAULT 0, IsActive INTEGER NOT NULL);
        CREATE TABLE Banners (Id INTEGER PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL, Subtitle TEXT NOT NULL, Icon TEXT NOT NULL, Color TEXT NOT NULL, RestaurantId INTEGER, CouponCode TEXT, Sort INTEGER NOT NULL, IsActive INTEGER NOT NULL);
        CREATE TABLE Favorites (UserId INTEGER NOT NULL, RestaurantId INTEGER NOT NULL, PRIMARY KEY (UserId, RestaurantId));
        CREATE TABLE Notifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, Title TEXT NOT NULL, Body TEXT NOT NULL, Kind TEXT NOT NULL, RefId INTEGER, IsRead INTEGER NOT NULL DEFAULT 0, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Notif_User ON Notifications(UserId, Id);
        CREATE TABLE Tickets (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id), OrderId INTEGER, Subject TEXT NOT NULL, Status INTEGER NOT NULL, CreatedAt INTEGER NOT NULL, UpdatedAt INTEGER NOT NULL);
        CREATE TABLE TicketMessages (Id INTEGER PRIMARY KEY AUTOINCREMENT, TicketId INTEGER NOT NULL REFERENCES Tickets(Id), SenderId INTEGER NOT NULL, IsStaff INTEGER NOT NULL, Body TEXT NOT NULL, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_TMsg ON TicketMessages(TicketId);
        CREATE TABLE Settings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL);
        CREATE TABLE Audit (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, UserName TEXT NOT NULL, Action TEXT NOT NULL, Details TEXT NOT NULL, CreatedAt INTEGER NOT NULL);
        """,
        """
        ALTER TABLE Restaurants ADD COLUMN CoverUrl TEXT;
        ALTER TABLE MenuItems ADD COLUMN ImagesJson TEXT NOT NULL DEFAULT '[]';
        UPDATE MenuItems SET ImagesJson='["'||ImageUrl||'"]' WHERE ImageUrl IS NOT NULL;
        ALTER TABLE Users ADD COLUMN AvatarUrl TEXT;
        ALTER TABLE Banners ADD COLUMN ImageUrl TEXT;
        ALTER TABLE Banners ADD COLUMN Layout TEXT NOT NULL DEFAULT 'icon';
        ALTER TABLE Banners ADD COLUMN StartsAt INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Banners ADD COLUMN EndsAt INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Banners ADD COLUMN Status INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Banners ADD COLUMN RejectReason TEXT;
        ALTER TABLE Banners ADD COLUMN OwnerId INTEGER;
        ALTER TABLE Banners ADD COLUMN Views INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Banners ADD COLUMN Clicks INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Banners ADD COLUMN CreatedAt INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE Media (Id INTEGER PRIMARY KEY AUTOINCREMENT, Url TEXT NOT NULL UNIQUE, UserId INTEGER, RestaurantId INTEGER, Kind TEXT NOT NULL,
          Bytes INTEGER NOT NULL, Width INTEGER NOT NULL, Height INTEGER NOT NULL, CreatedAt INTEGER NOT NULL);
        CREATE INDEX IX_Media_Rest ON Media(RestaurantId, Id);
        """,
        """
        CREATE TABLE TopUps (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id), Provider TEXT NOT NULL, Amount INTEGER NOT NULL CHECK (Amount > 0),
          Reference TEXT NOT NULL, ReceiptUrl TEXT, Status INTEGER NOT NULL DEFAULT 0, Reason TEXT, CreatedAt INTEGER NOT NULL, ReviewedAt INTEGER, ReviewedBy INTEGER);
        CREATE INDEX IX_TopUps_User ON TopUps(UserId, Id);
        CREATE INDEX IX_TopUps_Status ON TopUps(Status, Id);
        -- One transfer can be claimed once, whoever sends it.
        CREATE UNIQUE INDEX UX_TopUps_Ref ON TopUps(Provider, Reference) WHERE Status <> 2;
        """,
    ];

    public static void Migrate(Database db)
    {
        using var s = db.Open();
        var v = s.Scalar<int>("PRAGMA user_version");
        for (; v < Migrations.Length; v++)
        {
            using var tx = s.Connection.BeginTransaction();
            s.Exec(Migrations[v]);
            s.Exec($"PRAGMA user_version={v + 1}");
            tx.Commit();
        }
    }
}
