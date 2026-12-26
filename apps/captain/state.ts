import { signal } from '@preact/signals'
import { config, get, locate, native, on, online, OrderRow, post, server, session, store, toast, haptic } from '@shared/core'

export interface CaptainInfo { userId: number; vehicle: string; plateNo: string; nationalId: string; status: 'Pending' | 'Approved' | 'Rejected' | 'Suspended'; isOnline: boolean; lat?: number; lng?: number; cashInHand: number; balance: number; ratingSum: number; ratingCount: number; completedCount: number }
export interface OfferInfo { id: number; orderId: number; number: string; distanceM: number; toRestaurantM?: number; captainFee: number; tip: number; total: number; payment: 'Cash' | 'Wallet'; addressLine: string; lat: number; lng: number; restaurantName: string; restaurantIcon: string; restaurantAddress: string; restaurantLat: number; restaurantLng: number; itemCount: number; remainingMs: number; totalMs: number; endsAt: number }
export interface State { captain: CaptainInfo; offer: OfferInfo | null; active: OrderRow[]; today: { count: number; earned: number }; cashLimit: number }

export const state = signal<State | null>(null)
export const failed = signal('')
export const simulate = signal<boolean>(store.get('simulate', true))
export const setSimulate = (v: boolean) => { simulate.value = v; store.set('simulate', v); track() }
const demo = () => !!config.value.demo && simulate.value

export async function load() {
  if (!session.value) return
  try {
    const s = await get<State>('/captain/state'); if (s.offer) s.offer.endsAt = Date.now() + s.offer.remainingMs
    const fresh = s.offer && s.offer.id !== state.value?.offer?.id
    state.value = s; failed.value = ''; track()
    if (fresh) { haptic(); if (native && document.hidden) native.notify(900000 + s.offer!.id, 'عرض توصيل جديد', `${s.offer!.restaurantName} إلى ${s.offer!.addressLine}`) }
  } catch (e: any) { failed.value = e.message }
}
for (const e of ['order', 'offer', 'offerGone', 'reconnected', 'notify'] as const) on(e, () => { load() })
addEventListener('visibilitychange', () => { if (!document.hidden) load() })
session.subscribe(s => { if (!s) { state.value = null; stop() } })

// ---------- location ----------
// Inside the Android app a foreground service reports GPS even when the screen is off.
// In a browser the page does it. In demo mode the captain "drives" between the kitchen and the door.
let timer: any; let mode = ''; let watch = 0
function stop() { clearInterval(timer); if (watch) navigator.geolocation?.clearWatch(watch); watch = 0; if (mode === 'native') native?.stopTracking(); mode = '' }
export function track() {
  const want = !state.value?.captain.isOnline || config.value.demo === undefined ? '' : demo() ? 'demo' : native ? 'native' : 'web'
  if (want === mode) return
  stop(); mode = want
  if (want === 'native') native!.startTracking(server.value, session.value!.accessToken)
  if (want === 'demo') { drive(); timer = setInterval(drive, 3000) }
  if (want === 'web') { let last = 0; const send = (p: GeolocationPosition) => { if (Date.now() - last > 5000) { last = Date.now(); report(p.coords.latitude, p.coords.longitude) } }; watch = navigator.geolocation?.watchPosition(send, () => toast('اسمح بالوصول إلى الموقع لتصلك الطلبات', 'bad'), { enableHighAccuracy: true }) ?? 0; timer = setInterval(() => navigator.geolocation?.getCurrentPosition(send), 60000) }
}
const report = (lat: number, lng: number) => { const s = state.value; if (s) state.value = { ...s, captain: { ...s.captain, lat, lng } }; return post('/captain/location', { lat, lng }).catch(() => { }) }
config.subscribe(() => track())
let idle = 0
function drive() {
  if (!online.value) return
  const s = state.value!; const c = s.captain; const o = s.active.find(x => x.status === 'OnTheWay' || x.status === 'Arrived') ?? s.active[0]
  const lat = c.lat ?? config.value.centerLat + .008, lng = c.lng ?? config.value.centerLng - .006
  if (!o) { if (idle++ % 10 === 0) report(lat, lng); return }
  const [tl, tg] = o.status === 'OnTheWay' || o.status === 'Arrived' ? [o.lat, o.lng] : [o.restaurantLat, o.restaurantLng]
  const dl = tl - lat, dg = tg - lng, d = Math.hypot(dl, dg), step = Math.min(1, .0005 / (d || 1))
  if (d < .00005) { if (idle++ % 10 === 0) report(lat, lng); return }
  report(lat + dl * step, lng + dg * step)
}
export async function where() {
  if (demo()) return { lat: state.value?.captain.lat ?? config.value.centerLat + .008, lng: state.value?.captain.lng ?? config.value.centerLng - .006 }
  return locate()
}
