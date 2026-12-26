import asyncio, sys
from playwright.async_api import async_playwright
B='http://127.0.0.1:5080'
errs=[]
async def main():
    async with async_playwright() as p:
        br=await p.chromium.launch(args=['--no-proxy-server'])
        async def ctx(name,w=390,h=844):
            c=await br.new_context(viewport={'width':w,'height':h},device_scale_factor=2,has_touch=True,is_mobile=True,locale='ar')
            pg=await c.new_page(); pg.set_default_timeout(9000)
            pg.on('pageerror',lambda e:errs.append((name,str(e)))); 
            pg.on('console',lambda m: errs.append((name,m.text)) if m.type=='error' and 'tile' not in m.text and 'ERR_' not in m.text else None)
            await pg.route('**/tile.openstreetmap.org/**',lambda r:r.abort())
            await pg.goto(f'{B}/{name}/'); return pg
        n=[0]
        async def shot(pg,name):
            n[0]+=1; await pg.wait_for_timeout(450); await pg.screenshot(path=f'/tmp/shots/{n[0]:02d}-{name}.png')
        cu=await ctx('customer'); ca=await ctx('captain'); ad=await ctx('admin')
        async def T(pg,t,exact=False,last=False):
            l=pg.get_by_text(t,exact=exact); l=l.last if last else l.first; await l.click()
        async def btn(pg,t): await pg.get_by_role('button',name=t).first.click()
        # logins
        await shot(cu,'c-login'); await cu.locator('input').fill('0550000001'); await btn(cu,'إرسال رمز'); await cu.get_by_text('وضع التجربة').click(); await cu.get_by_text('الأكثر طلبًا').wait_for(); await shot(cu,'c-home')
        await shot(ca,'k-login'); await btn(ca,'وضع التجربة'); await ca.locator('form button[type=submit]').click(); await ca.get_by_role('switch').wait_for(); await shot(ca,'k-off')
        await shot(ad,'a-login'); await btn(ad,'تجربة المدير'); await ad.locator('form button[type=submit]').click(); await ad.get_by_text('مبيعات اليوم').wait_for(); await shot(ad,'a-home')
        await ad.locator('.page').evaluate('e=>e.scrollTo(0,760)'); await shot(ad,'a-home2')
        await ca.get_by_role('switch').click(); await ca.get_by_text('الاستقبال مفعّل').wait_for(); await shot(ca,'k-on')
        # order
        await cu.locator('.page').evaluate('e=>e.scrollTo(0,520)'); await shot(cu,'c-home2')
        await cu.goto(f'{B}/customer/#/browse'); await cu.get_by_text('برجر الزاوية').first.wait_for(); await shot(cu,'c-browse')
        await cu.locator('input[type=search]').fill('المزدوج'); await cu.get_by_text('الزاوية المزدوج').wait_for(); await shot(cu,'c-search')
        await cu.get_by_text('الزاوية المزدوج').click(); await btn(cu,'إضافة'); 

        await cu.locator('.toast').wait_for(); await cu.wait_for_timeout(300); await shot(cu,'c-rest'); await cu.locator('.card h3',has_text='بطاطس بالجبن').last.click(); await shot(cu,'c-item'); await cu.locator('.sheet .ft .btn').click()
        await cu.locator('.dockbar .btn').click(); await cu.get_by_text('الإجمالي').wait_for(); await shot(cu,'c-cart'); await cu.locator('.page').evaluate('e=>e.scrollTo(0,9999)'); await shot(cu,'c-cart2')
        await btn(cu,'تأكيد الطلب'); await cu.get_by_text('أرسلنا طلبك').wait_for(); await shot(cu,'c-track0')
        await ad.goto(f'{B}/admin/#/orders'); await ad.get_by_role('button',name='قبول وبدء').first.wait_for(); await shot(ad,'a-orders'); await ad.locator('.card button.stack').first.click(); await ad.get_by_text('مسار الطلب').wait_for(); await btn(ad,'قبول وبدء');
        await ca.get_by_text('قبول الطلب').wait_for(); await shot(ca,'k-offer'); await btn(ca,'قبول الطلب'); await ca.get_by_text('اذهب إلى المطعم').wait_for(); await shot(ca,'k-deliver')
        await btn(ad,'الطلب جاهز'); await ad.wait_for_timeout(500); await shot(ad,'a-order')
        await btn(ca,'استلمت الطلب'); await cu.get_by_text('الكابتن في الطريق إليك').wait_for(); await cu.wait_for_timeout(7000); await shot(cu,'c-track'); 
        await cu.get_by_label('محادثة').click(); await btn(cu,'أنا بانتظارك'); await cu.get_by_text('أنا بانتظارك').wait_for(); await shot(cu,'c-chat'); await cu.get_by_label('رجوع').last.click()
        await btn(ca,'وصلت إلى العميل'); await cu.get_by_text('الكابتن عند بابك').wait_for(); await cu.locator('.page').evaluate('e=>e.scrollTo(0,420)'); await shot(cu,'c-pin')
        pin=await cu.locator('.num.ltr.acc').inner_text()
        await ca.locator('.dockbar .btn').click(); await ca.get_by_label('رمز التسليم').last.fill(pin); await shot(ca,'k-pin'); await btn(ca,'تأكيد التسليم'); await ca.get_by_text('سُلّم الطلب').wait_for()
        await cu.get_by_role('button',name='قيّم طلبك').click(); await cu.get_by_label('5 من 5').first.click(); await cu.get_by_label('5 من 5').last.click(); await shot(cu,'c-rate'); await btn(cu,'إرسال التقييم'); await cu.get_by_text('وصل تقييمك').wait_for(); await shot(cu,'c-done')
        async def go(pg,app,path,name,wait=None):
            await pg.goto(f'{B}/{app}/#{path}'); await pg.wait_for_timeout(900); await shot(pg,name)
        for a in [('/orders','c-orders'),('/account','c-account'),('/wallet','c-wallet'),('/coupons','c-coupons'),('/addresses','c-addresses'),('/address/0','c-address'),('/favorites','c-fav'),('/notifications','c-notif'),('/support','c-support')]: await go(cu,'customer',*a)
        for a in [('/earnings','k-earn'),('/trips','k-trips'),('/account','k-account')]: await go(ca,'captain',*a)
        for a in [('/captains','a-captains'),('/more','a-more'),('/restaurants','a-rest'),('/restaurant/3','a-redit'),('/menu/3','a-menu'),('/customers','a-cust'),('/coupons','a-coupons'),('/banners','a-banners'),('/categories','a-cats'),('/reviews','a-reviews'),('/tickets','a-tickets'),('/ticket/1','a-ticket'),('/reports','a-reports'),('/staff','a-staff'),('/settings','a-settings'),('/broadcast','a-bc'),('/audit','a-audit')]: await go(ad,'admin',*a)
        # overflow check
        for pg,app,paths in [(cu,'customer',['/','/browse','/cart','/orders','/account','/restaurant/2']),(ca,'captain',['/','/earnings','/account']),(ad,'admin',['/','/orders','/captains','/menu/3','/settings','/reports'])]:
            for w in (340,390):
                await pg.set_viewport_size({'width':w,'height':780})
                for x in paths:
                    await pg.goto(f'{B}/{app}/#{x}'); await pg.wait_for_timeout(500)
                    o=await pg.evaluate("(()=>{const p=document.querySelector('.page');return [p.scrollWidth-p.clientWidth,[...p.querySelectorAll('*')].filter(e=>!e.closest('.hs,.map')&&(e.getBoundingClientRect().left<-1||e.getBoundingClientRect().right>innerWidth+1)).slice(0,3).map(e=>e.className+':'+e.textContent.slice(0,30))]})()")
                    if o[0]>0 or o[1]: print('OVERFLOW',app,x,w,o)
        await br.close()
    print('errors:',errs)
try: asyncio.run(main())
except Exception as e: print('STOP',e); print(errs); sys.exit(1)
