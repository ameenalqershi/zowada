"""Uploads pictures through the real screens on a slowed network and checks progress, cancel, retry, crop and ads."""
import sys
from playwright.sync_api import sync_playwright, expect
B = 'http://127.0.0.1:5080'; PICS = sys.argv[1:4]; OUT = sys.argv[4] if len(sys.argv) > 4 else '/tmp/shots'
with sync_playwright() as p:
    b = p.chromium.launch(args=['--no-proxy-server']); errs = []; n = [0]
    def page(app):
        c = b.new_context(viewport={'width': 390, 'height': 844}, device_scale_factor=2, is_mobile=True, has_touch=True); g = c.new_page(); g.set_default_timeout(12000)
        g.on('pageerror', lambda e: errs.append(str(e))); g.route('**/tile.openstreetmap.org/**', lambda r: r.abort()); g.goto(f'{B}/{app}/'); return g
    def shot(g, name): n[0] += 1; g.wait_for_timeout(350); g.screenshot(path=f'{OUT}/m{n[0]:02d}-{name}.png')
    def slow(g, kbps):
        s = g.context.new_cdp_session(g); s.send('Network.enable'); s.send('Network.emulateNetworkConditions', {'offline': kbps == 0, 'latency': 40, 'downloadThroughput': -1, 'uploadThroughput': kbps * 128 if kbps else -1}); return s
    g = page('admin'); g.get_by_role('button', name='تجربة مدير مطعم').click(); g.locator('form button[type=submit]').click(); g.get_by_text('مبيعات اليوم').wait_for()
    # cover: choose, zoom, rotate, watch, cancel, retry
    g.goto(f'{B}/admin/#/restaurant/3'); g.get_by_text('الهوية البصرية').wait_for(); shot(g, 'identity')
    g.locator('input[type=file]').first.set_input_files(PICS[0]); g.get_by_text('ضبط الصورة').wait_for(); g.get_by_label('تكبير', exact=True).click(); g.get_by_label('تدوير').click(); shot(g, 'crop-rotated'); g.get_by_label('تدوير').click(); g.get_by_label('تدوير').click(); g.get_by_label('تدوير').click()
    box = g.locator('.crop').bounding_box(); g.mouse.move(200, box['y'] + 60); g.mouse.down(); g.mouse.move(250, box['y'] + 80, steps=4); shot(g, 'crop'); g.mouse.up()
    s = slow(g, 120); g.get_by_role('button', name='رفع الصورة').click(); g.get_by_role('progressbar').wait_for(); g.wait_for_function("+document.querySelector('[role=progressbar]').getAttribute('aria-valuenow')>=35"); shot(g, 'progress')
    seen = g.get_by_role('progressbar').get_attribute('aria-valuenow'); assert 0 < int(seen) < 100, seen; expect(g.get_by_role('button', name='ننتظر اكتمال')).to_be_disabled()
    g.get_by_label('إلغاء الرفع').click(); expect(g.get_by_role('progressbar')).to_have_count(0); expect(g.get_by_role('button', name='حفظ المطعم')).to_be_enabled()
    s.send('Network.emulateNetworkConditions', {'offline': False, 'latency': 0, 'downloadThroughput': -1, 'uploadThroughput': -1}); g.route('**/api/media', lambda r: r.abort()); g.locator('input[type=file]').first.set_input_files(PICS[0]); g.get_by_role('button', name='رفع الصورة').click(); g.get_by_text('انقطع الاتصال أثناء الرفع').wait_for(); shot(g, 'failed'); g.unroute('**/api/media')
    g.get_by_label('إعادة المحاولة').click(); expect(g.get_by_role('progressbar')).to_have_count(0); g.wait_for_timeout(500); shot(g, 'uploaded'); g.get_by_role('button', name='حفظ المطعم').click(); g.get_by_text('حُفظ المطعم').wait_for()
    # dish: several at once
    g.goto(f'{B}/admin/#/menu'); g.get_by_text('الزاوية المزدوج').click(); g.get_by_text('صور الوجبة').wait_for(); s = slow(g, 250); g.locator('.sheet input[type=file]').set_input_files(PICS); g.wait_for_function("[...document.querySelectorAll('[role=progressbar]')].some(e=>+e.getAttribute('aria-valuenow')>=30)"); shot(g, 'many')
    s.send('Network.emulateNetworkConditions', {'offline': False, 'latency': 0, 'downloadThroughput': -1, 'uploadThroughput': -1}); expect(g.locator('.sheet .shot img')).to_have_count(3); expect(g.get_by_role('progressbar')).to_have_count(0); g.get_by_label('اجعلها الرئيسية').first.click(); shot(g, 'gallery'); g.get_by_role('button', name='حفظ الصنف').click(); g.get_by_text('حُفظ الصنف').wait_for()
    # ad: design, send, approve, see
    g.goto(f'{B}/admin/#/banners'); g.get_by_role('button', name='تصميم إعلان').click(); g.locator('.sheet input[type=file]').set_input_files(PICS[2]); g.get_by_role('button', name='رفع الصورة').click(); g.wait_for_timeout(1500); g.get_by_placeholder('عرض نهاية الأسبوع').fill('مساء البرجر'); g.locator('.sheet input[maxlength="100"]').fill('اثنان بسعر واحد حتى منتصف الليل'); shot(g, 'ad-editor'); g.get_by_role('button', name='إرسال للموافقة').click(); g.get_by_text('بانتظار الموافقة').first.wait_for(); shot(g, 'ad-pending'); g.goto(f'{B}/admin/#/media'); g.locator('.lib').wait_for(); shot(g, 'library')
    a = page('admin'); a.get_by_role('button', name='تجربة المدير').click(); a.locator('form button[type=submit]').click(); a.get_by_text('بانتظار الموافقة').wait_for(); shot(a, 'admin-home'); a.goto(f'{B}/admin/#/banners'); a.get_by_role('button', name='اعتماد ونشر').first.wait_for(); shot(a, 'admin-ads'); a.locator('.card', has_text='مساء البرجر').get_by_role('button', name='اعتماد ونشر').click(); a.get_by_text('ويظهر الآن').wait_for(); a.goto(f'{B}/admin/#/restaurants'); a.wait_for_timeout(700); shot(a, 'admin-restaurants'); a.goto(f'{B}/admin/#/more'); shot(a, 'admin-more')
    c = page('customer'); c.locator('input').fill('0550000001'); c.get_by_role('button', name='إرسال رمز').click(); c.get_by_text('وضع التجربة').click(); c.get_by_text('مساء البرجر').first.wait_for(); c.wait_for_timeout(500); shot(c, 'home'); c.locator('.page').evaluate('e=>e.scrollTo(0,560)'); shot(c, 'home2'); c.locator('.page').evaluate('e=>e.scrollTo(0,1150)'); shot(c, 'home3')
    c.goto(f'{B}/customer/#/restaurant/3'); c.get_by_text('يحبها الزبائن').wait_for(); c.wait_for_timeout(500); shot(c, 'restaurant'); c.locator('.page').evaluate('e=>e.scrollTo(0,700)'); shot(c, 'menu'); c.locator('section .card.row', has_text='الزاوية المزدوج').click(); c.locator('.slides').wait_for(); shot(c, 'dish'); c.get_by_label('إغلاق').click() if c.get_by_label('إغلاق').count() else c.keyboard.press('Escape'); c.goto(f'{B}/customer/#/restaurant/2?item=5'); shot(c, 'dish-icon')
    c.goto(f'{B}/customer/#/account'); c.get_by_label('تعديل الحساب').click(); c.locator('.sheet input[type=file]').set_input_files(PICS[1]); shot(c, 'avatar-crop'); c.get_by_role('button', name='رفع الصورة').click(); c.get_by_text('تغيّرت صورتك').wait_for(); c.wait_for_timeout(700); shot(c, 'avatar')
    for g in (c, a):
        for w in (340,):
            g.set_viewport_size({'width': w, 'height': 760})
            for x in ('/', '/restaurant/3', '/account' if g is c else '/banners', '/browse' if g is c else '/restaurants'):
                g.goto(g.url.split('#')[0] + '#' + x); g.wait_for_timeout(600); o = g.evaluate("(()=>{const p=document.querySelector('.page');return p.scrollWidth-p.clientWidth})()")
                if o > 0: errs.append(f'overflow {x} {o}')
    b.close(); print('errors:', errs); sys.exit(bool(errs))
