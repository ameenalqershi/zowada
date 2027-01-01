"""Everything: python3 tests-ui/all.py photo1.jpg photo2.jpg photo3.jpg  (against a fresh demo database)."""
import sys
from kit import *
import admin, captain, customer as cust, flows, mop
k = Kit(); p = sys.argv[1:4]
g = cust.run(k, p); cust.login(g, '777000001'); mop.customer_(k, g, p); g.context.close()
g = captain.run(k, p); g.get_by_text('وضع التجربة').click(); g.locator('form button[type=submit]').click(); g.locator('.tabbar').wait_for(); mop.captain_(k, g, p); g.context.close()
g = admin.run(k, p); btn(g, 'تجربة المدير'); g.locator('form button[type=submit]').click(); g.locator('.tabbar').wait_for(); mop.admin_(k, g, p); g.context.close()
if getattr(k, 'settings', None): api('PUT', '/admin/settings', k.settings, staff())
flows.run(k, p); sys.exit(not k.report())
