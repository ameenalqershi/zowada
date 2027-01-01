import { useEffect, useState } from 'preact/hooks'
import { LifeBuoy, MessageCircle, Phone, RotateCcw } from 'lucide-preact'
import { call, get, go, haptic, isActive, Item, LABEL, me, on, OrderFull, OrderRow, post, Status, time, toast, TONE, useBusy, useData, usePages, VEHICLE, when } from '@shared/core'
import { ask, Btn, Empty, Food, In, Line, Load, MapView, Money, More, Page, Rate, Seg, Sheet, Stars, Tag, Thread } from '@shared/ui'
import { Avatar } from '@shared/media'
import { LogoBox } from './browse'
import { add, cart, lineOf } from './state'

async function reorder(o: OrderRow) {
  const full = await get<OrderFull>(`/orders/${o.id}`); const menu = await get<{ items: Item[] }>(`/restaurants/${o.restaurantId}`); let missed = 0
  if (cart.value && cart.value.restaurantId !== o.restaurantId && await ask({ title: 'استبدال السلة؟', text: `في سلتك أصناف من ${cart.value.restaurantName}`, yes: 'استبدال' }) === null) return
  cart.value = null
  for (const l of full.items) {
    const i = menu.items.find(x => x.id === l.itemId); const known = i?.options.flatMap(g => g.choices.map(c => c.id)) ?? []; const ids = (l.optionIds ? l.optionIds.split(',') : []).filter(x => known.includes(x))
    if (!i?.isAvailable) { missed++; continue }
    for (const g of i.options) if (g.min > 0 && !g.choices.some(c => ids.includes(c.id))) ids.push(...g.choices.slice(0, g.min).map(c => c.id))
    add(o.restaurantId, o.restaurantName, lineOf(i, l.qty, ids, l.notes))
  }
  if (missed) toast('بعض الأصناف لم تعد متوفرة', 'info')
  if (cart.value) go('/cart')
}

export function Orders() {
  const [tab, setTab] = useState<'all' | 'now'>('all'); const q = usePages<OrderRow>(`/orders?active=${tab === 'now'}`, ['order']); const [, run] = useBusy()
  return <Page tabs title="طلباتي"><div class="stack"><Seg value={tab} set={setTab} items={[['all', 'كل الطلبات'], ['now', 'الجارية']]} /><Load q={q}>{d => { const l = d; return l.length ? l.map(o => <div key={o.id} class="card stack"><button class="row" onClick={() => go(`/order/${o.id}`)}><LogoBox r={{ icon: o.restaurantIcon, color: o.restaurantColor, imageUrl: o.restaurantImage }} size={56} /><span class="grow"><span class="row between"><h3 class="clip">{o.restaurantName}</h3><Tag tone={TONE[o.status]}>{LABEL[o.status]}</Tag></span><span class="mut sm clip" style="display:block">{o.summary}</span><span class="row between sm"><span class="mut">{when(o.createdAt)}</span><span class="b"><Money v={o.total} /></span></span></span></button>
    {isActive(o.status) ? <Thread status={o.status} /> : <div class="grid2"><Btn small kind="" onClick={() => run(() => reorder(o))}><RotateCcw size={16} />إعادة الطلب</Btn>{o.status === 'Delivered' && (o.foodStars ? <span class="row" style="justify-content:center"><Stars n={o.foodStars} /></span> : <Btn small kind="" onClick={() => go(`/order/${o.id}`)}>تقييم الطلب</Btn>)}</div>}</div>) : <Empty icon="clipboard" title={tab === 'now' ? 'لا طلبات جارية' : 'لم تطلب بعد'} text="حين تطلب، تتابع كل خطوة من هنا" action="تصفح المطاعم" to={() => go('/browse')} /> }}</Load><More q={q} /></div></Page>
}

const SAY: Record<Status, string> = { Placed: 'أرسلنا طلبك، ننتظر تأكيد المطعم', Preparing: 'المطبخ يحضّر طلبك الآن', Ready: 'طلبك جاهز وينتظر الكابتن', OnTheWay: 'الكابتن في الطريق إليك', Arrived: 'الكابتن عند بابك', Delivered: 'بالعافية!', Cancelled: 'أُلغي هذا الطلب' }

export function Track({ id }: { id: number }) {
  const q = useData<OrderFull>(`/orders/${id}`, ['order'], d => d.id === id); const [pos, setPos] = useState<{ lat: number; lng: number } | null>(null); const [rate, setRate] = useState(false); const [busy, run] = useBusy()
  useEffect(() => on('location', d => { if (d.orderId === id) setPos(d) }), [id])
  const cancel = async () => { const r = await ask({ title: 'إلغاء الطلب؟', text: 'يمكنك الإلغاء مجانًا ما دام المطعم لم يبدأ التحضير', yes: 'إلغاء الطلب', danger: true }); if (r !== null) run(async () => { await post(`/orders/${id}/cancel`, { reason: 'ألغاه العميل' }); await q.reload(); toast('أُلغي الطلب') }) }
  return <Page title={q.data ? `الطلب ${q.data.number}` : 'الطلب'} backTo="/orders" right={<button class="ib pane" aria-label="مساعدة" onClick={() => go(`/support?order=${id}`)}><LifeBuoy size={20} /></button>}><Load q={q}>{o => {
    const live = isActive(o.status); const c = o.captain; const p = !c ? null : pos ?? (c.lat != null ? { lat: c.lat, lng: c.lng! } : null); const moving = o.status === 'OnTheWay' || o.status === 'Arrived'; const eta = o.createdAt + o.etaMinutes * 60000
    return <div class="stack">
      {live && <MapView height={268} fitKey={`${o.status}-${!!p}`} pins={[{ id: 'r', lat: o.restaurantLat, lng: o.restaurantLng, icon: o.restaurantIcon }, { id: 'h', lat: o.lat, lng: o.lng, icon: 'home' }, ...(p ? [{ id: 'c', lat: p.lat, lng: p.lng, icon: c?.vehicle === 'car' ? 'car' : c?.vehicle === 'bicycle' ? 'bicycle' : 'scooter' }] : [])]} line={p && moving ? [[p.lat, p.lng], [o.lat, o.lng]] : [[o.restaurantLat, o.restaurantLng], [o.lat, o.lng]]} />}
      <div class="card stack" style={{ marginTop: live ? -34 : 0, position: 'relative', zIndex: 2, borderRadius: 28, padding: 18, backgroundColor: 'var(--solid)' }}><div><h2>{SAY[o.status]}</h2>{live ? <p class="mut sm">{eta > Date.now() ? <>الوصول المتوقع <span class="b" style="color:rgb(var(--k))">{time(eta)}</span></> : 'يستغرق وقتًا أطول من المتوقع، نتابع طلبك'}</p> : <p class="mut sm">{o.status === 'Cancelled' ? o.cancelReason || when(o.cancelledAt!) : `سُلّم ${when(o.deliveredAt!)}`}{o.status === 'Cancelled' && o.payment === 'Wallet' && '، وعاد المبلغ إلى محفظتك'}</p>}</div>{o.status !== 'Cancelled' && <Thread status={o.status} />}
        {o.status === 'Delivered' && (o.review ? <div class="row"><Stars n={o.review.foodStars} size={20} /><span class="mut sm clip">{o.review.comment}</span></div> : <Btn full onClick={() => setRate(true)}>قيّم طلبك</Btn>)}</div>
      {live && c && <div class="card row">{c.avatarUrl ? <Avatar u={c.avatarUrl} name={c.name} size={62} /> : <Food icon={c.vehicle === 'car' ? 'car' : c.vehicle === 'bicycle' ? 'bicycle' : 'scooter'} size={44} well />}<span class="grow"><h3>{c.name}</h3><span class="mut sm row" style="gap:8px">{VEHICLE[c.vehicle]} {c.plateNo}</span><Rate v={c.ratingCount ? c.ratingSum / c.ratingCount : 0} /></span><button class="ib well acc" aria-label="محادثة" onClick={() => go(`/chat/${id}`)}><MessageCircle size={20} /></button><button class="ib well acc" aria-label="اتصال" onClick={() => call(c.phone)}><Phone size={20} /></button></div>}
      {live && o.deliveryPin && c && <div class="card row between"><span><h3>رمز التسليم</h3><span class="mut sm">أعطه للكابتن بعد استلام طلبك</span></span><span class="num ltr acc" style="font-size:28px;letter-spacing:5px">{o.deliveryPin}</span></div>}
      <div class="card flush"><div class="list">{o.items.map(i => <div key={i.id}><Food icon={i.icon} img={i.imageUrl} size={42} /><span class="grow"><span class="b">{i.qty}× {i.name}</span>{(i.optionsText || i.notes) && <span class="mut xs" style="display:block">{[i.optionsText, i.notes].filter(Boolean).join('، ')}</span>}</span><Money v={i.unitPrice * i.qty} /></div>)}</div></div>
      <div class="card stack s"><Line k="الأصناف" v={<Money v={o.subtotal} />} /><Line k="التوصيل" v={<Money v={o.deliveryFee} />} />{o.serviceFee > 0 && <Line k="رسوم الخدمة" v={<Money v={o.serviceFee} />} />}{o.discount > 0 && <Line k={`خصم ${o.couponCode}`} v={<span class="ok"><Money v={-o.discount} /></span>} />}{o.tip > 0 && <Line k="الإكرامية" v={<Money v={o.tip} />} />}<hr class="line" style="margin:6px 0" /><Line strong k={o.payment === 'Cash' ? 'الإجمالي نقدًا' : 'مدفوع من المحفظة'} v={<Money v={o.total} />} /></div>
      <div class="card sm"><span class="b">التوصيل إلى</span><p class="mut">{o.addressLine}{o.addressDetails && '، ' + o.addressDetails}</p>{o.notes && <p class="mut">ملاحظة: {o.notes}</p>}</div>
      {o.status === 'Placed' && <Btn full kind="danger" busy={busy} onClick={cancel}>إلغاء الطلب</Btn>}{!live && <Btn full kind="" busy={busy} onClick={() => run(() => reorder(o))}><RotateCcw size={18} />إعادة الطلب</Btn>}
      {rate && <RateSheet o={o} close={() => setRate(false)} done={() => { setRate(false); q.reload(); toast(`شكرًا ${me().name.split(' ')[0]}، وصل تقييمك`) }} />}</div>
  }}</Load></Page>
}
function RateSheet({ o, close, done }: { o: OrderFull; close: () => void; done: () => void }) {
  const [f, setF] = useState(0); const [c, setC] = useState(0); const [t, setT] = useState(''); const [busy, run] = useBusy()
  return <Sheet title="تقييم الطلب" close={close} foot={<Btn full busy={busy} disabled={!f} onClick={() => run(async () => { await post(`/orders/${o.id}/review`, { foodStars: f, captainStars: c, comment: t }); haptic(); done() })}>إرسال التقييم</Btn>}><div class="stack l"><div class="stack c"><h3>الطعام من {o.restaurantName}</h3><span><Stars n={f} set={setF} size={38} /></span></div>{o.captainName && <div class="stack c"><h3>التوصيل مع {o.captainName}</h3><span><Stars n={c} set={setC} size={38} /></span></div>}<In v={t} set={setT} placeholder="ما الذي أعجبك؟ وما الذي نحسّنه؟" maxLength={500} aria-label="تعليق" /></div></Sheet>
}
