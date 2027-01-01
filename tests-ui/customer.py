import re, sys
from kit import *
def login(g, phone='777000001', name=None):
    g.locator('input').fill(phone); btn(g, 'إرسال رمز الدخول'); g.get_by_text('وضع التجربة').click()
    if name: g.get_by_label('أهلًا بك').fill(name); btn(g, 'إنشاء الحساب')
    g.locator('.tabbar').wait_for()
def run(k, pics):
    A = staff(); g = k.open('customer'); st = lambda n, f: k.step('العميل: ' + n, f, g); token = lambda: g.evaluate("JSON.parse(localStorage.getItem('zowada.customer.session')).accessToken")
    def bad_login():
        go_ = g.get_by_role('button', name='إرسال رمز الدخول')
        for v in ('', '0550000001', '77712', '757123456'): g.locator('input').fill(v); expect(go_).to_be_disabled()
        for v in ('٧٧٧٠٠٠٠٠١', '+967 777 000 001', '0777000001'): g.locator('input').fill(v); expect(go_).to_be_enabled()
        g.locator('input').fill('711223344'); btn(g, 'إرسال رمز الدخول'); g.allow.append('/otp'); dev = re.search(r'\d{4}', g.get_by_text('وضع التجربة').inner_text()).group(); g.locator('input').fill('9999' if dev != '9999' else '1111'); toast(g, 'الرمز غير صحيح')
        btn(g, 'تغيير الرقم'); btn(g, 'إرسال رمز الدخول'); toast(g, 'انتظر قليلًا'); g.wait_for_timeout(20500); btn(g, 'إرسال رمز الدخول'); g.wait_for_timeout(31000); btn(g, 'إعادة الإرسال'); g.wait_for_timeout(600); g.get_by_text('وضع التجربة').click(); g.get_by_label('أهلًا بك').fill('يحيى الاختبار'); btn(g, 'إنشاء الحساب'); g.locator('.tabbar').wait_for(); g.allow.clear()
    st('الدخول: أرقام خاطئة، رمز خاطئ، إعادة إرسال، حساب جديد', bad_login)
    def first_address():
        see(g, 'أضف عنوانك'); g.get_by_text('أضف عنوانك').click(); expect(g.get_by_role('button', name='حدد الموقع على الخريطة')).to_be_disabled(); fill(g, 'الحي والشارع', 'حي حدة، شارع إيران'); fill(g, 'أقرب معلم', 'جوار المسجد'); g.get_by_label('موقعي الحالي').click(); g.wait_for_timeout(700); btn(g, 'آخر'); fill(g, 'اسم العنوان', 'بيت الوالد'); btn(g, 'العمل', exact=True); btn(g, 'البيت', exact=True); btn(g, 'العنوان الأساسي'); btn(g, 'العنوان الأساسي'); btn(g, 'حفظ العنوان'); toast(g, 'حُفظ العنوان'); see(g, 'الأكثر طلبًا'); a = api('GET', '/addresses', token=token())[0]; assert abs(a['lat'] - 15.349) < .01 and a['isDefault'], a
    st('أول عنوان بالموقع الحالي', first_address)
    def delete_account():
        go(g, '/account'); btn(g, 'حذف الحساب'); btn(g, 'تراجع'); btn(g, 'حذف الحساب'); btn(g, 'حذف الحساب'); g.get_by_text('إرسال رمز الدخول').wait_for()
    st('حذف الحساب نهائيًا بعد التأكيد', delete_account)
    st('دخول الحساب التجريبي', lambda: login(g))
    def home():
        g.locator('header .tap').click(); btn(g, 'إغلاق'); g.locator('header .tap').click(); g.locator('.sheet .list button').nth(1).click(); see(g, 'العمل، شارع الزبيري'); g.locator('header .tap').click(); g.locator('.sheet .list button').first.click(); g.locator('header .tap').click(); btn(g, 'عنوان جديد'); see(g, 'عنوان جديد'); g.get_by_label('رجوع').click(); see(g, 'الأكثر طلبًا')
        n = g.locator('.ad').count(); assert n == 4, n
        for i in range(n): g.locator('.ad').nth(i).scroll_into_view_if_needed(); g.locator('.ad').nth(i).click(); g.wait_for_timeout(300); assert '/coupons' in g.url or '/restaurant/' in g.url, g.url; go(g, '/', 'الأكثر طلبًا')
        c = g.locator('.hs .tap.c'); assert c.count() == 11
        for i in range(11): c.nth(i).click(); g.locator('.chip.on').wait_for(); assert g.locator('.shop').count() == 1; go(g, '/', 'الأكثر طلبًا')
        g.locator('section', has_text='الأكثر طلبًا').locator('.card').first.click(); g.locator('.sheet .stage').wait_for(); g.evaluate('__back()'); go(g, '/', 'مختارات'); g.locator('.shop').first.click(); see(g, 'القائمة'); go(g, '/', 'مطاعم قريبة'); btn(g, 'عرض الكل'); see(g, 'المطاعم'); go(g, '/'); g.get_by_text('ابحث عن طبق أو مطعم').click(); expect(g.locator('input[type=search]')).to_be_focused(); go(g, '/'); g.get_by_label('الإشعارات').click(); see(g, 'الإشعارات'); g.get_by_label('رجوع').click()
        for t in ('السلة', 'طلباتي', 'حسابي', 'الرئيسية'): g.locator('.tabbar').get_by_text(t, exact=True).click(); g.wait_for_timeout(150)
    st('الرئيسية: العناوين والإعلانات والتصنيفات والأقسام والتبويبات', home)
    def browse():
        go(g, '/browse'); g.locator('.shop').first.wait_for(); assert g.locator('.shop').count() == 8; btn(g, 'عرض المزيد'); assert g.locator('.shop').count() == 11
        for i in range(12): g.locator('.hs .chip').nth(i).click(); g.wait_for_timeout(60); assert i == 0 or g.locator('.shop').count() == 1, i
        g.locator('.hs .chip').first.click()
        names = lambda: [x.split('\n')[0] for x in g.locator('.shop .in2').all_inner_texts()]; R = api('GET', '/home?' + g.evaluate("(()=>{return ''})()") , token=token())['restaurants']; ranks = {}
        for t in ('الأعلى تقييمًا', 'الأسرع', 'الأقرب', 'أقل رسومًا'): g.get_by_label('ترتيب وتصفية').click(); btn(g, t); btn(g, 'عرض المطاعم'); g.wait_for_timeout(100); ranks[t] = names()
        rate = {r['name']: r['rating'] for r in R}; v = [rate[n] for n in ranks['الأعلى تقييمًا']]; assert v == sorted(v, reverse=True), v; assert ranks['الأسرع'] != ranks['الأعلى تقييمًا']; km = [float(x) for x in re.findall(r'([\d.]+) كم', ' '.join(g.locator('.shop .in2').all_inner_texts()))]
        g.get_by_label('ترتيب وتصفية').click(); btn(g, 'الأقرب'); btn(g, 'المفتوح والمتاح'); btn(g, 'المفتوح والمتاح'); btn(g, 'إغلاق'); km = [float(x) if u == 'كم' else float(x) / 1000 for x, u in re.findall(r'([\d.]+) (كم|م)\b', ' '.join(g.locator('.shop .in2').all_inner_texts()))]; assert km == sorted(km), km
        s = g.locator('input[type=search]'); s.fill('سلته'); see(g, 'سلتة بلدي'); s.fill('قهوه'); see(g, 'بُن حراز'); s.fill('زززز'); see(g, 'لا نتائج'); s.fill('مندي'); g.locator('.list button').first.click(); g.locator('.sheet').wait_for(); g.evaluate('__back()'); go(g, '/browse'); g.get_by_label('رجوع').click()
    st('التصفح: البحث والترتيب والتصفية وعرض المزيد', browse)
    def shop():
        go(g, '/restaurant/1'); see(g, 'حَرَضة'); f = g.get_by_label('مفضلة'); was = f.get_attribute('aria-pressed'); f.click(); expect(f).to_have_attribute('aria-pressed', 'false' if was == 'true' else 'true'); f.click(); expect(f).to_have_attribute('aria-pressed', was)
        btn(g, 'التقييمات'); g.locator('.card.list').wait_for(); btn(g, 'القائمة', exact=True); g.locator('.hs .card').first.click(); g.locator('.sheet').wait_for(); g.evaluate('__back()')
        btn(g, 'جنب السفرة'); g.wait_for_timeout(900); expect(g.locator('.sticky .chip.on')).to_have_text('جنب السفرة'); btn(g, 'من الحرضة'); g.wait_for_timeout(900)
        g.locator('section .card.row:has(h3:text-is("سلتة بلدي"))').click(); add = g.locator('.sheet .ft .btn'); price = lambda: num(add.inner_text()); assert price() == 900, price(); btn(g, 'نفرين'); assert price() == 3100, price(); btn(g, 'نفر +800'); assert price() == 1700; btn(g, 'حار'); btn(g, 'بدون', exact=True); g.get_by_label('زيادة').last.click(); assert price() == 3400; g.get_by_label('إنقاص').last.click(); g.get_by_label('زيادة').last.click(); g.get_by_label('ملاحظة').fill('بدون بصل'); add.click(); toast(g, 'أُضيف إلى السلة'); see(g, 'عرض السلة (2)')
        g.locator('section .card.row:has(h3:text-is("خبز ملوج"))').click(); g.locator('.sheet .ft .btn').click(); see(g, 'عرض السلة (3)'); go(g, '/restaurant/5'); g.locator('section .card.row:has(h3:text-is("برجر لحم كلاسيك"))').click()
        for t in ('جبن', 'بسباس', 'ثومية', 'بطاطس داخلها'): btn(g, t)
        assert price() == 2000, price(); btn(g, 'بسباس'); assert price() == 1950; add.click(); see(g, 'بدء سلة جديدة؟'); btn(g, 'تراجع'); g.evaluate('__back()'); btn(g, 'رجوع')
    st('صفحة المطعم: المفضلة والأقسام والخيارات والكميات والأسعار', shop)
    def cart():
        go(g, '/cart'); see(g, 'الإجمالي'); T = lambda: num(g.locator('.row.between.b').last.inner_text()); g.wait_for_timeout(500); base = T(); assert base == 3400 + 200 + num(g.locator('.row.between', has_text='التوصيل').last.inner_text()), base
        g.get_by_label('زيادة').nth(1).click(); g.wait_for_timeout(500); assert T() == base + 200, T(); g.get_by_label('إنقاص').nth(1).click(); g.get_by_label('إنقاص').nth(1).click(); g.wait_for_timeout(500); assert T() == base - 200
        for t, v in (('100', 100), ('200', 200), ('500', 500), ('بدون', 0)): g.locator('.seg button', has_text=t).last.click(); g.wait_for_timeout(450); assert T() == base - 200 + v, (t, T())
        c = g.get_by_label('رمز الكوبون'); c.fill('xyz'); btn(g, 'تطبيق'); see(g, 'لا يوجد كوبون'); c.fill('ghada500'); btn(g, 'تطبيق'); see(g, 'وفّرت'); g.wait_for_timeout(300); assert T() == base - 700, T(); c.fill('tawseel'); btn(g, 'تطبيق'); see(g, 'يعمل الكوبون للطلبات من 4,000'); c.fill(''); btn(g, 'تطبيق'); g.wait_for_timeout(300); btn(g, 'الكوبونات المتاحة'); btn(g, 'AHLAN'); see(g, 'وفّرت'); g.wait_for_timeout(400); assert T() == base - 200 - 850, T()
        g.locator('.card.row', has_text='البيت').click(); g.locator('.sheet .list button').nth(1).click(); g.wait_for_timeout(500); g.locator('.card.row', has_text='العمل').click(); g.locator('.sheet .list button').first.click(); btn(g, 'المحفظة'); btn(g, 'نقدًا عند الاستلام'); g.get_by_label('ملاحظة للطلب').fill('اتصل قبل الوصول'); btn(g, 'إضافة أصناف'); see(g, 'من الحرضة'); btn(g, 'عرض السلة'); g.wait_for_timeout(500)
        btn(g, 'المحفظة'); g.wait_for_timeout(300); bal = api('GET', '/wallet', token=token())['balance']; btn(g, 'تأكيد الطلب'); see(g, 'أرسلنا طلبك'); o = api('GET', '/orders/' + g.url.split('/')[-1], token=token()); assert bal - api('GET', '/wallet', token=token())['balance'] == o['total'] and o['payment'] == 'Wallet' and o['couponCode'] == 'AHLAN', o; go(g, '/cart'); see(g, 'سلتك تنتظر'); btn(g, 'تصفح المطاعم'); k.wallet_order = o['id']; k.bal = bal
    st('السلة: الكميات والإكرامية والكوبونات والدفع بالمحفظة', cart)
    def track():
        go(g, f'/order/{k.wallet_order}'); see(g, 'أرسلنا طلبك'); g.get_by_label('مساعدة').click(); see(g, 'تذكرة جديدة'); assert str(10000 + k.wallet_order) in g.get_by_label('عنوان المشكلة').input_value(); btn(g, 'إغلاق'); go(g, f'/order/{k.wallet_order}'); btn(g, 'إلغاء الطلب'); btn(g, 'تراجع'); btn(g, 'إلغاء الطلب'); btn(g, 'إلغاء الطلب'); see(g, 'أُلغي هذا الطلب'); assert api('GET', '/wallet', token=token())['balance'] == k.bal; btn(g, 'إعادة الطلب'); g.wait_for_timeout(800); assert '/cart' in g.url; see(g, 'سلتة بلدي'); g.wait_for_timeout(400); assert 'نفر' in g.locator('.card.flush').first.inner_text()
        g.get_by_label('إنقاص').first.click(); g.get_by_label('إنقاص').first.click(); see(g, 'سلتك تنتظر'); go(g, '/orders'); g.locator('.card.stack').first.wait_for(); n = g.locator('.card.stack').count(); assert n == 30, n; btn(g, 'عرض المزيد'); g.wait_for_timeout(700); assert g.locator('.card.stack').count() > 30; btn(g, 'الجارية'); see(g, 'لا طلبات جارية'); btn(g, 'تصفح المطاعم'); g.wait_for_timeout(300); go(g, '/orders'); g.locator('.card.stack button').first.click(); see(g, 'التوصيل إلى'); go(g, '/orders'); btn(g, 'إعادة الطلب', 1); g.wait_for_timeout(900)
        if g.locator('.sheet').count(): btn(g, 'استبدال')
        g.evaluate("localStorage.removeItem('zowada.customer.cart')")
        go(g, '/orders'); r = g.get_by_role('button', name='تقييم الطلب').first; r.click(); btn(g, 'قيّم طلبك'); expect(g.get_by_role('button', name='إرسال التقييم')).to_be_disabled()
        for i in (1, 3, 4): g.get_by_label(f'{i} من 5').first.click()
        g.get_by_label('5 من 5').last.click(); g.get_by_label('تعليق').fill('ممتاز'); btn(g, 'إرسال التقييم'); toast(g, 'وصل تقييمك')
    st('الطلبات: الإلغاء والاسترجاع وإعادة الطلب والتقييم وترقيم الصفحات', track)
    def wallet():
        go(g, '/account'); g.locator('.hero').click(); see(g, 'رصيدك'); btn(g, 'الحوالات'); btn(g, 'الحركات'); btn(g, 'شحن المحفظة'); see(g, 'حوّلت عبر'); assert g.locator('.chip', has_text='فلوسك').count() == 0
        for n in ('جيب', 'ون كاش', 'جوالي', 'الكريمي'): btn(g, n); g.wait_for_timeout(50)
        g.get_by_label('نسخ رقم الحساب').click(); toast(g, 'نُسخ رقم الحساب'); send = g.locator('.btn.full').last; fill(g, 'المبلغ', '50'); fill(g, 'رقم الحوالة', 'KR-88123'); expect(send).to_be_disabled()
        for v in ('5,000', '20,000', '10,000'): btn(g, v, exact=True)
        g.locator('input[type=file]').set_input_files(pics[0]); g.locator('.photo > img').wait_for(); g.get_by_label('إزالة الصورة').click(); btn(g, 'رفع صورة'); g.locator('input[type=file]').set_input_files(pics[1]); g.locator('.photo > img').wait_for(); g.wait_for_timeout(700); btn(g, 'إرسال للمراجعة'); toast(g, 'أرسلنا حوالتك'); btn(g, 'الحوالات'); see(g, 'قيد المراجعة'); g.allow.append('/wallet/topups'); btn(g, 'شحن المحفظة'); btn(g, 'الكريمي'); btn(g, '5,000', exact=True); fill(g, 'رقم الحوالة', 'kr-88123'); btn(g, 'إرسال للمراجعة'); toast(g, 'مسجّل من قبل'); g.allow.clear()
    st('المحفظة: الشحن بحوالة مع إيصال ومنع التكرار', wallet)
    def account():
        go(g, '/account'); g.get_by_label('تعديل الحساب').click(); fill(g, 'الاسم', 'سلوى الحميري'); btn(g, 'حفظ'); toast(g, 'حُفظ الاسم'); g.get_by_label('تعديل الحساب').click(); g.locator('.sheet input[type=file]').set_input_files(pics[0]); g.get_by_label('تكبير', exact=True).click(); g.get_by_label('تصغير').click(); g.get_by_label('تدوير').click(); g.get_by_label('تكبير الصورة').fill('2'); btn(g, 'رفع الصورة'); toast(g, 'تغيّرت صورتك'); g.wait_for_timeout(800); btn(g, 'قص'); btn(g, 'إغلاق'); btn(g, 'إزالة'); toast(g, 'أُزيلت الصورة'); btn(g, 'رفع صورة'); btn(g, 'إغلاق')
        btn(g, 'عناويني'); btn(g, 'عنوان جديد'); g.locator('.map .leaflet-container').drag_to(g.locator('.map .leaflet-container'), source_position={'x': 200, 'y': 150}, target_position={'x': 120, 'y': 90}); g.wait_for_timeout(500); btn(g, 'آخر'); fill(g, 'اسم العنوان', 'المزرعة'); fill(g, 'الحي والشارع', 'بيت بوس'); btn(g, 'حفظ العنوان'); toast(g, 'حُفظ العنوان'); see(g, 'المزرعة'); g.locator('.list .grow', has_text='المزرعة').click(); fill(g, 'الحي والشارع', 'بيت بوس، الطريق العام'); btn(g, 'حفظ العنوان'); see(g, 'الطريق العام'); d = g.locator('.list > div', has_text='المزرعة').get_by_label('حذف العنوان'); d.click(); btn(g, 'تراجع'); d.click(); btn(g, 'حذف', exact=True); expect(g.get_by_text('المزرعة')).to_have_count(0)
        go(g, '/account'); btn(g, 'المطاعم المفضلة'); g.locator('.shop').first.click(); go(g, '/account'); btn(g, 'الكوبونات'); see(g, 'خصم 25%'); go(g, '/account'); btn(g, 'اتصل بنا'); btn(g, 'الدعم'); btn(g, 'تذكرة جديدة'); fill(g, 'عنوان المشكلة', 'استفسار عن التوصيل'); fill(g, 'التفاصيل', 'هل توصلون إلى بيت بوس؟'); btn(g, 'إرسال التذكرة'); see(g, 'هل توصلون'); g.get_by_label('رسالة').fill('بانتظار ردكم'); btn(g, 'إرسال'); see(g, 'بانتظار ردكم'); g.get_by_label('رجوع').click(); go(g, '/support'); g.locator('.list button').first.click()
        go(g, '/account'); g.get_by_text('المظهر الداكن').click(); assert g.evaluate("document.documentElement.dataset.theme") == 'dark'; g.locator('.sw').click(); assert g.evaluate("document.documentElement.dataset.theme") == 'light'
        go(g, '/notifications'); g.locator('.list button').first.wait_for(); g.locator('.list button').first.click(); go(g, '/account'); btn(g, 'تسجيل الخروج'); see(g, 'إرسال رمز الدخول')
    st('الحساب: الاسم والصورة والعناوين والمفضلة والدعم والمظهر والخروج', account)
    return g
if __name__ == '__main__': k = Kit(); run(k, sys.argv[1:4]); sys.exit(not k.report())
