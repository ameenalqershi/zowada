"""Draws the demo pictures (logos, covers, ads) from the 3D food icons. Run from anywhere; needs Playwright and Pillow."""
import base64, io, pathlib, random
from PIL import Image
from playwright.sync_api import sync_playwright
apps = pathlib.Path(__file__).resolve().parent.parent
out = apps.parent / 'backend/src/Zowada.Api/wwwroot/seed'; out.mkdir(parents=True, exist_ok=True)
f64 = lambda p: base64.b64encode(p.read_bytes()).decode()
font = next((apps / 'node_modules/@fontsource-variable/alexandria/files').glob('*arabic-wght-normal.woff2'))
img = lambda n: 'data:image/webp;base64,' + f64(apps / f'public/food/{n}.webp')
# key: (word, colour, light, hero, side, scattered)
S = {
 'jamra': ('جمرة', '#8E2B1F', '#E8763A', 'skewer', 'meat', ['pepper', 'tomato', 'onion', 'flatbread']), 'qidr': ('قِدر', '#B26A12', '#F2B65A', 'curry', 'chicken', ['rice', 'lemon', 'pepper', 'milk']),
 'zawya': ('الزاوية', '#C4461A', '#FF9A5A', 'burger', 'fries', ['tomato', 'cheese', 'onion', 'shake']), 'napoli': ('نابل', '#A3281E', '#F08A62', 'pizza', 'pasta', ['tomato', 'cheese', 'pepper', 'baguette']),
 'munataf': ('المنعطف', '#9A5B13', '#F0B04C', 'wrap', 'falafel', ['tomato', 'fries', 'lemon', 'onion']), 'khadra': ('خَضرا', '#4C7A2E', '#B5D977', 'salad', 'avocado', ['orange', 'tomato', 'lemon', 'strawberry']),
 'so': ('سو', '#7A2048', '#E0709A', 'noodles', 'sushi', ['egg', 'pepper', 'dumpling', 'shrimp']), 'ghaim': ('الغيم', '#A8446B', '#F5A8C4', 'cake', 'donut', ['strawberry', 'cookie', 'cupcake', 'chocolate']),
 'darb': ('الدَّرب', '#5A3A24', '#C99564', 'coffee', 'croissant', ['cookie', 'chocolate', 'milk', 'boba']), 'sayd': ('صيد', '#1D5C73', '#73C3D6', 'shrimp', 'fish', ['lemon', 'pepper', 'tomato', 'pot']),
 'hara': ('الحارة', '#B07A10', '#F7CB5C', 'egg', 'pancakes', ['bread', 'tomato', 'honey', 'tea']),
}
def food(n, x, y, s, r=0, blur=0, z=2): return f'<img src="{img(n)}" style="position:absolute;left:{x}px;top:{y}px;width:{s}px;transform:rotate({r}deg);z-index:{z};filter:{f"blur({blur}px)" if blur else ""} drop-shadow(0 {s*.09:.0f}px {s*.07:.0f}px rgba(20,4,10,.42))">'
def stage(w, h, c, l, cx, cy, items):
    return f'''<div style="position:relative;width:{w}px;height:{h}px;overflow:hidden;background:radial-gradient({w*.46:.0f}px {h*.9:.0f}px at {cx}px {cy}px,{l},{c} 78%)">
<div style="position:absolute;left:{cx-h*.52:.0f}px;top:{cy-h*.52:.0f}px;width:{h*1.04:.0f}px;height:{h*1.04:.0f}px;border-radius:50%;background:rgba(255,255,255,.13);box-shadow:inset 0 2px 0 rgba(255,255,255,.35)"></div>
<div style="position:absolute;left:{cx-h*.38:.0f}px;top:{cy-h*.38:.0f}px;width:{h*.76:.0f}px;height:{h*.76:.0f}px;border-radius:50%;background:rgba(255,255,255,.14)"></div>
<div style="position:absolute;left:-10%;right:-10%;bottom:-{h*.34:.0f}px;height:{h*.62:.0f}px;border-radius:50%;background:linear-gradient({c}00,{c}cc);"></div>{items}</div>'''
def scene(k, w, h, cx, spread):
    _, c, l, hero, side, sc = S[k]; r = random.Random(k); cy = h * .47; b = h * .62
    it = food(hero, cx - b / 2, cy - b / 2 + h * .04, b, r.choice([-6, 5, 8]), z=4)
    it += food(side, cx + spread * .34 * r.choice([-1, 1]) - h * .16, h * .52, h * .37, r.randint(-12, 12), z=5)
    spots = [(-.62, .10, .20), (.58, .06, .22), (-.86, .56, .25), (.86, .54, .24), (-.40, -.04, .13), (.34, .80, .15)]
    for i, (dx, y, s) in enumerate(spots): it += food(sc[i % 4], cx + dx * spread - h * s / 2, h * y, h * s, r.randint(-35, 35), [0, 1.5, 3][i % 3], 3 if i % 3 == 0 else 1)
    return stage(w, h, c, l, cx, cy, it)
def ad(k, w, h, text=''): return scene(k, w, h, w * .27, w * .30).replace('</div>', '</div>', 1).removesuffix('</div>') + text + '</div>'
with sync_playwright() as p:
    b = p.chromium.launch(); g = b.new_page()
    def shot(name, html, w, h, tw):
        g.set_viewport_size({'width': w, 'height': h})
        g.set_content(f'<html dir=rtl><style>@font-face{{font-family:A;src:url(data:font/woff2;base64,{f64(font)});font-weight:100 900}}*{{margin:0}}body{{font-family:A}}img{{display:block}}</style>{html}</html>'); g.evaluate('document.fonts.ready')
        im = Image.open(io.BytesIO(g.screenshot())).convert('RGB'); im.save(out / f'{name}.webp', quality=84, method=6); im.resize((tw, round(tw * h / w)), Image.LANCZOS).save(out / f'{name}_t.webp', quality=80, method=6)
    for k, (word, c, l, *_ ) in S.items():
        n = len(word.replace('َ', '').replace('ّ', '').replace('ِ', '').replace('ْ', '')); size = {2: 220, 3: 176, 4: 152}.get(n, 128 if n < 7 else 100)
        shot(f'{k}-logo', f'<div style="width:512px;height:512px;background:linear-gradient(150deg,{c},{c});position:relative;overflow:hidden;display:grid;place-items:center"><div style="position:absolute;width:470px;height:470px;border-radius:50%;left:-150px;bottom:-210px;background:{l};opacity:.9"></div><div style="position:relative;color:#fff;font-weight:800;font-size:{size}px;line-height:1.5;margin-top:-26px">{word}</div></div>', 512, 512, 160)
        shot(f'{k}-cover', scene(k, 1280, 720, 640, 620), 1280, 720, 480)
    for k in ('zawya', 'qidr', 'ghaim', 'so'): shot(f'{k}-ad', ad(k, 1280, 640), 1280, 640, 640)
    shot('napoli-ad', ad('napoli', 1280, 640, '<div style="position:absolute;z-index:9;right:84px;top:120px;color:#fff;width:560px;text-align:right"><div style="font-size:92px;font-weight:800;line-height:1.35">بيتزا الخميس</div><div style="font-size:44px;font-weight:500;margin-top:10px">الثانية بنصف السعر</div><div style="display:inline-block;margin-top:34px;background:#fff;color:#A3281E;font-size:36px;font-weight:700;border-radius:26px;padding:14px 38px">من فرن نابل</div></div>'), 1280, 640, 640)
    b.close()
