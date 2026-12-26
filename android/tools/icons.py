"""Draws the launcher and status-bar icons of the three apps from one vector mark (needs Playwright)."""
import pathlib
from playwright.sync_api import sync_playwright
root = pathlib.Path(__file__).resolve().parent.parent / 'app/src'
POUCH = 'M24 17c10 0 17 6 17 14.5S34 45 24 45 7 40 7 31.5 14 17 24 17z'
EARS = 'M22.5 16C15 17.5 8 13 6 4c9-1 15.5 4 16.5 12zM25.5 16C33 17.5 40 13 42 4c-9-1-15.5 4-16.5 12z'
C = {'customer': ('#A3123A', '#C22C54', '#FFF4EC', '#FFD9C2', '#F0A43A'), 'captain': ('#0E3A44', '#14606C', '#FFB84D', '#FFD28A', '#FFF6E6'), 'admin': ('#3A2348', '#5A3A6E', '#BCD892', '#DCEFC0', '#FFF9E8')}
def mark(p, e, k, s, size): return f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}"><g transform="translate({size/2} {size/2}) scale({size*s/48}) translate(-24 -24.5)"><path fill="{p}" d="{POUCH}"/><path fill="{e}" d="{EARS}"/><circle cx="24" cy="16.5" r="4.200" fill="{k}"/></g></svg>'
with sync_playwright() as pw:
    b = pw.chromium.launch(); g = b.new_page()
    def shot(html, size, out):
        out.parent.mkdir(parents=True, exist_ok=True); g.set_viewport_size({'width': size, 'height': size}); g.set_content(f'<style>*{{margin:0}}svg{{display:block}}</style>{html}'); g.screenshot(path=str(out), omit_background=True)
    for app, (bg, bg2, p, e, k) in C.items():
        shot(mark(p, e, k, .46, 432), 432, root / app / 'res/mipmap-xxxhdpi/ic_foreground.png')
        for d, z in (('mdpi', 48), ('hdpi', 72), ('xhdpi', 96), ('xxhdpi', 144), ('xxxhdpi', 192)):
            shot(f'<div style="width:{z}px;height:{z}px;border-radius:24%;background:linear-gradient(150deg,{bg2},{bg})">{mark(p, e, k, .66, z)}</div>', z, root / app / f'res/mipmap-{d}/ic_launcher.png')
        shot(f'<div style="width:512px;height:512px;background:linear-gradient(150deg,{bg2},{bg})">{mark(p, e, k, .6, 512)}</div>', 512, root.parent.parent / f'store/{app}-512.png')
    shot(mark('#fff', '#fff', '#fff', .96, 96), 96, root / 'main/res/drawable-xxxhdpi/ic_stat.png')
    b.close()
