import { ComponentChildren, render, Fragment } from 'preact'
import { useEffect, useRef, useState } from 'preact/hooks'
import { createPortal } from 'preact/compat'
import { signal } from '@preact/signals'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { ArrowRight, Bell, Check, ChevronLeft, CircleAlert, ChefHat, House, Info, LifeBuoy, LocateFixed, Minus, Moon, PackageCheck, Plus, Send, Star, Sun, Trash2, Wifi, X, Bike, Store } from 'lucide-preact'
import icons from './food.json'
import { amount, ago, ApiError, back, config, connectServer, date, discover, get, go, haptic, live, loadConfig, loadUnread, locate, match, me, media, native, on, online, overlays, post, route, server, session, setSession, setTheme, Status, stopLive, theme, thumb, time, toast, toasts, unread, useBusy, useData, usePages } from './core'
import './theme.css'

type Kids = { children?: ComponentChildren }

// ---------- basics ----------
export const Logo = ({ size = 48 }: { size?: number }) => <img src="./logo.svg" width={size} height={size} alt="" />
export const Money = ({ v, plus }: { v: number; plus?: boolean }) => <span class="num"><span class="ltr">{plus && v > 0 ? '+' : ''}{amount(v)}</span><small>{config.value.currency}</small></span>
export function Food({ icon, img, size = 64, well }: { icon: string; img?: string | null; size?: number; well?: string | boolean }) {
  const [bad, setBad] = useState(0); useEffect(() => setBad(0), [img]); const ok = img && bad < 2; const photo = bad ? media(img) : thumb(img)
  const pic = <span class={'food' + (ok ? ' ph' : '')} style={{ width: size, height: size }}><img src={ok ? photo : `./food/${icons.includes(icon) ? icon : 'plate'}.webp`} onError={() => ok && setBad(bad + 1)} alt="" loading="lazy" decoding="async" draggable={false} /></span>
  return well ? <span class="well" style={{ width: size + 20, height: size + 20, background: typeof well === 'string' ? well : undefined }}>{pic}</span> : pic
}
/** A soft tint of a restaurant's own colour. */
export const tint = (hex: string, a = .16) => { const n = parseInt(hex.slice(1), 16); return `rgba(${n >> 16}, ${(n >> 8) & 255}, ${n & 255}, ${theme.value === 'dark' ? a * 1.9 : a})` }
export const Tag = ({ tone = '', children }: Kids & { tone?: string }) => <span class={'tag ' + tone}>{children}</span>
export const Switch = ({ on, set, label, disabled }: { on: boolean; set: (v: boolean) => void; label: string; disabled?: boolean }) => <button type="button" class={'sw' + (on ? ' on' : '')} role="switch" aria-checked={on} aria-label={label} disabled={disabled} onClick={e => { e.stopPropagation(); haptic(); set(!on) }} />
export const Seg = <T extends string>({ value, set, items }: { value: T; set: (v: T) => void; items: [T, string][] }) => <div class="seg" role="tablist">{items.map(([k, t]) => <button type="button" key={k} role="tab" aria-selected={k === value} class={k === value ? 'on' : ''} onClick={() => set(k)}>{t}</button>)}</div>
export const Step = ({ n, set, min = 1, max = 50, trash }: { n: number; set: (n: number) => void; min?: number; max?: number; trash?: boolean }) => <span class="step"><button type="button" aria-label="زيادة" disabled={n >= max} onClick={() => { haptic(); set(n + 1) }}><Plus size={18} /></button><span class="num">{n}</span><button type="button" aria-label="إنقاص" disabled={n <= min} onClick={() => { haptic(); set(n - 1) }}>{trash && n === 1 ? <Trash2 size={17} /> : <Minus size={18} />}</button></span>
export const Stars = ({ n, set, size = 16 }: { n: number; set?: (n: number) => void; size?: number }) => <span class="stars">{[1, 2, 3, 4, 5].map(i => set ? <button type="button" key={i} aria-label={`${i} من 5`} onClick={() => { haptic(); set(i) }}><Star size={size} class={i <= n ? 'y' : ''} /></button> : <Star key={i} size={size} class={i <= n ? 'y' : ''} />)}</span>
export const Rate = ({ v, count }: { v: number; count?: number }) => <span class="row" style="gap:4px"><Star size={14} fill="#e79a1f" stroke="#e79a1f" /><span class="num">{v ? v.toFixed(1) : 'جديد'}</span>{count ? <span class="mut xs">({count})</span> : null}</span>
export function Btn({ busy, kind = 'p', full, small, children, ...p }: Kids & { busy?: boolean; kind?: 'p' | '' | 'danger'; full?: boolean; small?: boolean; onClick?: () => void; disabled?: boolean; type?: 'button' | 'submit'; form?: string }) {
  return <button type="button" {...p} class={`btn ${kind}${full ? ' full' : ''}${small ? ' s' : ''}`} disabled={busy || p.disabled}>{busy ? <span class="spin" /> : children}</button>
}
export const Field = ({ label, hint, children }: Kids & { label: string; hint?: string }) => <label class="field"><span>{label}</span>{children}{hint && <span class="mut xs">{hint}</span>}</label>
export const In = ({ v, set, ...p }: { v: string; set: (v: string) => void } & Record<string, any>) => <input class={'in' + (p.dir === 'ltr' ? ' ltr' : '')} value={v} onInput={e => set((e.target as HTMLInputElement).value)} {...p} style={p.style ?? (p.dir === 'ltr' ? 'text-align:right' : '')} />
/** Money typed in whole units, kept in minor units. */
export function MoneyIn({ v, set, ...p }: { v: number; set: (v: number) => void } & Record<string, any>) {
  const [t, setT] = useState(v ? String(v / 100) : '')
  return <input class="in ltr" style="text-align:right" inputMode="decimal" placeholder="0" value={t} {...p} onInput={e => { const s = (e.target as HTMLInputElement).value.replace(/[٠-٩]/g, d => String(d.charCodeAt(0) - 1632)).replace(/[^\d.-]/g, ''); setT(s); set(Math.round((parseFloat(s) || 0) * 100)) }} />
}
export const Skel = ({ n = 3, h = 92 }: { n?: number; h?: number }) => <div class="stack" aria-label="جارٍ التحميل">{Array.from({ length: n }, (_, i) => <div key={i} class="sk" style={{ height: h }} />)}</div>
export const Empty = ({ icon, title, text, action, to }: { icon: string; title: string; text?: string; action?: string; to?: () => void }) => <div class="stack c" style="justify-items:center;padding:44px 20px"><Food icon={icon} size={104} /><h2>{title}</h2>{text && <p class="mut" style="max-width:30ch">{text}</p>}{action && <Btn onClick={to}>{action}</Btn>}</div>
/** One place for the three states of a loaded screen. */
export function Load<T>({ q, children, skel }: { q: { data: T | null; error: string | null; reload: () => void }; children: (d: T) => ComponentChildren; skel?: ComponentChildren }) {
  if (q.data) return <>{children(q.data)}</>
  if (q.error) return <div class="card stack c" style="justify-items:center;padding:28px"><CircleAlert class="bad" /><p>{q.error}</p><Btn kind="" small onClick={q.reload}>إعادة المحاولة</Btn></div>
  return <>{skel ?? <Skel />}</>
}
/** The end of a paged list: how many are shown, and the button for the next page while there is one. */
export const More = ({ q }: { q: { more: boolean; busy: boolean; next: () => void; data: unknown[] | null } }) => q.more ? <Btn full kind="" busy={q.busy} onClick={q.next}>عرض المزيد</Btn> : (q.data?.length ?? 0) > 30 ? <p class="mut sm c">هذا كل شيء، {q.data!.length}</p> : null
export const Page = ({ children, tabs, dock, title, right, backTo }: Kids & { tabs?: boolean; dock?: boolean; title?: ComponentChildren; right?: ComponentChildren; backTo?: string }) => <div class={'page' + (tabs ? ' tabs' : dock ? ' dock' : '')}>{title !== undefined && <header class="top">{backTo !== undefined && <button class="ib pane" aria-label="رجوع" onClick={() => back(backTo)}><ArrowRight size={21} /></button>}<h1 class="grow clip">{title}</h1>{right}</header>}{children}</div>
export const Go = ({ icon, title, sub, onClick, end }: { icon: ComponentChildren; title: string; sub?: ComponentChildren; onClick?: () => void; end?: ComponentChildren }) => <button type="button" onClick={onClick}><span class="acc" style="display:grid">{icon}</span><span class="grow"><span class="b" style="display:block">{title}</span>{sub && <span class="mut sm">{sub}</span>}</span>{end ?? <ChevronLeft size={18} class="mut" />}</button>
export const BellBtn = () => <button class="ib pane" aria-label="الإشعارات" onClick={() => go('/notifications')}><Bell size={20} />{unread.value > 0 && <span class="dot" />}</button>
export const Line = ({ k, v, strong }: { k: string; v: ComponentChildren; strong?: boolean }) => <div class={'row between' + (strong ? ' b' : '')}><span class={strong ? '' : 'mut'}>{k}</span>{v}</div>

// ---------- sheet and confirm ----------
export function Sheet({ close, title, children, foot }: Kids & { close: () => void; title?: string; foot?: ComponentChildren }) {
  const ref = useRef<HTMLDivElement>(null); const y = useRef(0)
  useEffect(() => { const f = () => close(); overlays.push(f); const k = (e: KeyboardEvent) => e.key === 'Escape' && close(); addEventListener('keydown', k); return () => { const i = overlays.indexOf(f); if (i >= 0) overlays.splice(i, 1); removeEventListener('keydown', k) } }, [])
  // Drawn at the top of the page: inside another sheet, its blur would trap a fixed element.
  return createPortal(<><div class="scrim" onClick={close} /><div class="sheet pane" ref={ref} role="dialog" aria-modal="true" aria-label={title}>
    <div style="padding:0 18px 6px;touch-action:none" onTouchStart={e => { y.current = e.touches[0].clientY }} onTouchMove={e => { ref.current!.style.transform = `translateY(${Math.max(0, e.touches[0].clientY - y.current)}px)` }} onTouchEnd={e => { if (e.changedTouches[0].clientY - y.current > 90) close(); else ref.current!.style.transform = '' }}><div class="grab" />{title && <div class="row"><h2 class="grow">{title}</h2><button class="ib" aria-label="إغلاق" onClick={close}><X size={20} /></button></div>}</div>
    <div class={'bd' + (foot ? ' f' : '')}>{children}</div>{foot && <div class="ft">{foot}</div>}</div></>, document.body)
}
const asking = signal<{ title: string; text?: string; yes: string; danger?: boolean; reason?: string; done: (v: string | null) => void } | null>(null)
/** Resolves to null when dismissed, otherwise to the typed reason (or an empty string). */
export const ask = (o: { title: string; text?: string; yes: string; danger?: boolean; reason?: string }) => new Promise<string | null>(done => { asking.value = { ...o, done } })
function Asking() {
  const a = asking.value; const [r, setR] = useState(''); useEffect(() => setR(''), [a]); if (!a) return null
  const end = (v: string | null) => { asking.value = null; a.done(v) }
  return <Sheet close={() => end(null)} title={a.title}><div class="stack">{a.text && <p class="mut">{a.text}</p>}{a.reason && <In v={r} set={setR} placeholder={a.reason} maxLength={200} />}<div class="grid2"><Btn kind={a.danger ? 'danger' : 'p'} disabled={!!a.reason && !r.trim()} onClick={() => end(r.trim())}>{a.yes}</Btn><Btn kind="" onClick={() => end(null)}>تراجع</Btn></div></div></Sheet>
}
function Toast() {
  const t = toasts.value; if (!t) return null
  return <button key={t.id} class="toast pane" role="status" onClick={() => { toasts.value = null; if (t.go) go(t.go) }}>{t.kind === 'bad' ? <CircleAlert class="bad" size={20} /> : t.kind === 'ok' ? <Check class="ok" size={20} /> : <Info class="acc" size={20} />}<span class="grow"><span class="b" style="display:block">{t.text}</span>{t.sub && <span class="mut sm clip2">{t.sub}</span>}</span></button>
}

// ---------- the thread ----------
const STEP: Record<Status, number> = { Placed: 0, Preparing: 1, Ready: 1.5, OnTheWay: 2, Arrived: 2.6, Delivered: 3, Cancelled: 0 }
export function Thread({ status }: { status: Status }) {
  const p = STEP[status]; const s: [any, string][] = [[Store, 'أُرسل الطلب'], [ChefHat, 'التحضير'], [Bike, 'في الطريق'], [House, 'عند بابك']]
  return <div class="thread"><i style={{ width: `calc((100% - 36px) * ${p / 3})` }} />{s.map(([I, t], i) => <div key={t} class={(i < p || (i === 0 && p >= 1) || p === 3 ? 'done' : '') + (Math.floor(p) === i ? ' now done' : '')}><b>{i === 3 && p === 3 ? <PackageCheck size={18} /> : <I size={18} />}</b>{t}</div>)}</div>
}

// ---------- map ----------
export interface Pin { id: string; lat: number; lng: number; icon: string; off?: boolean; tap?: () => void }
export function MapView({ pins = [], height = 230, line, center, onMove, fitKey, frame = true }: { pins?: Pin[]; height?: number | string; line?: [number, number][]; center?: [number, number]; onMove?: (lat: number, lng: number) => void; fitKey?: unknown; frame?: boolean }) {
  const el = useRef<HTMLDivElement>(null); const map = useRef<L.Map>(); const marks = useRef(new Map<string, L.Marker>()); const route = useRef<L.Polyline>(); const moved = useRef(onMove); moved.current = onMove
  useEffect(() => {
    const c = config.value; const m = map.current = L.map(el.current!, { zoomControl: false, attributionControl: !!c.mapAttribution }).setView(center ?? [c.centerLat, c.centerLng], onMove ? 16 : 13)
    m.attributionControl?.setPrefix(false)
    if (c.mapTileUrl) L.tileLayer(c.mapTileUrl, { maxZoom: 19, attribution: c.mapAttribution, crossOrigin: true }).addTo(m)
    // Only a person's own move counts: the map also reports moves while it is being laid out.
    let touched = false; const touch = () => { touched = true }; for (const e of ['pointerdown', 'wheel', 'keydown']) el.current!.addEventListener(e, touch, { passive: true })
    if (onMove) m.on('moveend', () => { if (!touched) return; const p = m.getCenter(); moved.current!(p.lat, p.lng) })
    const ro = new ResizeObserver(() => m.invalidateSize()); ro.observe(el.current!)
    return () => { ro.disconnect(); m.remove(); marks.current.clear(); route.current = undefined }
  }, [])
  useEffect(() => {
    const m = map.current!; const seen = new Set<string>()
    for (const p of pins) {
      seen.add(p.id); let k = marks.current.get(p.id)
      const icon = L.divIcon({ className: '', html: `<div class="mk${p.off ? ' off' : ''}"><img src="./food/${icons.includes(p.icon) ? p.icon : 'pin'}.webp" alt=""></div>`, iconSize: [46, 46], iconAnchor: [23, 55] })
      if (!k) { k = L.marker([p.lat, p.lng], { icon }).addTo(m); marks.current.set(p.id, k) } else k.setLatLng([p.lat, p.lng]).setIcon(icon)
      k.off('click'); if (p.tap) k.on('click', p.tap)
    }
    for (const [id, k] of marks.current) if (!seen.has(id)) { k.remove(); marks.current.delete(id) }
    if (line) { if (route.current) route.current.setLatLngs(line); else route.current = L.polyline(line, { color: getComputedStyle(document.documentElement).getPropertyValue('--a') ? `rgb(${getComputedStyle(document.documentElement).getPropertyValue('--a')})` : '#a3123a', weight: 4, dashArray: '2 9', lineCap: 'round' }).addTo(m) }
  })
  useEffect(() => { const m = map.current!; if (pins.length > 1) m.fitBounds(L.latLngBounds(pins.map(p => [p.lat, p.lng] as [number, number])), { paddingTopLeft: [44, 74], paddingBottomRight: [44, 34], maxZoom: 16, animate: false }); else if (pins.length === 1) m.setView([pins[0].lat, pins[0].lng], 15, { animate: false }) }, [fitKey, pins.length])
  useEffect(() => { if (center) map.current!.setView(center, map.current!.getZoom(), { animate: false }) }, [center?.[0], center?.[1]])
  return <div class="map" style={{ height, boxShadow: frame ? 'inset 0 0 0 1px var(--edge), 0 14px 30px -18px var(--cast)' : 'none' }}><div ref={el} style="position:absolute;inset:0" />{onMove && <img class="aim" src="./food/pin.webp" alt="" />}</div>
}
/** Move the map under the pin to choose a point. */
export function PickPoint({ lat, lng, set, height = 260 }: { lat: number; lng: number; set: (lat: number, lng: number) => void; height?: number }) {
  const [c, setC] = useState<[number, number]>([lat, lng]); const [busy, run] = useBusy()
  return <div style="position:relative"><MapView center={c} onMove={set} height={height} /><button type="button" class="ib pane" style="position:absolute;z-index:600;bottom:12px;inset-inline-end:12px;background:var(--solid)" aria-label="موقعي الحالي" onClick={() => run(async () => { const p = await locate(); if (!p) throw new ApiError('فعّل الموقع واسمح للتطبيق باستخدامه', 0); setC([p.lat, p.lng]); set(p.lat, p.lng) })}>{busy ? <span class="spin" /> : <LocateFixed size={20} />}</button></div>
}

// ---------- chart ----------
export function Bars({ data, fmt, empty }: { data: { label: string; v: number; tip?: string }[]; fmt: (v: number) => ComponentChildren; empty?: string }) {
  const [i, setI] = useState(-1); const max = Math.max(1, ...data.map(d => d.v)); const k = i < 0 ? data.length - 1 : i; const cur = data[k]
  if (!data.some(d => d.v)) return <p class="mut sm" style="padding:30px 0">{empty ?? 'لا توجد بيانات في هذه الفترة'}</p>
  const step = Math.ceil(data.length / 7)
  return <div><div class="row between" style="margin-bottom:10px"><span class="mut sm">{cur?.tip ?? cur?.label}</span><span class="b">{fmt(cur?.v ?? 0)}</span></div>
    <div class="bars">{data.map((d, j) => <button type="button" key={j} class={j === k ? 'on' : ''} aria-label={`${d.tip ?? d.label}: ${d.v}`} onPointerEnter={() => setI(j)} onClick={() => setI(j)}><i style={{ height: `${d.v / max * 100}%` }} /></button>)}</div>
    <div class="axis xs mut">{data.map((d, j) => j % step === 0 && <span key={j} style={{ left: `${(j + .5) / data.length * 100}%` }}>{d.label}</span>)}</div></div>
}

// ---------- shared screens ----------
const KIND: Record<string, string> = { order: 'box', chat: 'headset', wallet: 'wallet', offer: 'gift', ticket: 'headset', captain: 'scooter', info: 'bell', ad: 'gift', topup: 'money' }
export function Notifications({ to }: { to: (n: { kind: string; refId?: number }) => string | null }) {
  const q = usePages<{ id: number; title: string; body: string; kind: string; refId?: number; isRead: number; createdAt: number }>('/me/notifications', ['notify'], r => r.page)
  useEffect(() => { if (q.data) post('/me/notifications/read').then(() => { unread.value = 0 }).catch(() => { }) }, [q.data])
  return <Page title="الإشعارات" backTo="/"><Load q={q}>{d => d.length ? <div class="stack"><div class="card flush list">{d.map(n => { const t = to(n); return <button key={n.id} onClick={() => t && go(t)}><Food icon={KIND[n.kind] ?? 'bell'} size={34} /><span class="grow"><span class="b" style="display:block">{n.title}</span><span class="mut sm">{n.body}</span></span><span class="mut xs" style="flex:none">{ago(n.createdAt)}</span></button> })}</div><More q={q} /></div> : <Empty icon="bell" title="لا إشعارات بعد" text="ستصلك هنا تحديثات الطلبات" />}</Load></Page>
}
export function Bubbles({ items, send, off, height = 'calc(100% - 68px)' }: { items: { id: number; mine: boolean; name: string; body: string; at: number }[]; send?: (t: string) => Promise<unknown>; off?: string; height?: string }) {
  const [t, setT] = useState(''); const [busy, run] = useBusy(); const end = useRef<HTMLDivElement>(null)
  useEffect(() => { end.current?.scrollIntoView({ block: 'end' }) }, [items.length])
  return <div style={{ height, display: 'flex', flexDirection: 'column', gap: 12 }}><div class="grow stack" style="overflow-y:auto;align-content:start;gap:8px;scrollbar-width:none">{items.map(m => <div key={m.id} class={'bub card' + (m.mine ? ' me' : '')} style="width:auto;padding:9px 14px">{!m.mine && <div class="xs b acc">{m.name}</div>}<div style="overflow-wrap:anywhere">{m.body}</div><div class="xs" style="opacity:.75">{time(m.at)}</div></div>)}<div ref={end} /></div>
    {off ? <p class="mut sm c">{off}</p> : <form class="row" onSubmit={e => { e.preventDefault(); if (t.trim()) run(async () => { await send!(t.trim()); setT('') }) }}><In v={t} set={setT} placeholder="اكتب رسالة" maxLength={500} aria-label="رسالة" /><button class="btn p" style="padding:0 15px" disabled={busy || !t.trim()} aria-label="إرسال"><Send size={19} style="transform:scaleX(-1)" /></button></form>}</div>
}
export function Chat({ id, quick = [] }: { id: number; quick?: string[] }) {
  const q = useData<{ id: number; senderId: number; senderName: string; body: string; createdAt: number }[]>(`/orders/${id}/messages`, ['message'], d => d.orderId === id)
  const send = async (t: string) => { await post(`/orders/${id}/messages`, { body: t }); await q.reload() }; const [, run] = useBusy()
  return <Page title={`محادثة الطلب ${10000 + id}`} backTo={`/order/${id}`}><Load q={q}>{d => <><Bubbles items={d.map(m => ({ id: m.id, mine: m.senderId === me().id, name: m.senderName, body: m.body, at: m.createdAt }))} send={send} height={quick.length && !d.length ? 'calc(100% - 126px)' : undefined} />{!d.length && quick.length > 0 && <div class="hs" style="margin-top:12px">{quick.map(t => <button key={t} class="chip" onClick={() => run(() => send(t))}>{t}</button>)}</div>}</>}</Load></Page>
}
export function Support() {
  const q = usePages<{ id: number; subject: string; status: string; updatedAt: number }>('/tickets', ['notify']); const oid = Number(new URLSearchParams(route.value.split('?')[1] ?? '').get('order')) || null
  const [open, setOpen] = useState(!!oid); const [s, setS] = useState(oid ? `مشكلة في الطلب ${10000 + oid}` : ''); const [b, setB] = useState(''); const [busy, run] = useBusy()
  return <Page title="الدعم" backTo="/"><div class="stack"><Btn full onClick={() => setOpen(true)}><LifeBuoy size={19} />تذكرة جديدة</Btn><Load q={q}>{d => d.length ? <div class="card flush list">{d.map(t => <Go key={t.id} icon={<Food icon="headset" size={32} />} title={t.subject} sub={ago(t.updatedAt)} onClick={() => go(`/ticket/${t.id}`)} end={<Tag tone={t.status === 'Answered' ? 'ok' : t.status === 'Open' ? 'warn' : ''}>{t.status === 'Answered' ? 'تم الرد' : t.status === 'Open' ? 'بانتظار الرد' : 'مغلقة'}</Tag>} />)}</div> : <Empty icon="headset" title="كيف نساعدك؟" text="اكتب لنا المشكلة ونرد عليك هنا" />}</Load><More q={q} /></div>
    {open && <Sheet title="تذكرة جديدة" close={() => setOpen(false)} foot={<Btn full busy={busy} onClick={() => run(async () => { const r = await post('/tickets', { subject: s, body: b, orderId: oid }); setOpen(false); go(`/ticket/${r.id}`) })}>إرسال التذكرة</Btn>}><div class="stack"><Field label="عنوان المشكلة"><In v={s} set={setS} maxLength={100} /></Field><Field label="التفاصيل"><textarea class="in" value={b} maxLength={1000} onInput={e => setB((e.target as HTMLTextAreaElement).value)} /></Field></div></Sheet>}</Page>
}
export function TicketPage({ id, staff }: { id: number; staff?: boolean }) {
  const q = useData<{ ticket: { subject: string; status: string; orderId?: number }; user: { name: string; phone: string }; messages: { id: number; isStaff: number; body: string; createdAt: number; senderName: string }[] }>(`/tickets/${id}`, ['notify'])
  return <Page title={q.data?.ticket.subject ?? 'التذكرة'} backTo={staff ? '/tickets' : '/support'} right={staff && q.data ? <Btn kind="" small onClick={() => post(`/admin/tickets/${id}/status`, { status: 'Closed' }).then(() => { toast('أُغلقت التذكرة'); back('/tickets') })}>إغلاق</Btn> : undefined}><Load q={q}>{d => <><Bubbles height={staff ? 'calc(100% - 112px)' : undefined} items={d.messages.map(m => ({ id: m.id, mine: !!m.isStaff === !!staff, name: m.isStaff ? 'الدعم' : m.senderName, body: m.body, at: m.createdAt }))} send={async t => { await post(`/tickets/${id}/messages`, { body: t }); await q.reload() }} />{staff && <p class="mut sm" style="margin-top:10px">{d.user.name} <span class="ltr">{d.user.phone}</span>{d.ticket.orderId ? <button class="acc b" style="margin-inline-start:10px" onClick={() => go(`/order/${d.ticket.orderId}`)}>الطلب {10000 + d.ticket.orderId}</button> : null}</p>}</>}</Load></Page>
}
export const ThemeRow = () => <button type="button" onClick={() => setTheme(theme.value === 'dark' ? 'light' : 'dark')}><span class="acc" style="display:grid">{theme.value === 'dark' ? <Moon size={20} /> : <Sun size={20} />}</span><span class="grow b">المظهر الداكن</span><Switch label="المظهر الداكن" on={theme.value === 'dark'} set={v => setTheme(v ? 'dark' : 'light')} /></button>
export const dayLabel = date

/** First run inside the Android app: find the server on the Wi-Fi network, or type its address. */
function ServerSetup() {
  const [u, setU] = useState(server.value); const [busy, run] = useBusy(); const [scan, setScan] = useState(false)
  const find = async () => { setScan(true); const f = await discover(); setScan(false); if (f) { setU(f); await connectServer(f); await loadConfig() } else throw new ApiError('لم نجد الخادم على هذه الشبكة، اكتب عنوانه يدويًا', 0) }
  return <div class="page"><div class="stack l" style="padding-top:12vh"><div class="stack c" style="justify-items:center"><Logo size={92} /><h1>أين يعمل الخادم؟</h1><p class="mut" style="max-width:34ch">شغّل الباك اند على جهازك، ثم صِل الهاتف بنفس شبكة الواي فاي</p></div><div class="card stack"><Btn full busy={scan} disabled={busy} onClick={() => run(find)}><Wifi size={19} />البحث في الشبكة</Btn><Field label="أو اكتب العنوان"><In v={u} set={setU} dir="ltr" placeholder="192.168.1.10:5080" inputMode="url" autocapitalize="off" /></Field><Btn full kind="" busy={busy && !scan} disabled={!u.trim() || scan} onClick={() => run(async () => { await connectServer(u); await loadConfig() })}>اتصال</Btn></div></div></div>
}
export const changeServer = () => { stopLive(); setSession(null); server.value = ''; try { localStorage.clear() } catch { /* ignore */ } setTheme(theme.value) }
export const canChangeServer = !!native && !import.meta.env.VITE_API_URL

const Offline = () => online.value || !session.value ? null : <div class="pane row sm b" style="position:absolute;z-index:40;top:calc(var(--sat) + 4px);inset-inline:0;margin:0 auto;width:max-content;padding:6px 14px;border-radius:20px;background:var(--solid)"><span class="spin" style="width:14px;height:14px" />نعيد الاتصال</div>

export function mount(routes: [string, (p: Record<string, string>) => ComponentChildren][], login: () => ComponentChildren, shell?: () => ComponentChildren) {
  const Root = () => {
    const uid = session.value?.user.id
    useEffect(() => { if (native && !server.value) return; loadConfig(); if (uid) { live(); loadUnread(); native?.askNotifications() } return stopLive }, [uid, server.value])
    useEffect(() => on('notify', n => toast(n.title, 'info', n.body, n.kind === 'order' && n.refId ? `/order/${n.refId}` : n.kind === 'chat' ? `/chat/${n.refId}` : '/notifications')), [])
    let view: ComponentChildren = null
    if (native && !server.value) view = <ServerSetup />
    else if (!session.value) view = login()
    else { for (const [p, f] of routes) { const m = match(p); if (m) { view = <Fragment key={route.value}>{f(m)}</Fragment>; break } } view ??= <Page title="" backTo="/"><Empty icon="search" title="هذه الصفحة غير موجودة" action="العودة للرئيسية" to={() => go('/', true)} /></Page> }
    return <><div class="shell">{view}{session.value && shell?.()}<Offline /></div><Asking /><Toast /></>
  }
  render(<Root />, document.getElementById('app')!)
}
export function TabBar({ items }: { items: [string, any, string, (number | false)?][] }) {
  const cur = route.value.split('?')[0]; if (!items.some(i => i[0] === cur)) return null
  return <nav class="tabbar pane">{items.map(([p, I, t, n]) => <button key={p} class={p === cur ? 'on' : ''} aria-current={p === cur ? 'page' : undefined} onClick={() => { if (p !== cur) { haptic(); go(p, true) } }}><I size={21} />{t}{n ? <span class="dot" style="inset-inline-end:24%" /> : null}</button>)}</nav>
}
export const reloadMe = () => get<any>('/me').catch(() => null)
