# واجهة البرمجة (107 مسارًا)

القائمة الحية: `GET /api/routes`. الدخول بترويسة `Authorization: Bearer <accessToken>`، والبث الحي عبر SignalR على `/live`.
المبالغ بأجزاء العملة (100 = 1.00) والأوقات Unix بالمللي ثانية.

| الطريقة | المسار | الصلاحية |
|---|---|---|
| GET | `/api/addresses` | عميل |
| POST | `/api/addresses` | عميل |
| PUT | `/api/addresses/{id:long}` | عميل |
| DELETE | `/api/addresses/{id:long}` | عميل |
| GET | `/api/admin/audit` | مدير |
| GET | `/api/admin/banners/` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/banners/` | مدير، مدير مطعم |
| DELETE | `/api/admin/banners/{id:long}` | مدير، مدير مطعم |
| POST | `/api/admin/banners/{id:long}/active` | مدير، مدير مطعم |
| POST | `/api/admin/banners/{id:long}/review` | مدير |
| POST | `/api/admin/broadcast` | مدير |
| GET | `/api/admin/captains` | مدير، دعم |
| GET | `/api/admin/captains/{id:long}/ledger` | مدير، دعم |
| POST | `/api/admin/captains/{id:long}/password` | مدير |
| POST | `/api/admin/captains/{id:long}/settle` | مدير |
| POST | `/api/admin/captains/{id:long}/status` | مدير، دعم |
| GET | `/api/admin/categories` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/categories` | مدير |
| DELETE | `/api/admin/categories/{id:long}` | مدير |
| GET | `/api/admin/coupons` | مدير، دعم |
| POST | `/api/admin/coupons` | مدير |
| DELETE | `/api/admin/coupons/{id:long}` | مدير |
| GET | `/api/admin/customers` | مدير، دعم |
| POST | `/api/admin/customers/{id:long}/active` | مدير، دعم |
| GET | `/api/admin/customers/{id:long}/orders` | مدير، دعم |
| POST | `/api/admin/customers/{id:long}/wallet` | مدير |
| GET | `/api/admin/dashboard` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/items` | مدير، دعم، مدير مطعم |
| PUT | `/api/admin/items/{id:long}` | مدير، دعم، مدير مطعم |
| DELETE | `/api/admin/items/{id:long}` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/items/{id:long}/available` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/media/` | مدير، دعم، مدير مطعم |
| DELETE | `/api/admin/media/{id:long}` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/orders` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/orders/{id:long}/assign` | مدير، دعم |
| POST | `/api/admin/orders/{id:long}/status` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/reports` | مدير، دعم |
| GET | `/api/admin/restaurants` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/restaurants` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/restaurants/{id:long}/menu` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/restaurants/{id:long}/open` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/reviews` | مدير، دعم، مدير مطعم |
| POST | `/api/admin/reviews/{id:long}/visible` | مدير، دعم |
| POST | `/api/admin/sections` | مدير، دعم، مدير مطعم |
| DELETE | `/api/admin/sections/{id:long}` | مدير، دعم، مدير مطعم |
| GET | `/api/admin/settings` | مدير |
| PUT | `/api/admin/settings` | مدير |
| GET | `/api/admin/staff` | مدير |
| POST | `/api/admin/staff` | مدير |
| PUT | `/api/admin/staff/{id:long}` | مدير |
| GET | `/api/admin/tickets` | مدير، دعم |
| POST | `/api/admin/tickets/{id:long}/status` | مدير، دعم |
| GET | `/api/admin/topups/` | مدير، دعم |
| POST | `/api/admin/topups/{id:long}/review` | مدير |
| POST | `/api/auth/captain/apply` | عام |
| POST | `/api/auth/login` | عام |
| POST | `/api/auth/logout` | عام |
| POST | `/api/auth/otp` | عام |
| POST | `/api/auth/otp/verify` | عام |
| POST | `/api/auth/refresh` | عام |
| POST | `/api/banners/seen` | عميل |
| POST | `/api/banners/{id:long}/click` | عميل |
| GET | `/api/captain/earnings` | كابتن |
| GET | `/api/captain/history` | كابتن |
| GET | `/api/captain/ledger` | كابتن |
| POST | `/api/captain/location` | كابتن |
| POST | `/api/captain/offers/{id:long}/accept` | كابتن |
| POST | `/api/captain/offers/{id:long}/reject` | كابتن |
| POST | `/api/captain/online` | كابتن |
| POST | `/api/captain/orders/{id:long}/advance` | كابتن |
| POST | `/api/captain/orders/{id:long}/release` | كابتن |
| GET | `/api/captain/state` | كابتن |
| POST | `/api/cart/quote` | عميل |
| GET | `/api/config` | عام |
| GET | `/api/coupons` | عميل |
| PUT | `/api/favorites/{id:long}` | عميل |
| DELETE | `/api/favorites/{id:long}` | عميل |
| GET | `/api/health` | عام |
| GET | `/api/home` | عام |
| GET | `/api/me/` | أي مستخدم مسجّل |
| PUT | `/api/me/` | أي مستخدم مسجّل |
| DELETE | `/api/me/` | أي مستخدم مسجّل |
| PUT | `/api/me/avatar` | أي مستخدم مسجّل |
| GET | `/api/me/notifications` | أي مستخدم مسجّل |
| POST | `/api/me/notifications/read` | أي مستخدم مسجّل |
| PUT | `/api/me/password` | أي مستخدم مسجّل |
| POST | `/api/media` | أي مستخدم مسجّل |
| GET | `/api/media/private/{name}` | أي مستخدم مسجّل |
| POST | `/api/orders` | عميل |
| GET | `/api/orders` | عميل |
| GET | `/api/orders/{id:long}` | أي مستخدم مسجّل |
| POST | `/api/orders/{id:long}/cancel` | عميل |
| GET | `/api/orders/{id:long}/messages` | أي مستخدم مسجّل |
| POST | `/api/orders/{id:long}/messages` | أي مستخدم مسجّل |
| POST | `/api/orders/{id:long}/review` | عميل |
| GET | `/api/restaurants/{id:long}` | عام |
| GET | `/api/restaurants/{id:long}/reviews` | عام |
| GET | `/api/routes` | عام |
| GET | `/api/search` | عام |
| GET | `/api/tickets/` | أي مستخدم مسجّل |
| POST | `/api/tickets/` | أي مستخدم مسجّل |
| GET | `/api/tickets/{id:long}` | أي مستخدم مسجّل |
| POST | `/api/tickets/{id:long}/messages` | أي مستخدم مسجّل |
| GET | `/api/wallet` | عميل |
| GET | `/api/wallet/topups/` | عميل |
| POST | `/api/wallet/topups/` | عميل |
| GET | `/api/wallet/topups/options` | عميل |
