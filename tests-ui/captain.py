import sys
from kit import *
def run(k, pics):
    A = staff(); g = k.open('captain'); st = lambda n, f: k.step('الكابتن: ' + n, f, g); S = lambda o, to, r=None: api('POST', f'/admin/orders/{o}/status', {'to': to, 'reason': r}, A)
    def join():
        b = lambda: g.locator('form button[type=submit]'); fill(g, 'رقم الجوال', '733000001'); fill(g, 'كلمة المرور', 'خطأ'); g.allow.append('/auth/login'); b().click(); toast(g, 'غير صحيحة'); g.allow.clear(); btn(g, 'انضم إلينا'); fill(g, 'الاسم الكامل', 'كابتن الاختبار'); fill(g, 'رقم الجوال', '733445566'); fill(g, 'كلمة المرور', '123'); expect(b()).to_be_disabled(); fill(g, 'كلمة المرور', 'Test#2027')
        for v in ('سيارة', 'دراجة', 'دراجة نارية'): btn(g, v, exact=True)
        btn(g, 'سيارة'); fill(g, 'رقم اللوحة', '4521/1'); expect(b()).to_be_disabled(); fill(g, 'رقم الهوية', '01010099999'); b().click(); see(g, 'طلبك قيد المراجعة'); btn(g, 'الدعم'); see(g, 'تذكرة جديدة'); go(g, '/')
        c = [x for x in api('GET', '/admin/captains', token=A) if x['phone'] == '733445566'][0]; assert c['status'] == 'Pending' and c['vehicle'] == 'car'
        for s_, t in (('Rejected', 'لم يُقبل طلبك'), ('Suspended', 'حسابك موقوف'), ('Approved', 'فعّل الاستقبال')): api('POST', f'/admin/captains/{c["id"]}/status', {'status': s_}, A); see(g, t)
        go(g, '/earnings'); see(g, 'أول توصيلة ترسم'); go(g, '/trips'); see(g, 'لا توصيلات بعد'); go(g, '/account'); btn(g, 'تسجيل الخروج'); btn(g, 'دخول', 0); see(g, 'وضع التجربة')
    st('الانضمام والرفض والإيقاف والاعتماد', join)
    def enter(): g.get_by_text('وضع التجربة').click(); g.locator('form button[type=submit]').click(); g.locator('.tabbar').wait_for()
    st('الدخول', enter)
    def shift():
        see(g, 'خارج الخدمة'); sw = g.get_by_role('switch'); sw.click(); see(g, 'تستقبل الطلبات'); sw.click(); see(g, 'خارج الخدمة'); sw.click(); see(g, 'الاستقبال مفعّل'); g.locator('.hero').click(); see(g, 'آخر 7 أيام'); go(g, '/'); g.locator('.grid2 .card').click(); go(g, '/'); g.get_by_label('الإشعارات').click(); go(g, '/')
    st('تشغيل الاستقبال وإيقافه', shift)
    def reject():
        o = place(); S(o, 'Preparing'); see(g, 'قبول الطلب'); t = g.locator('.sheet').inner_text(); assert 'برجر نُقُم' in t and 'تحصّل نقدًا' in t, t; btn(g, 'رفض'); expect(g.get_by_text('قبول الطلب')).to_have_count(0); g.wait_for_timeout(4000); assert g.get_by_text('قبول الطلب').count() == 0, 'عاد العرض المرفوض'; S(o, 'Cancelled', 'اختبار')
    st('رفض عرض لا يعيده', reject)
    def expire(): o = place(); S(o, 'Preparing'); see(g, 'قبول الطلب'); g.get_by_text('قبول الطلب').wait_for(state='detached', timeout=36000); S(o, 'Cancelled', 'اختبار')
    st('العرض ينتهي وحده بعد 30 ثانية', expire)
    def release():
        o = place(); S(o, 'Preparing'); see(g, 'قبول الطلب'); btn(g, 'قبول الطلب'); see(g, 'اذهب إلى المطعم'); btn(g, 'الاعتذار عن الطلب'); btn(g, 'تراجع'); btn(g, 'الاعتذار عن الطلب'); btn(g, 'اعتذار', exact=True); see(g, 'تستقبل الطلبات'); g.wait_for_timeout(800); assert api('GET', f'/orders/{o}', token=A)['captainId'] is None; S(o, 'Cancelled', 'اختبار')
    st('الاعتذار عن طلب بعد قبوله', release)
    def deliver():
        before = api('GET', '/captain/state', token=g.evaluate("JSON.parse(localStorage.getItem('zowada.captain.session')).accessToken"))['captain']; o = place(tip=20000); S(o, 'Preparing'); see(g, 'قبول الطلب'); btn(g, 'قبول الطلب'); see(g, 'المطعم ما زال يحضّر')
        with g.expect_popup() as pop: btn(g, 'الاتجاهات')
        pop.value.close(); btn(g, 'اتصال'); btn(g, 'محادثة العميل'); btn(g, 'أنا في الطريق إليك'); g.locator('.bub', has_text='أنا في الطريق').wait_for(); g.get_by_label('رسالة').fill('خمس دقائق'); btn(g, 'إرسال'); see(g, 'خمس دقائق'); api('POST', f'/orders/{o}/messages', {'body': 'تمام بانتظارك'}, customer()); see(g, 'تمام بانتظارك'); g.get_by_label('رجوع').click(); g.get_by_label('الدعم').click(); btn(g, 'إغلاق'); go(g, '/'); g.locator('.card.stack').first.click()
        g.allow.append('/online'); go(g, '/'); g.get_by_role('switch').click(); toast(g, 'أكمل الطلب الحالي'); g.allow.clear(); go(g, f'/order/{o}'); S(o, 'Ready'); btn(g, 'استلمت الطلب'); see(g, 'سلّم إلى'); btn(g, 'اتصال'); btn(g, 'وصلت إلى العميل'); btn(g, 'تسليم الطلب'); btn(g, 'إغلاق'); btn(g, 'تسليم الطلب'); p = g.get_by_label('رمز التسليم').last; ok = api('GET', f'/orders/{o}', token=customer())['deliveryPin']; p.fill('0000' if ok != '0000' else '1111'); g.allow.append('/advance'); btn(g, 'تأكيد التسليم'); toast(g, 'غير صحيح'); g.allow.clear(); p.fill(ok.translate(str.maketrans('0123456789', '٠١٢٣٤٥٦٧٨٩'))); btn(g, 'تأكيد التسليم'); toast(g, 'سُلّم الطلب')
        d = api('GET', f'/orders/{o}', token=A); after = api('GET', '/captain/state', token=g.evaluate("JSON.parse(localStorage.getItem('zowada.captain.session')).accessToken"))['captain']; assert after['cashInHand'] - before['cashInHand'] == d['total'] and after['balance'] - before['balance'] == d['captainFee'] + 20000, (before, after, d['total'])
    st('توصيل كامل: محادثة واتصال واتجاهات ورمز خاطئ ثم صحيح والنقد', deliver)
    def lists():
        go(g, '/earnings'); g.locator('.card.list > div').first.wait_for(); g.locator('.bars button').nth(2).click(); assert g.locator('.card.list > div').count() == 30; btn(g, 'عرض المزيد'); g.wait_for_timeout(600); assert g.locator('.card.list > div').count() == 60; 
        while g.get_by_role('button', name='عرض المزيد').count(): btn(g, 'عرض المزيد'); g.wait_for_timeout(450)
        see(g, 'هذا كل شيء'); go(g, '/trips'); g.locator('.card.list button').first.wait_for(); btn(g, 'عرض المزيد'); g.wait_for_timeout(600); assert g.locator('.card.list button').count() > 30; g.locator('.card.list button').first.click(); see(g, 'أجرة التوصيل')
    st('الأرباح والسجل مع ترقيم الصفحات حتى النهاية', lists)
    def account():
        go(g, '/account'); g.get_by_label('تغيير الصورة').click(); g.locator('.sheet input[type=file]').set_input_files(pics[1]); btn(g, 'رفع الصورة'); toast(g, 'تغيّرت صورتك'); g.wait_for_timeout(700); btn(g, 'إغلاق'); s = g.get_by_label('موقع تجريبي'); s.click(); g.wait_for_timeout(300); s.click(); g.get_by_text('المظهر الداكن').click(); assert g.evaluate("document.documentElement.dataset.theme") == 'light'; g.get_by_label('المظهر الداكن').click(); btn(g, 'اتصل بالإدارة')
        g.allow.append('/password'); btn(g, 'تغيير كلمة المرور'); fill(g, 'الحالية', 'غلط'); fill(g, 'الجديدة', 'Captain@124'); btn(g, 'حفظ'); toast(g, 'الحالية غير صحيحة'); fill(g, 'الحالية', 'Captain@123'); btn(g, 'حفظ'); toast(g, 'تغيّرت كلمة المرور'); g.allow.clear(); btn(g, 'تغيير كلمة المرور'); fill(g, 'الحالية', 'Captain@124'); fill(g, 'الجديدة', 'Captain@123'); btn(g, 'حفظ'); g.wait_for_timeout(500)
        btn(g, 'الدعم'); btn(g, 'تذكرة جديدة'); fill(g, 'عنوان المشكلة', 'عطل في الدراجة'); fill(g, 'التفاصيل', 'أحتاج إجازة اليوم'); btn(g, 'إرسال التذكرة'); see(g, 'أحتاج إجازة'); g.get_by_label('رسالة').fill('شكرًا'); btn(g, 'إرسال'); see(g, 'شكرًا'); go(g, '/support'); g.locator('.list button').first.click(); go(g, '/notifications'); g.locator('.list button').first.click(); go(g, '/account'); btn(g, 'تسجيل الخروج'); btn(g, 'تراجع'); btn(g, 'تسجيل الخروج'); btn(g, 'خروج', exact=True); see(g, 'وضع التجربة')
    st('الحساب: الصورة وكلمة المرور والموقع التجريبي والدعم والخروج', account)
    return g
if __name__ == '__main__': k = Kit(); run(k, sys.argv[1:4]); sys.exit(not k.report())
