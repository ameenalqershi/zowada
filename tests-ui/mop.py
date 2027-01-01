"""The leftovers: every tab from every main screen, every back arrow, and the close or cancel button of every sheet."""
from kit import *
def x(g, *names):
    for n in names: btn(g, n); g.wait_for_timeout(180)
def customer_(k, g, pics):
    def f():
        mop(k, g, [(p, None) for p in ('/', '/cart', '/orders', '/account', '/coupons', '/wallet', '/topup', '/addresses', '/address/0', '/favorites', '/notifications', '/support', '/browse', '/restaurant/2')]); go(g, '/account'); x(g, 'حذف الحساب', 'إغلاق'); g.get_by_label('تعديل الحساب').click(); x(g, 'إغلاق')
        go(g, '/addresses'); g.get_by_label('حذف العنوان').first.click(); x(g, 'إغلاق')
        for c in ('GHADA500', 'TAWSEEL'): go(g, '/coupons'); x(g, c)
        for r in range(1, 12):
            go(g, f'/restaurant/{r}'); g.locator('section .card.row').first.wait_for(); c = g.locator('.sticky .chip')
            for i in range(c.count()): c.nth(i).click(); g.wait_for_timeout(350)
            n = g.locator('section .card.row').count()
            for i in range(n): d = g.locator('section .card.row').nth(i); d.click(); g.locator('.sheet').wait_for(); opts = g.locator('.sheet .chip'); [opts.nth(j).click() for j in range(opts.count())]; expect(g.locator('.sheet .ft .btn')).to_be_enabled(); g.evaluate('__back()'); g.locator('.sheet').wait_for(state='detached')
        g.locator('section .card.row').first.click(); g.locator('.sheet .ft .btn').click(); g.wait_for_timeout(300)
        go(g, '/cart'); g.locator('.card.row', has_text='البيت').first.click(); x(g, 'إغلاق'); g.locator('.card.row', has_text='البيت').first.click(); x(g, 'عنوان جديد'); go(g, '/cart'); btn(g, 'تأكيد الطلب') if g.get_by_role('button', name='تأكيد الطلب').is_enabled() else None; g.wait_for_timeout(600)
        o = place(); go(g, f'/order/{o}'); x(g, 'إلغاء الطلب', 'إغلاق'); api('POST', f'/orders/{o}/cancel', {'reason': ''}, customer())
        go(g, '/orders'); x(g, 'الجارية', 'كل الطلبات'); g.get_by_role('button', name='تقييم الطلب').first.click(); x(g, 'قيّم طلبك', 'إغلاق')
    k.step('العميل: كل طبق في كل مطعم بكل خياراته، والرجوع والإغلاق والتبويبات', f, g)
def captain_(k, g, pics):
    def f():
        mop(k, g, [(p, None) for p in ('/', '/earnings', '/trips', '/account', '/notifications', '/support')]); go(g, '/account'); g.get_by_label('تغيير الصورة').click(); g.locator('.sheet input[type=file]').set_input_files(pics[0])
        for n in ('تكبير', 'تصغير', 'تدوير'): g.get_by_label(n, exact=True).click()
        g.get_by_label('تكبير الصورة').fill('1.7'); x(g, 'إغلاق', 'إغلاق', 'تغيير كلمة المرور', 'إغلاق')
    k.step('الكابتن: الرجوع والإغلاق والتبويبات', f, g)
def admin_(k, g, pics):
    def f():
        mop(k, g, [(p, None) for p in ('/', '/orders', '/captains', '/more', '/notifications', '/audit', '/broadcast', '/restaurants', '/restaurant/5', '/menu/5', '/ticket/1', '/order/1')]); icon = lambda: (g.get_by_label('اختيار أيقونة').last.click(), x(g, 'إغلاق'))
        go(g, '/restaurants'); x(g, 'القائمة'); go(g, '/restaurant/5'); g.get_by_role('button', name='قص').first.click()
        for n in ('تكبير', 'تصغير', 'تدوير'): g.get_by_label(n, exact=True).click()
        g.get_by_label('تكبير الصورة').fill('2'); x(g, 'إغلاق'); icon(); btn(g, 'المكتبة', 0)
        for c in ('وجبات', 'إعلانات', 'أغلفة', 'شعارات', 'الكل'): g.locator('.sheet').get_by_text(c, exact=True).click(); g.wait_for_timeout(200)
        x(g, 'إغلاق'); btn(g, 'تغيير', 0); g.get_by_label('إزالة الصورة').first.click(); g.wait_for_timeout(200); btn(g, 'إضافة صورة')
        go(g, '/menu/5'); btn(g, 'قسم', exact=True); x(g, 'إغلاق'); g.get_by_label('تعديل القسم').first.click(); x(g, 'إغلاق'); g.get_by_label('مكتبة الصور').click()
        for c in ('وجبات', 'إعلانات', 'أغلفة', 'شعارات', 'الكل'): g.locator('.sheet').get_by_text(c, exact=True).click(); g.wait_for_timeout(200)
        x(g, 'إغلاق'); g.locator('.list button', has_text='كلاسيك').click(); g.locator('.sheet select').select_option(index=1); g.locator('.sheet select').select_option(index=0); icon(); g.locator('.sheet .shot.drop').click()
        for l, v in (('اسم الصنف', 'برجر لحم كلاسيك'), ('الوصف', 'قطعة لحم وخس وطماطم'), ('السعرات', '640'), ('قبل الخصم', '')): fill(g, l, v, True)
        fill(g, 'السعر', '1500', True)
        for n in ('متوفر', 'رائج'): s = g.locator('.sheet').get_by_label(n, exact=True); s.click(); s.click()
        btn(g, 'مجموعة', exact=True); fill(g, 'اسم المجموعة', 'الخبز'); btn(g, 'واحد مطلوب'); btn(g, 'واحد اختياري'); btn(g, 'عدة خيارات'); g.get_by_label('اسم الخيار').last.fill('بُر'); g.get_by_label('زيادة السعر').last.fill('100'); btn(g, 'خيار', exact=True); g.get_by_label('حذف الخيار').last.click(); g.get_by_label('حذف المجموعة').last.click(); btn(g, 'حفظ الصنف'); toast(g, 'حُفظ الصنف')
        go(g, '/coupons'); g.locator('.cols > .card', has_text='GHADA').click()
        for l, v in (('الرمز', 'GHADA500'), ('الوصف للعميل', 'خصم 500 ريال على الغداء'), ('المبلغ', '500'), ('الحد الأدنى للطلب', '3000'), ('إجمالي الاستخدام', '500'), ('لكل عميل', '2'), ('ينتهي في', '2027-06-01')): fill(g, l, v)
        s = g.locator('.sheet').get_by_label('فعّال'); s.click(); s.click(); btn(g, 'حفظ الكوبون'); toast(g, 'حُفظ الكوبون'); assert [c for c in api('GET', '/admin/coupons', token=staff()) if c['code'] == 'GHADA500'][0]['value'] == 50000; g.locator('.cols > .card', has_text='AHLAN').click(); btn(g, 'توصيل مجاني'); btn(g, 'مبلغ', exact=True); btn(g, 'نسبة', exact=True); fill(g, 'النسبة', '25'); fill(g, 'أقصى خصم', '1500'); x(g, 'إغلاق'); g.get_by_label('كوبون جديد').click(); x(g, 'إغلاق')
        go(g, '/categories'); g.locator('.grid3 .card').first.click(); icon(); fill(g, 'الاسم', 'شعبي'); fill(g, 'الترتيب', '1'); s = g.locator('.sheet').get_by_label('ظاهر'); s.click(); s.click(); btn(g, 'حفظ التصنيف'); g.wait_for_timeout(300); g.get_by_label('تصنيف جديد').click(); x(g, 'إغلاق')
        go(g, '/banners'); g.locator('.ad').first.wait_for(); g.locator('.card.stack', has_text='غداك').locator('.ad').click(); fill(g, 'العنوان', 'غداك من تحت الأرض'); fill(g, 'النص', 'مندي وحنيذ من موقد سبأ'); fill(g, 'الترتيب', '2'); fill(g, 'رمز كوبون', ''); fill(g, 'يبدأ', ''); fill(g, 'ينتهي', ''); g.locator('.sheet select').select_option(label='موقد سبأ'); g.get_by_label('لون #B26A12').last.click(); btn(g, 'لون وأيقونة'); icon(); btn(g, 'تصميم جاهز'); btn(g, 'صورة ونص'); btn(g, 'قص'); g.wait_for_timeout(500)
        for n in ('تكبير', 'تصغير', 'تدوير'): g.get_by_label(n, exact=True).click()
        g.get_by_label('تكبير الصورة').fill('1.5'); x(g, 'إغلاق', 'تغيير', 'المكتبة'); g.locator('.sheet').last.locator('.shot button').first.click(); btn(g, 'حفظ الإعلان'); toast(g, 'حُفظ الإعلان'); g.locator('.ad').first.click(); g.locator('.sheet .ft .btn').last.click(); x(g, 'تراجع'); g.locator('.sheet .ft .btn').last.click(); x(g, 'إغلاق', 'إغلاق'); g.get_by_label('إعلان جديد').click(); btn(g, 'رفع صورة'); btn(g, 'المكتبة'); x(g, 'إغلاق', 'إغلاق')
        go(g, '/customers'); g.locator('input[type=search]').fill('7770001'); g.wait_for_timeout(700); g.locator('.list button').first.click(); x(g, 'إيقاف الحساب', 'إغلاق', 'إغلاق'); go(g, '/captains'); g.locator('.cols > .card', has_text='صادق').click(); btn(g, 'إغلاق'); go(g, '/broadcast'); fill(g, 'العنوان', 'تجربة'); fill(g, 'النص', 'تجربة'); x(g, 'إرسال الإشعار', 'إغلاق'); go(g, '/staff'); g.locator('.list button', has_text='موظف الاختبار').click(); fill(g, 'الاسم', 'موظف الاختبار'); fill(g, 'الجوال', '710101010'); fill(g, 'كلمة المرور', 'Staff@2028'); btn(g, 'مدير', exact=True); btn(g, 'مدير مطعم'); btn(g, 'دعم', exact=True); btn(g, 'حفظ الموظف'); toast(g, 'حُفظ الموظف'); g.get_by_label('موظف جديد').click(); x(g, 'إغلاق')
        go(g, '/media'); d = g.get_by_label('حذف الصورة').first; d.click(); x(g, 'إغلاق'); o = place(); go(g, f'/order/{o}'); btn(g, 'إلغاء الطلب'); x(g, 'تراجع'); btn(g, 'إلغاء الطلب'); x(g, 'إغلاق'); btn(g, 'قبول وبدء التحضير'); g.wait_for_timeout(500); btn(g, 'الطلب جاهز'); g.wait_for_timeout(500); api('POST', f'/admin/orders/{o}/status', {'to': 'Cancelled', 'reason': 'اختبار'}, staff()); go(g, '/settings'); fill(g, 'رابط بلاطات', 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'); go(g, '/more'); x(g, 'تغيير كلمة المرور', 'إغلاق')
    k.step('الإدارة: تعديل الموجود، والرجوع والإغلاق والتراجع والتبويبات', f, g)
