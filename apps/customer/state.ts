import { computed, signal } from '@preact/signals'
import { get, haptic, Item, session, store } from '@shared/core'

export interface Line { key: string; itemId: number; name: string; icon: string; imageUrl?: string; qty: number; optionIds: string[]; optionsText: string; unitPrice: number; notes: string }
export interface Cart { restaurantId: number; restaurantName: string; lines: Line[] }
export interface Addr { id: number; label: string; line: string; details: string; lat: number; lng: number; isDefault: boolean }

export const cart = signal<Cart | null>(store.get('cart', null))
cart.subscribe(c => store.set('cart', c))
export const count = computed(() => cart.value?.lines.reduce((n, l) => n + l.qty, 0) ?? 0)
export const total = computed(() => cart.value?.lines.reduce((n, l) => n + l.qty * l.unitPrice, 0) ?? 0)

export const priceOf = (i: Item, ids: string[]) => i.price + i.options.flatMap(g => g.choices).filter(c => ids.includes(c.id)).reduce((n, c) => n + c.price, 0)
export function lineOf(i: Item, qty: number, ids: string[], notes: string): Line {
  return { key: `${i.id}|${[...ids].sort().join()}|${notes}`, itemId: i.id, name: i.name, icon: i.icon, imageUrl: i.imageUrl, qty, optionIds: ids, optionsText: i.options.flatMap(g => g.choices).filter(c => ids.includes(c.id)).map(c => c.name).join('، '), unitPrice: priceOf(i, ids), notes }
}
export function add(restaurantId: number, restaurantName: string, l: Line) {
  haptic()
  const c = cart.value?.restaurantId === restaurantId ? cart.value : { restaurantId, restaurantName, lines: [] }
  const same = c.lines.find(x => x.key === l.key)
  cart.value = { ...c, lines: same ? c.lines.map(x => x === same ? { ...x, qty: Math.min(50, x.qty + l.qty) } : x) : [...c.lines, l] }
}
export function setQty(key: string, qty: number) {
  const c = cart.value!; const lines = qty < 1 ? c.lines.filter(l => l.key !== key) : c.lines.map(l => l.key === key ? { ...l, qty } : l)
  cart.value = lines.length ? { ...c, lines } : null
}

export const addresses = signal<Addr[] | null>(null)
export const addrId = signal<number | null>(store.get('addr', null))
export const address = computed(() => addresses.value?.find(a => a.id === addrId.value) ?? addresses.value?.[0] ?? null)
export const choose = (id: number) => { addrId.value = id; store.set('addr', id) }
export const loadAddresses = () => get<Addr[]>('/addresses').then(a => { addresses.value = a }).catch(() => { addresses.value ??= [] })
export const at = () => address.value ? `lat=${address.value.lat}&lng=${address.value.lng}` : ''
session.subscribe(s => { if (!s) { addresses.value = null; addrId.value = null; cart.value = null; store.set('addr', null) } })
