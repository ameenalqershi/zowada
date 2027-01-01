"""Small kit for driving the three apps like a person would, and for keeping a list of every control seen and used."""
import json, re, time, urllib.error, urllib.request
from playwright.sync_api import sync_playwright, expect
B = 'http://127.0.0.1:5080'
WATCH = r"""
(() => {
 if (window.__kit) return; window.__kit = 1
 const screen = () => { const h = (location.hash.replace(/^#/, '') || '/').split('?')[0].replace(/\d+/g, ':id'); const s = [...document.querySelectorAll('.sheet')].pop(); return s ? h + ' > ' + (s.getAttribute('aria-label') || 'ورقة').replace(/[\d,.]+/g, '#').slice(0, 24) : h }
 const clean = t => (t || '').replace(/[\d٠-٩,.:%]+/g, '#').replace(/\s+/g, ' ').trim().slice(0, 34)
 const name = e => {
  const f = e.closest('label.field'); const a = e.getAttribute('aria-label')
  if (e.matches('input,textarea,select')) return (e.type === 'file' ? 'ملف' : 'حقل') + ': ' + clean(f?.querySelector('span')?.textContent || a || e.placeholder || e.type)
  if (e.closest('.stars')) return 'نجوم'; if (/^[a-z]+$/.test(a || '')) return '[أيقونة طعام]'; if (/، (قبل|أمس|اليوم|الآن|\d+ )/.test(e.textContent) && e.matches('.mut,.sm')) return '[صف]'; if (e.closest('.bars')) return 'عمود الرسم'; if (e.closest('.lib') && !e.matches('.ib') && !e.matches('.drop')) return 'صورة من المكتبة'
  const list = e.parentElement?.matches('.list') || e.parentElement?.matches('.cols') || e.parentElement?.parentElement?.matches('.list')
  if (e.querySelector('.food, .ava, .logo, .cv, .pic') && !e.matches('.well') && !e.matches('.ad')) return '[بطاقة أو صف]'
  if (e.matches('.ad')) return '[إعلان]'; if (a) return clean(a.replace(/^(توفر|بيانات|لون) .*/, '$1 …'))
  if (list && !e.querySelector('svg')) return '[صف]'
  return clean(e.querySelector('.b')?.textContent || e.textContent) || e.className }
 const sel = 'button,input,textarea,select'
 const scan = () => { const s = screen(); const top = [...document.querySelectorAll('.sheet')].pop(); const out = []; for (const e of (top || document).querySelectorAll(sel)) { if (e.hidden && e.type !== 'file') continue; if (e.closest('.toast')) continue; out.push(name(e)) } window.__seen?.(s, [...new Set(out)]) }
 let t; new MutationObserver(() => { clearTimeout(t); t = setTimeout(scan, 120) }).observe(document, { childList: true, subtree: true })
 const hit = ev => { const e = ev.target.closest?.(sel); if (e) { const n = name(e); window.__seen?.(screen(), [n]); window.__hit?.(screen(), n) } }
 for (const k of ['click', 'input', 'change']) addEventListener(k, hit, true)
})()
"""
class Kit:
    def __init__(s, shots='/tmp/shots'):
        s.p = sync_playwright().start(); s.b = s.p.chromium.launch(args=['--no-proxy-server']); s.seen = {}; s.hits = {}; s.res = []; s.errs = []; s.shots = shots; s.n = 0
    def open(s, app, w=390, h=844, geo=(15.3490, 44.2050)):
        c = s.b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=2, has_touch=True, is_mobile=w < 700, geolocation={'latitude': geo[0], 'longitude': geo[1]}, permissions=['geolocation', 'clipboard-read', 'clipboard-write'])
        g = c.new_page(); g.app = app; g.set_default_timeout(8000); S = s.seen.setdefault(app, {}); H = s.hits.setdefault(app, {})
        g.expose_function('__seen', lambda a, l: S.setdefault(a, set()).update(l)); g.expose_function('__hit', lambda a, n: H.setdefault(a, set()).add(n)); g.add_init_script(WATCH)
        g.on('pageerror', lambda e: s.errs.append(f'{app}: {e}')); g.allow = []
        g.on('response', lambda r: s.errs.append(f'{app}: {r.status} {r.request.method} {r.url.replace(B, "")}') if r.status >= 400 and '/api/' in r.url and not any(a in r.url for a in g.allow) else None)
        c.route('**/tile.openstreetmap.org/**', lambda r: r.abort()); c.route('https://www.google.com/**', lambda r: r.fulfill(body='map'))
        g.goto(f'{B}/{app}/'); return g
    def step(s, name, f, g=None):
        t = time.time()
        try: f(); s.res.append((name, True, '')); print(f'  ok    {name}', flush=True)
        except Exception as e:
            m = str(e).split('\n'); m = (m[0] + ' ' + ' '.join(x.strip() for x in m[1:] if 'waiting for' in x or 'Actual' in x or 'Received' in x))[:260]; s.res.append((name, False, m)); print(f'  FAIL  {name}: {m}', flush=True)
            if g:
                s.n += 1; g.screenshot(path=f'{s.shots}/fail{s.n:02d}.png'); print(f'        fail{s.n:02d}.png  {g.url}')
                for _ in range(4):
                    if g.locator('.sheet').count(): g.evaluate('window.__back()'); g.wait_for_timeout(150)
    def report(s):
        bad = 0
        for app, S in s.seen.items():
            H = s.hits[app]; miss = {k: sorted(v - H.get(k, set())) for k, v in S.items()}; tot = sum(len(v) for v in S.values()); m = sum(len(v) for v in miss.values()); print(f'\n{app}: {tot} عنصر تحكم في {len(S)} شاشة، استُخدم {tot - m}'); bad += m
            for k, v in sorted(miss.items()):
                if v: print('   ', k, '|', ' ، '.join(v))
        print('\nأخطاء غير متوقعة:', len(s.errs)); [print('   ', e) for e in s.errs]
        print(f'\n{sum(r[1] for r in s.res)} نجح، {sum(not r[1] for r in s.res)} فشل'); return all(r[1] for r in s.res) and not s.errs
def api(m, path, body=None, token=None):
    r = urllib.request.Request(B + '/api' + path, method=m, data=None if body is None else json.dumps(body).encode(), headers={'Content-Type': 'application/json', **({'Authorization': 'Bearer ' + token} if token else {})})
    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(r) as x: t = x.read(); return json.loads(t) if t else None
def staff(phone='770000000', pw='Admin@123', realm='staff'): return api('POST', '/auth/login', {'phone': phone, 'password': pw, 'realm': realm})['accessToken']
def go(g, path, wait=None):
    g.evaluate('p=>{location.hash="#"+p}', path); g.wait_for_timeout(250)
    if wait: g.get_by_text(wait).first.wait_for()
def btn(g, name, i=-1, exact=False):
    l = g.get_by_role('button', name=name, exact=exact).or_(g.get_by_role('tab', name=name, exact=exact)); l = l.nth(i) if i >= 0 else l.last; l.click(); return l
def see(g, text): g.get_by_text(text).first.wait_for()
def toast(g, text): g.locator('.toast', has_text=text).wait_for()
def fill(g, label, v, exact=False): l = g.get_by_label(label, exact=exact).last; l.fill(v); return l
def num(t): return float(re.sub(r'[^\d.-]', '', t) or 0)
_cust = {}
def customer(phone='777000001'):
    if phone not in _cust:
        o = api('POST', '/auth/otp', {'phone': phone}); _cust[phone] = api('POST', '/auth/otp/verify', {'phone': phone, 'code': o['devCode'], 'name': 'عميل الاختبار'})['accessToken']
    return _cust[phone]
def place(rid=5, qty=1, pay='Cash', phone='777000001', tip=0, coupon=None, idx=2):
    t = customer(phone); a = api('GET', '/addresses', token=t)
    if not a: a = [api('POST', '/addresses', {'label': 'البيت', 'line': 'حي حدة', 'details': '', 'lat': 15.349, 'lng': 44.205, 'isDefault': True}, t)]
    m = [i for i in api('GET', f'/restaurants/{rid}')['items'] if i['isAvailable']][idx]; ids = [g['choices'][0]['id'] for g in m['options'] if g['min']]
    return api('POST', '/orders', {'restaurantId': rid, 'lines': [{'itemId': m['id'], 'qty': qty, 'optionIds': ids, 'notes': ''}], 'addressId': a[0]['id'], 'couponCode': coupon, 'tip': tip, 'payment': pay, 'notes': '', 'requestId': str(time.time_ns())}, t)['id']
def mop(k, g, screens):
    """Uses what the scripted passes did not: back arrows, tabs, and the close button of every sheet."""
    for path, opener in screens:
        go(g, path); g.wait_for_timeout(350)
        if opener: opener(); g.wait_for_timeout(200); btn(g, 'إغلاق'); g.wait_for_timeout(100)
        elif g.locator('.top button[aria-label=رجوع], .over button[aria-label=رجوع]').count(): g.get_by_label('رجوع').first.click(); g.wait_for_timeout(150)
        else:
            tabs = g.locator('.tabbar button')
            for i in range(tabs.count()): go(g, path); tabs.nth(i).click(); g.wait_for_timeout(120)
