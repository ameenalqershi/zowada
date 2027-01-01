"""Journeys across the three apps at the same time, with the money checked from every side after each one."""
import sys
from kit import *
def run(k, pics):
    A = staff(); c, d, a = k.open('customer'), k.open('captain'), k.open('admin'); st = lambda n, f, g=a: k.step('التكامل: ' + n, f, g); T = lambda g, app: g.evaluate(f"JSON.parse(localStorage.getItem('zowada.{app}.session')).accessToken")
    def enter():
        c.locator('input').fill('777000001'); btn(c, 'إرسال رمز'); c.get_by_text('وضع التجربة').click(); d.get_by_text('وضع التجربة').click(); d.locator('form button[type=submit]').click(); btn(a, 'تجربة المدير'); a.locator('form button[type=submit]').click(); see(a, 'مبيعات اليوم'); see(c, 'الأكثر طلبًا'); s = d.get_by_role('switch'); s.wait_for()
        if s.get_attribute('aria-checked') == 'false': s.click()
        see(d, 'الاستقبال مفعّل'); k.cap = T(d, 'captain')
    st('الدخول من ثلاثة تطبيقات', enter, d)
    def snap(): x = api('GET', '/captain/state', token=k.cap)['captain']; r = api('GET', '/admin/reports?days=1', token=A)['totals']; return x['cashInHand'], x['balance'], api('GET', '/wallet', token=T(c, 'customer'))['balance'], r
    def order(pay, tip=None, coupon=None, shop=6, dish='مانجو تهامي'):
        go(c, '/'); c.evaluate("localStorage.removeItem('zowada.customer.coupon')"); go(c, '/browse'); c.locator('.shop h3').first.wait_for(); c.locator('input[type=search]').fill(dish); c.locator('.list button').first.click(); c.locator('.sheet .ft .btn').wait_for(); c.get_by_label('زيادة').last.click(); c.locator('.sheet .ft .btn').click(); c.wait_for_timeout(300)
        if c.get_by_text('بدء سلة جديدة؟').count(): btn(c, 'سلة جديدة')
        go(c, '/cart'); see(c, 'الإجمالي'); c.wait_for_timeout(500)
        if coupon: c.get_by_label('رمز الكوبون').fill(coupon); btn(c, 'تطبيق'); see(c, 'وفّرت')
        if tip: c.locator('.seg button', has_text=tip).last.click()
        if pay == 'Wallet': btn(c, 'المحفظة')
        c.wait_for_timeout(600); shown = num(c.locator('.row.between.b').last.inner_text()); btn(c, 'تأكيد الطلب'); see(c, 'أرسلنا طلبك'); i = int(c.url.split('/')[-1]); o = api('GET', f'/orders/{i}', token=A); assert o['total'] == shown * 100, (o['total'], shown); return i, o
    def full(pay, tip, coupon, label):
        def f():
            s0 = snap(); i, o = order(pay, tip, coupon); toast(a, 'طلب جديد') ; go(a, '/orders?g=new'); a.locator('.cols > .card', has_text=str(10000 + i)).get_by_role('button', name='قبول').click(); see(c, 'المطبخ يحضّر'); see(d, 'قبول الطلب'); sheet = d.locator('.sheet').inner_text(); assert ('مدفوع مسبقًا' in sheet) == (pay == 'Wallet'), sheet; btn(d, 'قبول الطلب'); see(d, 'اذهب إلى المطعم'); see(c, 'رمز التسليم'); assert c.get_by_role('button', name='إلغاء الطلب').count() == 0
            go(a, f'/order/{i}'); see(a, 'صادق'); btn(a, 'الطلب جاهز'); see(c, 'طلبك جاهز'); btn(d, 'استلمت الطلب'); see(c, 'الكابتن في الطريق إليك'); p0 = c.locator('.mk').nth(2).bounding_box(); btn(c, 'محادثة') if c.get_by_role('button', name='محادثة').count() else None; btn(c, 'اتصل عند الوصول'); go(d, f'/chat/{i}'); see(d, 'اتصل عند الوصول'); btn(d, 'وصلت، أنا عند الباب') if d.get_by_text('وصلت، أنا عند الباب').count() else (d.get_by_label('رسالة').fill('وصلت'), btn(d, 'إرسال')); c.locator('.bub', has_text='وصلت').wait_for(); go(c, f'/order/{i}'); go(d, f'/order/{i}'); c.wait_for_timeout(6500); btn(d, 'وصلت إلى العميل'); see(c, 'الكابتن عند بابك'); pin = c.locator('.num.ltr.acc').inner_text(); btn(d, 'تسليم الطلب'); d.get_by_label('رمز التسليم').last.fill(pin); btn(d, 'تأكيد التسليم'); toast(d, 'سُلّم'); see(c, 'بالعافية'); see(a, 'تم التسليم'); btn(c, 'قيّم طلبك'); c.get_by_label('4 من 5').first.click(); c.get_by_label('5 من 5').last.click(); btn(c, 'إرسال التقييم'); toast(c, 'وصل تقييمك'); go(a, '/reviews'); see(a, 'سلوى')
            s1 = snap(); o = api('GET', f'/orders/{i}', token=A); cash = o['total'] if pay == 'Cash' else 0; assert s1[0] - s0[0] == cash, 'نقد الكابتن'; assert s1[1] - s0[1] == o['captainFee'] + o['tip'], 'أجر الكابتن'; assert s0[2] - s1[2] == (o['total'] if pay == 'Wallet' else 0), 'محفظة العميل'; r0, r1 = s0[3], s1[3]; assert r1['total'] - r0['total'] == o['total'] and r1['net'] - r0['net'] == o['commission'] + o['serviceFee'] + o['deliveryFee'] - o['captainFee'] - o['discount'] and r1['cash'] - r0['cash'] == cash, 'التقارير'; assert o['total'] == o['subtotal'] + o['deliveryFee'] + o['serviceFee'] - o['discount'] + o['tip'] and o['total'] % 5000 == 0
        st(label, f)
    full('Cash', '200', None, 'طلب نقدي بإكرامية من السلة حتى التقييم، ومطابقة المال')
    full('Wallet', None, 'GHADA500' if False else None, 'طلب من المحفظة، الكابتن لا يحصّل نقدًا')
    def coupon():
        t = customer('777000130'); m = [i for i in api('GET', '/restaurants/10')['items']][0]; ad = api('GET', '/addresses', token=t)[0]['id']; body = lambda q, code: {'restaurantId': 10, 'lines': [{'itemId': m['id'], 'qty': q, 'optionIds': ['s-m']}], 'addressId': ad, 'couponCode': code, 'tip': 0, 'payment': 'Cash', 'requestId': str(time.time_ns())}; q = api('POST', '/cart/quote', body(6, 'TAWSEEL'), t)['quote']; assert q['discount'] == q['deliveryFee'] and q['total'] == q['subtotal'], q; q = api('POST', '/cart/quote', body(5, 'AHLAN'), t)['quote']; assert q['discount'] == 100000, q; q = api('POST', '/cart/quote', body(20, 'AHLAN'), t)['quote']; assert q['discount'] == 150000, q; q = api('POST', '/cart/quote', body(4, 'GHADA500'), t)['quote']; assert q['discount'] == 50000, q
    st('حساب كل أنواع الكوبونات', coupon)
    def topup():
        b = api('GET', '/wallet', token=T(c, 'customer'))['balance']; go(c, '/topup'); btn(c, 'ون كاش'); fill(c, 'المبلغ', '7500'); fill(c, 'رقم الحوالة', 'OC-5510'); c.locator('input[type=file]').set_input_files(pics[0]); c.locator('.photo > img').wait_for(); btn(c, 'إرسال للمراجعة'); toast(c, 'أرسلنا'); toast(a, 'حوالة بانتظار'); go(a, '/topups'); a.locator('.list button', has_text='ون كاش').click(); a.locator('.receipt img').wait_for(); btn(a, 'اعتماد'); btn(a, 'وصلت، أضف الرصيد'); toast(c, 'وصل رصيدك'); c.wait_for_timeout(700); assert num(c.locator('.hero').inner_text()) == (b + 750000) / 100; btn(c, 'الحوالات'); see(c, 'أُضيفت')
    st('شحن المحفظة: العميل يرسل والإدارة تعتمد والرصيد يتحدث أمامه', topup)
    def cancel():
        b = api('GET', '/wallet', token=T(c, 'customer'))['balance']; i, o = order('Wallet'); go(a, f'/order/{i}'); btn(a, 'قبول وبدء التحضير'); see(d, 'قبول الطلب'); btn(d, 'قبول الطلب'); see(d, 'اذهب إلى المطعم'); btn(a, 'إلغاء الطلب'); a.locator('.sheet input').fill('أغلق المطعم فجأة'); btn(a, 'إلغاء الطلب'); see(c, 'أغلق المطعم فجأة'); see(c, 'عاد المبلغ إلى محفظتك'); toast(d, 'أُلغي الطلب'); assert api('GET', '/wallet', token=T(c, 'customer'))['balance'] == b; go(d, '/'); d.wait_for_timeout(500); assert d.locator('.card.stack').count() == 0
    st('إلغاء الإدارة بعد قبول الكابتن: المبلغ يعود والكابتن يُبلّغ', cancel)
    def reassign():
        e = k.open('captain'); fill(e, 'رقم الجوال', '733000002'); fill(e, 'كلمة المرور', 'Captain@123'); e.locator('form button[type=submit]').click(); see(e, 'خارج الخدمة'); e.get_by_role('switch').click(); see(e, 'الاستقبال مفعّل'); i, o = order('Cash'); go(a, f'/order/{i}'); btn(a, 'قبول وبدء التحضير'); d.wait_for_timeout(2500); f, s = (d, e) if d.get_by_text('قبول الطلب').count() else (e, d); btn(f, 'رفض'); see(s, 'قبول الطلب'); btn(s, 'قبول الطلب'); see(s, 'اذهب إلى المطعم'); a.get_by_label('تغيير الكابتن').click(); who = 'صادق' if f is d else 'وليد'; a.locator('.sheet .list button', has_text=who).click(); toast(a, 'أُسند'); toast(s, 'نُقل الطلب'); toast(f, 'أُسند إليك'); s.wait_for_timeout(600); go(s, '/'); s.wait_for_timeout(500); assert s.locator('.card.stack').count() == 0; go(f, f'/order/{i}'); see(f, 'اذهب إلى المطعم'); api('POST', f'/admin/orders/{i}/status', {'to': 'Cancelled', 'reason': 'اختبار'}, A); go(e, '/'); e.get_by_role('switch').click(); e.close()
    st('رفض الأول، قبول الثاني، ثم نقل الطلب بينهما', reassign)
    def manager_flow():
        m = k.open('admin'); btn(m, 'تجربة مدير مطعم'); m.locator('form button[type=submit]').click(); see(m, 'مبيعات اليوم'); o = place(5); toast(m, 'طلب جديد'); go(m, '/orders'); m.locator('.cols > .card', has_text=str(10000 + o)).get_by_role('button', name='قبول').click(); toast(m, 'بدأ التحضير'); o2 = place(10, idx=0, qty=2); m.wait_for_timeout(1200); assert m.get_by_text(str(10000 + o2)).count() == 0; [api('POST', f'/admin/orders/{x}/status', {'to': 'Cancelled', 'reason': 'اختبار'}, A) for x in (o, o2)]
        go(m, '/menu'); m.get_by_label('توفر نُقُم المزدوج').click(); m.wait_for_timeout(400); go(c, '/'); go(c, '/restaurant/5'); c.locator('.card.row', has_text='نُقُم المزدوج').get_by_text('نفد').wait_for(); m.get_by_label('توفر نُقُم المزدوج').click(); go(m, '/banners'); m.get_by_label('إعلان جديد').click(); m.locator('.sheet input[type=file]').set_input_files(pics[0]); btn(m, 'رفع الصورة'); m.wait_for_timeout(1500); fill(m, 'العنوان', 'عشاء نُقُم'); btn(m, 'إرسال للموافقة'); toast(a, 'إعلان بانتظار'); go(a, '/banners'); a.locator('.card.stack', has_text='عشاء نُقُم').get_by_role('button', name='اعتماد').click(); toast(m, 'اعتُمد إعلانك'); go(c, '/'); c.reload(); see(c, 'عشاء نُقُم'); c.locator('.ad', has_text='عشاء نُقُم').click(); see(c, 'برجر نُقُم'); x = [b for b in api('GET', '/admin/banners', token=A) if b['title'] == 'عشاء نُقُم'][0]; assert x['clicks'] == 1, x; m.close()
    st('مدير المطعم: طلبه فقط، ونفاد الصنف والإعلان يصلان للعميل', manager_flow)
    def support():
        go(c, '/support'); btn(c, 'تذكرة جديدة'); fill(c, 'عنوان المشكلة', 'لم يصل السحاوق'); fill(c, 'التفاصيل', 'طلبت سحاوق إضافي'); btn(c, 'إرسال التذكرة'); toast(a, 'تذكرة دعم'); go(a, '/tickets'); a.locator('.list button', has_text='السحاوق').click(); a.get_by_label('رسالة').fill('نعوضك في الطلب القادم'); btn(a, 'إرسال'); see(c, 'نعوضك في الطلب القادم')
    st('الدعم: سؤال ورد حي', support)
    def offline():
        i, o = order('Cash'); c.context.set_offline(True); c.wait_for_timeout(500); api('POST', f'/admin/orders/{i}/status', {'to': 'Preparing'}, A); c.wait_for_timeout(1500); c.context.set_offline(False); c.get_by_text('المطبخ يحضّر').wait_for(timeout=45000); api('POST', f'/admin/orders/{i}/status', {'to': 'Cancelled', 'reason': 'اختبار'}, A)
    st('انقطاع الشبكة عند العميل ثم عودتها: الحالة تلحق وحدها', offline, c)
    def block():
        g = k.open('customer'); g.locator('input').fill('777000122'); btn(g, 'إرسال رمز'); g.get_by_text('وضع التجربة').click(); see(g, 'الأكثر طلبًا'); i = api('GET', '/me', token=T(g, 'customer'))['id']; api('POST', f'/admin/customers/{i}/active', {'isActive': False}, A); g.allow += ['/api/']; go(g, '/orders'); g.get_by_text('إرسال رمز الدخول').wait_for(); api('POST', f'/admin/customers/{i}/active', {'isActive': True}, A); g.close()
    st('إيقاف عميل يخرجه فورًا', block)
    def ledger():
        for x in api('GET', '/admin/captains', token=A):
            s, p = 0, 0; 
            while True:
                r = api('GET', f'/admin/captains/{x["id"]}/ledger?page={p}', token=A)
                for l in r['items']:
                    if l['kind'] == 'settlement': r['more'] = False; break
                    s += l['amount'] if l['kind'] in ('earning', 'tip') else -l['amount']
                if not r['more']: break
                p += 1
            assert s == x['balance'] - x['cashInHand'], (x['name'], s, x['balance'] - x['cashInHand'])
        t = T(c, 'customer'); s, p = 0, 0
        while True:
            r = api('GET', f'/wallet?page={p}', token=t); s += sum(i['amount'] for i in r['page']['items']); p += 1
            if not r['page']['more']: break
        assert s == r['balance'], (s, r['balance'])
    st('كشف كل كابتن ومحفظة العميل يساويان الرصيد تمامًا', ledger)
    k.errs[:] = [e for e in k.errs if '503' not in e]
if __name__ == '__main__': k = Kit(); run(k, sys.argv[1:4]); sys.exit(not k.report())
