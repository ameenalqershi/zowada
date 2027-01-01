import { signal } from '@preact/signals'
import { useEffect, useRef, useState } from 'preact/hooks'
import { HubConnectionBuilder, HubConnection, LogLevel } from '@microsoft/signalr'

// ---------- types ----------
export type Status = 'Placed' | 'Preparing' | 'Ready' | 'OnTheWay' | 'Arrived' | 'Delivered' | 'Cancelled'
export type Role = 'Customer' | 'Captain' | 'Manager' | 'Support' | 'Admin'
export interface User { id: number; role: Role; name: string; phone: string; restaurantId?: number; avatarUrl?: string; walletBalance: number; createdAt: number }
export interface Session { accessToken: string; refreshToken: string; expiresAt: number; user: User }
export interface Config { appName: string; currency: string; supportPhone: string; centerLat: number; centerLng: number; mapTileUrl: string; mapAttribution: string; ordersPaused: boolean; pausedMessage: string; utcOffsetMinutes: number; demo?: boolean }
export interface Choice { id: string; name: string; price: number }
export interface Group { id: string; name: string; min: number; max: number; choices: Choice[] }
export interface Item { id: number; restaurantId: number; sectionId: number; name: string; description: string; price: number; oldPrice: number; icon: string; imageUrl?: string; calories: number; isAvailable: boolean; isPopular: boolean; sort: number; options: Group[]; images: string[] }
export interface Shop { id: number; name: string; description: string; categoryId: number; icon: string; color: string; imageUrl?: string; coverUrl?: string; isFeatured: boolean; minOrder: number; rating: number; ratingCount: number; isOpen: boolean; openFrom: number; openTo: number; distanceM?: number; etaMinutes: number; deliveryFee: number; inRange: boolean; isFavorite: boolean }
export interface OrderRow { id: number; number: string; status: Status; payment: 'Cash' | 'Wallet'; total: number; tip: number; captainFee: number; createdAt: number; deliveredAt?: number; cancelReason?: string; etaMinutes: number; distanceM: number; addressLine: string; lat: number; lng: number; restaurantId: number; captainId?: number; restaurantName: string; restaurantIcon: string; restaurantColor: string; restaurantImage?: string; restaurantCover?: string; captainAvatar?: string; restaurantAddress: string; restaurantLat: number; restaurantLng: number; customerName: string; captainName?: string; itemCount: number; summary: string; foodStars?: number }
export interface OrderFull extends OrderRow { subtotal: number; deliveryFee: number; serviceFee: number; discount: number; couponCode?: string; notes: string; addressDetails: string; acceptedAt?: number; readyAt?: number; pickedAt?: number; cancelledAt?: number; restaurantPhone: string; customerPhone?: string; deliveryPin?: string; commission?: number; items: { id: number; itemId: number; name: string; icon: string; imageUrl?: string; qty: number; unitPrice: number; optionsText: string; optionIds: string; notes: string }[]; events: { status: Status; at: number; note: string; byName?: string }[]; captain?: { id: number; name: string; phone: string; avatarUrl?: string; vehicle: string; plateNo: string; lat?: number; lng?: number; ratingSum: number; ratingCount: number; completedCount: number }; review?: { foodStars: number; captainStars: number; comment: string } }

// ---------- native bridge (present only inside the Android apps) ----------
interface Native { haptic(): void; setBars(dark: boolean): void; openUrl(u: string): void; notify(id: number, title: string, body: string): void; askNotifications(): void; locate(cb: string): void; startTracking(server: string, token: string): void; updateToken(token: string): void; stopTracking(): void; discover(port: number, cb: string): void; exit(): void; version(): string }
export const native = (window as any).ZowadaNative as Native | undefined
const app = document.documentElement.dataset.app as 'customer' | 'captain' | 'admin'
let cbId = 0
function callback<T>(run: (name: string) => void, ms: number): Promise<T | null> {
  return new Promise(done => {
    const name = '__cb' + ++cbId
    const t = setTimeout(() => { delete (window as any)[name]; done(null) }, ms);
    (window as any)[name] = (v: T | null) => { clearTimeout(t); delete (window as any)[name]; done(v) }
    run(name)
  })
}
export const haptic = () => native?.haptic()
export const discover = () => native ? callback<string>(n => native.discover(5080, n), 15000) : Promise.resolve(null)
export async function locate(): Promise<{ lat: number; lng: number } | null> {
  if (native) return callback(n => native.locate(n), 20000)
  if (!navigator.geolocation) return null
  return new Promise(ok => navigator.geolocation.getCurrentPosition(p => ok({ lat: p.coords.latitude, lng: p.coords.longitude }), () => ok(null), { enableHighAccuracy: true, timeout: 9000 }))
}
export function openUrl(u: string) { native ? native.openUrl(u) : u.startsWith('tel:') ? (location.href = u) : window.open(u, '_blank', 'noopener') }
export const call = (phone: string) => openUrl('tel:' + phone)
export const navigateTo = (lat: number, lng: number) => openUrl(native ? `geo:${lat},${lng}?q=${lat},${lng}` : `https://www.google.com/maps/dir/?api=1&destination=${lat},${lng}`)

// ---------- storage ----------
const K = `zowada.${app}.`
export const store = {
  get<T>(k: string, d: T): T { try { const v = localStorage.getItem(K + k); return v === null ? d : JSON.parse(v) } catch { return d } },
  set(k: string, v: unknown) { try { v === null || v === undefined ? localStorage.removeItem(K + k) : localStorage.setItem(K + k, JSON.stringify(v)) } catch { /* private mode */ } },
}

// ---------- theme ----------
export const theme = signal<'light' | 'dark'>(store.get('theme', app === 'customer' ? 'light' : 'dark'))
export function setTheme(t: 'light' | 'dark') { theme.value = t; store.set('theme', t); document.documentElement.dataset.theme = t; native?.setBars(t === 'dark') }
setTheme(theme.value)

// ---------- server address and session ----------
const baked = import.meta.env.VITE_API_URL ?? ''
export const server = signal<string>(native ? store.get('server', baked) : baked)
export const session = signal<Session | null>(store.get('session', null))
export const config = signal<Config>(store.get('config', { appName: 'زوّادة', currency: 'ر.ي', supportPhone: '', centerLat: 15.346, centerLng: 44.2, mapTileUrl: '', mapAttribution: '', ordersPaused: false, pausedMessage: '', utcOffsetMinutes: 180 }))
export const online = signal(true)
export const me = () => session.value!.user
export function setSession(s: Session | null) {
  session.value = s; store.set('session', s)
  if (s) native?.updateToken(s.accessToken)
}
export function setUser(u: User) { if (session.value) setSession({ ...session.value, user: u }) }
export async function connectServer(u: string) {
  u = u.trim().replace(/\/+$/, ''); if (u && !/^https?:\/\//.test(u)) u = 'http://' + u
  const c = new AbortController(); const t = setTimeout(() => c.abort(), 6000)
  try { const r = await fetch(u + '/api/health', { signal: c.signal }); if ((await r.json()).app !== 'zowada') throw 0 }
  catch { throw new ApiError('لم نصل إلى الخادم. تأكد من العنوان ومن أن الهاتف والخادم على الشبكة نفسها', 0) }
  finally { clearTimeout(t) }
  server.value = u; store.set('server', u)
}
export async function loadConfig() { try { config.value = await get<Config>('/config'); store.set('config', config.value) } catch { /* the saved copy is used */ } }
export const media = (u?: string | null) => u ? server.value + u : undefined
/** The small copy stored next to every picture. */
export const thumb = (u?: string | null) => u ? media(u.replace(/\.(\w+)$/, '_t.$1')) : undefined

// ---------- api ----------
export class ApiError extends Error { constructor(m: string, public status: number, public code = '') { super(m) } }
let refreshing: Promise<boolean> | null = null
function refresh() {
  return refreshing ??= (async () => {
    const s = session.value; if (!s) return false
    try {
      const r = await fetch(server.value + '/api/auth/refresh', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ refreshToken: s.refreshToken }) })
      if (r.ok) { setSession(await r.json()); return true }
      if (r.status === 401) signOut(false)
      return false
    } catch { return false }
  })().finally(() => { refreshing = null })
}
/** A token that is valid for the next minutes, for uploads that go outside `request`. */
export async function freshToken() { if (session.value && session.value.expiresAt < Date.now() + 120000) await refresh(); return session.value?.accessToken ?? '' }
async function request<T>(method: string, path: string, body?: unknown, retry = true): Promise<T> {
  const h: Record<string, string> = {}; const s = session.value
  if (s) { if (retry && s.expiresAt < Date.now() + 30000) await refresh(); if (session.value) h.Authorization = 'Bearer ' + session.value.accessToken }
  if (body !== undefined && !(body instanceof FormData)) h['Content-Type'] = 'application/json'
  let r: Response
  try { r = await fetch(server.value + '/api' + path, { method, headers: h, body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body) }) }
  catch { online.value = false; throw new ApiError('لا يوجد اتصال بالخادم، تحقق من الشبكة', 0) }
  online.value = true
  if (r.status === 401 && s && retry && await refresh()) return request(method, path, body, false)
  const t = await r.text(); let j: any = null; try { j = t ? JSON.parse(t) : null } catch { /* not json */ }
  if (!r.ok) { if (r.status === 401 && s) signOut(false); throw new ApiError(j?.message ?? 'تعذّر إكمال الطلب، أعد المحاولة', r.status, j?.code) }
  return j as T
}
export const get = <T>(p: string) => request<T>('GET', p)
export const post = <T = any>(p: string, b: unknown = {}) => request<T>('POST', p, b)
export const put = <T = any>(p: string, b: unknown = {}) => request<T>('PUT', p, b)
export const del = <T = any>(p: string) => request<T>('DELETE', p)
export function signOut(tell = true) {
  const s = session.value; if (!s) return
  if (tell) fetch(server.value + '/api/auth/logout', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ refreshToken: s.refreshToken }) }).catch(() => { })
  native?.stopTracking(); setSession(null); location.hash = '#/'
}

// ---------- live events ----------
type Ev = 'order' | 'offer' | 'offerGone' | 'location' | 'message' | 'notify' | 'captain' | 'reconnected'
const subs = new Map<Ev, Set<(d: any) => void>>()
export function on(e: Ev, f: (d: any) => void) { if (!subs.has(e)) subs.set(e, new Set()); subs.get(e)!.add(f); return () => { subs.get(e)!.delete(f) } }
const emit = (e: Ev, d: any) => subs.get(e)?.forEach(f => f(d))
export const unread = signal(0)
let hub: HubConnection | null = null
export function live() {
  if (hub || !session.value) return
  const h = hub = new HubConnectionBuilder().withUrl(server.value + '/live', { accessTokenFactory: async () => { if (session.value && session.value.expiresAt < Date.now() + 30000) await refresh(); return session.value?.accessToken ?? '' } })
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: c => Math.min(15000, 1000 * 2 ** c.previousRetryCount) }).configureLogging(LogLevel.None).build()
  for (const e of ['order', 'offer', 'offerGone', 'location', 'message', 'notify', 'captain'] as Ev[]) h.on(e, d => emit(e, d))
  h.onreconnecting(() => { online.value = false }); h.onreconnected(() => { online.value = true; emit('reconnected', null) })
  const start = () => { if (hub === h) h.start().then(() => { online.value = true; emit('reconnected', null) }).catch(() => setTimeout(start, 4000)) }
  start()
}
export function stopLive() { const h = hub; hub = null; h?.stop() }
on('notify', n => { unread.value++; if (native && document.hidden) native.notify(n.id, n.title, n.body) })
export const loadUnread = () => get<{ unread: number }>('/me/notifications').then(r => { unread.value = r.unread }).catch(() => { })

// ---------- data hook ----------
export function useData<T>(path: string | null, events: Ev[] = [], filter?: (d: any) => boolean) {
  const [data, setData] = useState<T | null>(null); const [error, setError] = useState<string | null>(null); const seq = useRef(0)
  const load = async () => { if (!path) return; const n = ++seq.current; try { const d = await get<T>(path); if (n === seq.current) { setData(d); setError(null) } } catch (e: any) { if (n === seq.current) setError(e.message) } }
  useEffect(() => { setData(null); setError(null); load() }, [path])
  useEffect(() => { let t: any; const off = [...events, 'reconnected' as Ev].map(e => on(e, d => { if (e === 'reconnected' || !filter || filter(d)) { clearTimeout(t); t = setTimeout(load, 120) } })); return () => { clearTimeout(t); off.forEach(f => f()) } }, [path])
  return { data, error, reload: load, setData }
}
/** A list that arrives page by page. `head` is the first answer whole, for totals that come with it. */
export function usePages<T>(path: string | null, events: Ev[] = [], pick: (r: any) => { items: T[]; more: boolean } = r => r) {
  const [s, set] = useState<{ items: T[] | null; more: boolean; pages: number; head: any }>({ items: null, more: false, pages: 1, head: null }); const [error, setError] = useState<string | null>(null); const [busy, setBusy] = useState(false); const seq = useRef(0); const pages = useRef(1)
  const url = (n: number) => `${path}${path!.includes('?') ? '&' : '?'}page=${n}`; const key = (x: any) => x.id ?? x.orderId
  const merge = (l: T[][]) => { const seen = new Set(); return l.flat().filter(x => !seen.has(key(x)) && seen.add(key(x))) }
  const load = async (n = pages.current) => {
    if (!path) return; const q = ++seq.current
    try { const r = await Promise.all(Array.from({ length: n }, (_, i) => get<any>(url(i)))); if (q !== seq.current) return; const p = r.map(pick); pages.current = n; set({ items: merge(p.map(x => x.items)), more: p[n - 1].more, pages: n, head: r[0] }); setError(null) }
    catch (e: any) { if (q === seq.current) setError(e.message) }
  }
  const next = async () => { if (busy) return; setBusy(true); const q = seq.current; try { const p = pick(await get<any>(url(pages.current))); if (q === seq.current) { pages.current++; set(x => ({ ...x, items: merge([x.items ?? [], p.items]), more: p.more, pages: pages.current })) } } catch (e: any) { toast(e.message, 'bad') } finally { setBusy(false) } }
  useEffect(() => { pages.current = 1; set({ items: null, more: false, pages: 1, head: null }); setError(null); load(1) }, [path])
  useEffect(() => { let t: any; const off = [...events, 'reconnected' as Ev].map(e => on(e, () => { clearTimeout(t); t = setTimeout(() => load(), 150) })); return () => { clearTimeout(t); off.forEach(f => f()) } }, [path])
  return { data: s.items, more: s.more, head: s.head, error, reload: () => load(), next, busy }
}
/** Runs an action once at a time and shows its error as a toast. */
export function useBusy() {
  const [busy, set] = useState(false); const lock = useRef(false)
  const run = async (f: () => Promise<unknown>) => { if (lock.current) return; lock.current = true; set(true); try { await f() } catch (e: any) { toast(e.message, 'bad') } finally { lock.current = false; set(false) } }
  return [busy, run] as const
}
export const toasts = signal<{ id: number; text: string; kind: 'ok' | 'bad' | 'info'; sub?: string; go?: string } | null>(null)
let tt: any
export function toast(text: string, kind: 'ok' | 'bad' | 'info' = 'ok', sub?: string, go?: string) { toasts.value = { id: Date.now(), text, kind, sub, go }; clearTimeout(tt); tt = setTimeout(() => { toasts.value = null }, sub ? 4500 : 3000) }

// ---------- router (hash based, works from inside the package) ----------
const parse = () => location.hash.replace(/^#/, '') || '/'
export const route = signal(parse())
let depth = 0
addEventListener('hashchange', () => { route.value = parse(); overlays.length = 0 })
export function go(p: string, replace = false) { if (replace) location.replace('#' + p); else { depth++; location.hash = p } }
export function back(fallback = '/') { if (depth > 0) { depth--; history.back() } else go(fallback, true) }
export function match(pattern: string, path = route.value): Record<string, string> | null {
  const a = pattern.split('/'), b = path.split('?')[0].split('/'); if (a.length !== b.length) return null
  const r: Record<string, string> = {}; for (let i = 0; i < a.length; i++) if (a[i][0] === ':') r[a[i].slice(1)] = decodeURIComponent(b[i]); else if (a[i] !== b[i]) return null
  return r
}
export const query = (k: string) => new URLSearchParams(route.value.split('?')[1] ?? '').get(k)
export const overlays: (() => void)[] = [];
/** The Android back button: close the top sheet, else go back, else leave. */
(window as any).__back = () => { const o = overlays[overlays.length - 1]; if (o) o(); else if (route.value !== '/') back(); else native?.exit() }

// ---------- words and numbers ----------
export const amount = (v: number) => { const n = v / 100 || 0; return n.toLocaleString('en-US', { minimumFractionDigits: Number.isInteger(n) ? 0 : 2, maximumFractionDigits: 2 }) }
export const km = (m?: number | null) => m == null ? '' : m < 1000 ? `${Math.max(10, Math.round(m / 10) * 10)} م` : `${(m / 1000).toFixed(1)} كم`
const local = (t: number) => new Date(t + config.value.utcOffsetMinutes * 60000)
export const time = (t: number) => { const d = local(t), h = d.getUTCHours(); return `${h % 12 || 12}:${String(d.getUTCMinutes()).padStart(2, '0')} ${h < 12 ? 'ص' : 'م'}` }
export const dayKey = (t: number) => Math.floor((t + config.value.utcOffsetMinutes * 60000) / 864e5)
const D = ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'], M = ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر']
export const weekday = (t: number) => D[local(t).getUTCDay()]
export const date = (t: number) => { const n = dayKey(Date.now()) - dayKey(t); if (n === 0) return 'اليوم'; if (n === 1) return 'أمس'; const d = local(t); return `${d.getUTCDate()} ${M[d.getUTCMonth()]}` }
export const dm = (t: number) => { const d = local(t); return `${d.getUTCDate()}/${d.getUTCMonth() + 1}` }
export const when = (t: number) => `${date(t)} ${time(t)}`
export const ago = (t: number) => { const m = Math.round((Date.now() - t) / 60000); return m < 1 ? 'الآن' : m < 60 ? `قبل ${m} د` : m < 1440 ? `قبل ${Math.floor(m / 60)} س` : date(t) }
export const plural = (n: number, one: string, two: string, few: string, many: string) => n === 1 ? one : n === 2 ? two : n % 100 >= 3 && n % 100 <= 10 ? `${n} ${few}` : `${n} ${many}`
export const LABEL: Record<Status, string> = { Placed: 'بانتظار المطعم', Preparing: 'قيد التحضير', Ready: 'جاهز للاستلام', OnTheWay: 'في الطريق', Arrived: 'وصل الكابتن', Delivered: 'تم التسليم', Cancelled: 'ملغي' }
/** What people type: 777 123 456, +967777123456, or Arabic digits. */
export const digits = (v: string) => v.replace(/[٠-٩]/g, d => String(d.charCodeAt(0) - 1632)).replace(/[۰-۹]/g, d => String(d.charCodeAt(0) - 1776)).replace(/\D/g, '')
export const mobile = (v: string) => { let d = digits(v).replace(/^00/, ''); if (d.length === 12 && d.startsWith('967')) d = d.slice(3); if (d.length === 10 && d[0] === '0') d = d.slice(1); return d }
export const isMobile = (v: string) => /^7[01378]\d{7}$/.test(mobile(v))
export const TONE: Record<Status, string> = { Placed: 'warn', Preparing: 'acc', Ready: 'acc', OnTheWay: 'acc', Arrived: 'acc', Delivered: 'ok', Cancelled: 'bad' }
export const isActive = (s: Status) => s !== 'Delivered' && s !== 'Cancelled'
export const VEHICLE: Record<string, string> = { motorcycle: 'دراجة نارية', car: 'سيارة', bicycle: 'دراجة هوائية' }
