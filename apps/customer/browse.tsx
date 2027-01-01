import { useEffect, useRef, useState } from 'preact/hooks'
import { ArrowRight, ChevronDown, Clock3, Flame, Heart, MapPin, Plus, Search, SlidersHorizontal, Star } from 'lucide-preact'
import { Ad, AdCard, Pic } from '@shared/media'
import { amount, back, date, del, get, go, haptic, Item, km, LABEL, OrderRow, post, put, query, Shop, toast, useData, usePages } from '@shared/core'
import { ask, BellBtn, Btn, Empty, Food, In, Load, Money, More, Page, Rate, Seg, Sheet, Skel, Step, Tag, Thread, tint } from '@shared/ui'
import { add, address, addresses, at, cart, choose, count, lineOf, priceOf, total } from './state'

interface Dish { id: number; restaurantId: number; name: string; price: number; oldPrice: number; icon: string; imageUrl?: string; restaurantName: string }
interface HomeData { categories: { id: number; name: string; icon: string }[]; banners: Ad[]; restaurants: Shop[]; popular: Dish[] }

export async function favorite(r: Shop, done: (on: boolean) => void) { haptic(); try { await (r.isFavorite ? del : put)(`/favorites/${r.id}`); done(!r.isFavorite) } catch (e: any) { toast(e.message, 'bad') } }

export const LogoBox = ({ r, size = 60 }: { r: { icon: string; color: string; imageUrl?: string }; size?: number }) => <span class="logo" style={{ width: size, height: size, borderRadius: size * .32, background: r.color }}>{r.imageUrl ? <Pic u={r.imageUrl} /> : <Food icon={r.icon} size={size * .74} />}</span>
export function ShopCard({ r, wide }: { r: Shop; wide?: boolean }) {
  const off = !r.isOpen || !r.inRange
  return <button class={'card shop tap' + (off ? ' off' : '')} style={wide ? { width: 'min(78vw, 310px)' } : undefined} onClick={() => go(`/restaurant/${r.id}`)}>
    <span class="cv" style={{ background: `radial-gradient(circle at 30% 40%, ${r.color}aa, ${r.color})` }}>{r.coverUrl ? <Pic u={r.coverUrl} /> : <span style="position:absolute;inset-inline-end:8%;top:12%"><Food icon={r.icon} size={120} /></span>}</span>
    <span class="cv" style="position:absolute;inset:0 0 auto;overflow:visible;background:none"><span class="lg"><LogoBox r={r} /></span>{!r.isOpen ? <span class="on-pic" style="top:12px;inset-inline-start:12px">مغلق الآن</span> : !r.inRange ? <span class="on-pic" style="top:12px;inset-inline-start:12px">خارج نطاق عنوانك</span> : <span class="on-pic" style="bottom:12px;inset-inline-end:12px"><Clock3 size={14} />{r.etaMinutes} د</span>}{r.isFavorite && <span class="on-pic" style="top:12px;inset-inline-end:12px;padding:6px;color:#a3123a" aria-label="مفضل"><Heart size={16} fill="currentColor" /></span>}</span>
    <span class="in2"><span class="row between"><h3 class="clip" style="font-size:16.5px">{r.name}</h3><Rate v={r.rating} count={r.ratingCount} /></span><span class="mut sm clip">{r.description}</span><span class="row sm" style="gap:14px"><span>التوصيل <Money v={r.deliveryFee} /></span>{r.distanceM != null && <span class="mut">{km(r.distanceM)}</span>}</span></span>
  </button>
}
const DishCard = ({ d }: { d: Dish }) => <button class="card" style="width:158px;padding:12px" onClick={() => go(`/restaurant/${d.restaurantId}?item=${d.id}`)}>
  <span style="display:grid;place-items:center;height:104px"><Food icon={d.icon} img={d.imageUrl} size={96} /></span><h3 class="clip">{d.name}</h3><span class="mut xs clip" style="display:block">{d.restaurantName}</span>
  <span class="row between" style="margin-top:6px"><span class="b"><Money v={d.price} /></span>{d.oldPrice > 0 && <s class="xs num">{amount(d.oldPrice)}</s>}</span></button>

export function AddressSheet({ close }: { close: () => void }) {
  return <Sheet title="التوصيل إلى" close={close} foot={<Btn full kind="" onClick={() => go('/address/0')}><Plus size={18} />عنوان جديد</Btn>}><div class="list" style="margin:0 -14px">{addresses.value?.map(a => <button key={a.id} onClick={() => { choose(a.id); close() }}><Food icon={a.label === 'العمل' ? 'work' : 'home'} size={38} /><span class="grow"><span class="b">{a.label}</span><span class="mut sm clip" style="display:block">{a.line}</span></span>{address.value?.id === a.id && <Tag tone="acc">الحالي</Tag>}</button>)}</div></Sheet>
}

let seen = false
function Ads({ ads }: { ads: Ad[] }) {
  const [i, setI] = useState(0)
  useEffect(() => { if (!seen) { seen = true; post('/banners/seen', { ids: ads.map(a => a.id) }).catch(() => { }) } }, [])
  return <div><div class="hs" style="scroll-snap-type:x mandatory" onScroll={e => { const t = e.currentTarget; setI(Math.min(ads.length - 1, Math.round(Math.abs(t.scrollLeft) / (t.clientWidth * .88)))) }}>{ads.map(a => <div key={a.id} style={{ width: ads.length > 1 ? '88%' : '100%' }}><AdCard a={a} onClick={() => { post(`/banners/${a.id}/click`).catch(() => { }); a.restaurantId ? go(`/restaurant/${a.restaurantId}`) : go('/coupons') }} /></div>)}</div>{ads.length > 1 && <div class="dots" style="margin-top:2px" aria-hidden="true">{ads.map((a, k) => <i key={a.id} class={k === i ? 'on' : ''} />)}</div>}</div>
}

export function Home() {
  const ready = addresses.value !== null; const q = useData<HomeData>(ready ? `/home?${at()}` : null); const orders = useData<{ items: OrderRow[] }>('/orders?active=true', ['order'])
  const [pick, setPick] = useState(false); const now = orders.data?.items[0]
  return <Page tabs>
    <header class="top"><button class="row grow tap" onClick={() => addresses.value?.length ? setPick(true) : go('/address/0')}><span class="ib pane acc"><MapPin size={20} /></span><span class="grow"><span class="mut xs">التوصيل إلى</span><span class="row b" style="gap:4px;line-height:1.3"><span class="clip">{address.value ? address.value.label + '، ' + address.value.line : 'أضف عنوانك'}</span><ChevronDown size={16} style="flex:none" /></span></span></button><BellBtn /></header>
    <button class="card row mut" style="padding:0 16px;height:54px;border-radius:18px;margin-bottom:16px" onClick={() => go('/browse?focus=1')}><Search size={20} />ابحث عن طبق أو مطعم</button>
    {now && <button class="card stack" style="margin-bottom:18px" onClick={() => go(`/order/${now.id}`)}><span class="row between"><h3>{now.restaurantName}</h3><Tag tone="acc">{LABEL[now.status]}</Tag></span><Thread status={now.status} /></button>}
    <Load q={q} skel={<Skel n={4} h={180} />}>{d => <div class="stack l">
      {d.banners.length > 0 && <Ads ads={d.banners} />}
      <div class="hs" style="gap:8px">{d.categories.map(c => <button key={c.id} class="tap c" style="width:76px" onClick={() => go(`/browse?cat=${c.id}`)}><Food icon={c.icon} size={48} well="rgba(var(--g), var(--gl))" /><span class="sm" style="display:block;margin-top:5px;font-weight:500">{c.name}</span></button>)}</div>
      <section><h2 style="margin-bottom:8px">الأكثر طلبًا</h2><div class="hs">{d.popular.map(p => <DishCard key={p.id} d={p} />)}</div></section>
      {d.restaurants.some(r => r.isFeatured) && <section><h2 style="margin-bottom:8px">مختارات زوّادة</h2><div class="hs">{d.restaurants.filter(r => r.isFeatured).map(r => <ShopCard key={r.id} r={r} wide />)}</div></section>}
      <section class="stack"><div class="row between"><h2>مطاعم قريبة</h2><button class="acc sm b" style="padding:8px 0" onClick={() => go('/browse')}>عرض الكل</button></div>{[...d.restaurants].sort((a, b) => (a.distanceM ?? 0) - (b.distanceM ?? 0)).slice(0, 6).map(r => <ShopCard key={r.id} r={r} />)}</section>
    </div>}</Load>{pick && <AddressSheet close={() => setPick(false)} />}
  </Page>
}

export function Browse() {
  const [t, setT] = useState(''); const [cat, setCat] = useState(Number(query('cat')) || 0); const [sort, setSort] = useState<'best' | 'fast' | 'near' | 'fee'>('best'); const [only, setOnly] = useState(false); const [filter, setFilter] = useState(false); const [show, setShow] = useState(8); useEffect(() => setShow(8), [cat, sort, only])
  const q = useData<HomeData>(addresses.value ? `/home?${at()}` : null); const [found, setFound] = useState<{ restaurants: Shop[]; items: Dish[] } | null>(null); const inp = useRef<HTMLDivElement>(null)
  useEffect(() => { if (query('focus')) inp.current?.querySelector('input')?.focus() }, [])
  useEffect(() => { if (t.trim().length < 2) { setFound(null); return } let live = true; const h = setTimeout(() => get<any>(`/search?q=${encodeURIComponent(t)}&${at()}`).then(r => live && setFound(r)).catch(e => toast(e.message, 'bad')), 260); return () => { live = false; clearTimeout(h) } }, [t])
  const by = { best: (a: Shop, b: Shop) => b.rating - a.rating, fast: (a: Shop, b: Shop) => a.etaMinutes - b.etaMinutes, near: (a: Shop, b: Shop) => (a.distanceM ?? 0) - (b.distanceM ?? 0), fee: (a: Shop, b: Shop) => a.deliveryFee - b.deliveryFee }
  return <Page title="المطاعم" backTo="/" right={<button class={'ib pane' + (only || sort !== 'best' ? ' on' : '')} aria-label="ترتيب وتصفية" onClick={() => setFilter(true)}><SlidersHorizontal size={20} /></button>}>
    <div class="stack"><div ref={inp}><In v={t} set={setT} type="search" placeholder="سلتة، مندي، شاورما" aria-label="بحث" /></div>
      <Load q={q}>{d => found ? <>{found.items.length > 0 && <div class="card flush list">{found.items.map(i => <button key={i.id} onClick={() => go(`/restaurant/${i.restaurantId}?item=${i.id}`)}><Food icon={i.icon} img={i.imageUrl} size={48} /><span class="grow"><span class="b">{i.name}</span><span class="mut sm" style="display:block">{i.restaurantName}</span></span><Money v={i.price} /></button>)}</div>}{found.restaurants.map(r => <ShopCard key={r.id} r={r} />)}{!found.items.length && !found.restaurants.length && <Empty icon="search" title={`لا نتائج عن «${t.trim()}»`} text="جرّب اسمًا أقصر أو تصنيفًا آخر" />}</>
        : <><div class="hs"><button class={'chip' + (!cat ? ' on' : '')} onClick={() => setCat(0)}>الكل</button>{d.categories.map(c => <button key={c.id} class={'chip' + (cat === c.id ? ' on' : '')} onClick={() => setCat(c.id)}>{c.name}</button>)}</div>
          {(() => { const l = d.restaurants.filter(r => (!cat || r.categoryId === cat) && (!only || (r.isOpen && r.inRange))).sort(by[sort]); return l.length ? <>{l.slice(0, show).map(r => <ShopCard key={r.id} r={r} />)}{l.length > show && <Btn full kind="" onClick={() => setShow(show + 8)}>عرض المزيد ({l.length - show})</Btn>}</> : <Empty icon="shop" title="لا مطاعم هنا الآن" text="غيّر التصنيف أو أزل التصفية" /> })()}</>}</Load></div>
    {filter && <Sheet title="ترتيب وتصفية" close={() => setFilter(false)} foot={<Btn full onClick={() => setFilter(false)}>عرض المطاعم</Btn>}><div class="stack"><Seg value={sort} set={setSort} items={[['best', 'الأعلى تقييمًا'], ['fast', 'الأسرع'], ['near', 'الأقرب'], ['fee', 'أقل رسومًا']]} /><button class={'chip' + (only ? ' on' : '')} style="justify-self:start" onClick={() => setOnly(!only)}>المفتوح والمتاح لعنواني فقط</button></div></Sheet>}
  </Page>
}

function Slides({ images }: { images: string[] }) {
  const [n, setN] = useState(0)
  return <div style="margin-top:4px"><div class="slides" onScroll={e => setN(Math.round(Math.abs(e.currentTarget.scrollLeft) / e.currentTarget.clientWidth))}>{images.map(u => <div key={u} class="fr"><Pic u={u} /></div>)}</div>{images.length > 1 && <div class="dots" aria-label={`صورة ${n + 1} من ${images.length}`}>{images.map((u, k) => <i key={u} class={k === n ? 'on' : ''} />)}</div>}</div>
}
function ItemSheet({ i, shop, close }: { i: Item; shop: Shop; close: () => void }) {
  const [n, setN] = useState(1); const [notes, setNotes] = useState(''); const [ids, setIds] = useState<string[]>(i.options.filter(g => g.min === 1 && g.max === 1).map(g => g.choices[0].id))
  const missing = i.options.find(g => g.choices.filter(c => ids.includes(c.id)).length < g.min)
  const toggle = (g: Item['options'][0], id: string) => { haptic(); const inG = g.choices.map(c => c.id); const cur = ids.filter(x => inG.includes(x)); if (g.max === 1) setIds([...ids.filter(x => !inG.includes(x)), ...(cur.includes(id) && g.min === 0 ? [] : [id])]); else if (ids.includes(id)) setIds(ids.filter(x => x !== id)); else if (cur.length < g.max) setIds([...ids, id]); else toast(`اختر ${g.max} كحد أقصى`, 'info') }
  const addIt = async () => {
    if (cart.value && cart.value.restaurantId !== shop.id && await ask({ title: 'بدء سلة جديدة؟', text: `في سلتك أصناف من ${cart.value.restaurantName}. الطلب الواحد من مطعم واحد.`, yes: 'سلة جديدة' }) === null) return
    add(shop.id, shop.name, lineOf(i, n, ids, notes.trim())); toast('أُضيف إلى السلة'); close()
  }
  return <Sheet close={close} foot={<div class="row"><Step n={n} set={setN} /><span class="grow"><Btn full disabled={!i.isAvailable || !shop.isOpen || !!missing} onClick={addIt}>{!i.isAvailable ? 'غير متوفر الآن' : !shop.isOpen ? 'المطعم مغلق' : missing ? `اختر ${missing.name}` : <>إضافة <Money v={priceOf(i, ids) * n} /></>}</Btn></span></div>}>
    <div class="stack l">{i.images.length ? <Slides images={i.images} /> : <div class="stage" style={{ '--c': shop.color } as any}><Food icon={i.icon} size={176} /></div>}<div class="stack s"><div class="row between"><h1>{i.name}</h1><span class="acc" style="font-size:19px"><Money v={i.price} /></span></div><p class="mut">{i.description}</p><span class="row sm">{i.calories > 0 && <Tag><Flame size={13} />{i.calories} سعرة</Tag>}{i.oldPrice > 0 && <Tag tone="acc">كان <s>{amount(i.oldPrice)}</s></Tag>}</span></div>
      {i.options.map(g => <div key={g.id} class="stack s"><div class="row between"><h3>{g.name}</h3><span class="mut xs">{g.min > 0 ? 'مطلوب' : `اختياري، حتى ${g.max}`}</span></div><div class="row wrap" style="gap:8px">{g.choices.map(c => <button key={c.id} class={'chip' + (ids.includes(c.id) ? ' on' : '')} style="min-height:44px" aria-pressed={ids.includes(c.id)} onClick={() => toggle(g, c.id)}>{c.name}{c.price > 0 && <span class="num xs">+{amount(c.price)}</span>}</button>)}</div></div>)}
      <In v={notes} set={setNotes} placeholder="ملاحظة للمطبخ: بدون بصل مثلًا" maxLength={200} aria-label="ملاحظة" /></div>
  </Sheet>
}

function ShopReviews({ id }: { id: number }) {
  const q = usePages<{ id: number; foodStars: number; comment: string; createdAt: number; name: string }>(`/restaurants/${id}/reviews`)
  return <><Load q={q}>{d => d.length ? <div class="card flush list">{d.map(v => <div key={v.id}><span class="grow stack s"><span class="row between"><span class="b">{v.name}</span><Rate v={v.foodStars} /></span><span class="mut sm">{v.comment}</span><span class="mut xs">{date(v.createdAt)}</span></span></div>)}</div> : <Empty icon="star" title="لا تقييمات مكتوبة بعد" text="اطلب وكن أول من يكتب رأيه" />}</Load><More q={q} /></>
}
export function Restaurant({ id }: { id: number }) {
  const q = useData<{ restaurant: Shop; address: string; sections: { id: number; name: string }[]; items: Item[]}>(addresses.value ? `/restaurants/${id}?${at()}` : null)
  const [item, setItem] = useState<Item | null>(null); const [tab, setTab] = useState<'menu' | 'reviews'>('menu'); const sec = useRef<Record<number, HTMLElement | null>>({})
  useEffect(() => { const w = Number(query('item')); const f = q.data?.items.find(i => i.id === w); if (f) setItem(f) }, [q.data?.restaurant.id])
  const mine = cart.value?.restaurantId === id && count.value > 0; const [cur, setCur] = useState(0); const root = useRef<HTMLDivElement>(null)
  const spy = () => { const top = root.current!.closest('.page')!.getBoundingClientRect().top + 130; let c = 0; for (const s of q.data!.sections) if ((sec.current[s.id]?.getBoundingClientRect().top ?? 1e9) <= top) c = s.id; const pg = root.current!.closest('.page')!; const l = q.data!.sections.filter(s => sec.current[s.id]); if (c && l.length && pg.scrollTop + pg.clientHeight >= pg.scrollHeight - 4) c = l[l.length - 1].id; if (c !== cur) setCur(c) }
  useEffect(() => { const p = root.current?.closest('.page'); if (!p) return; p.addEventListener('scroll', spy, { passive: true }); return () => p.removeEventListener('scroll', spy) })
  return <><Page dock={mine}><Load q={q} skel={<div style="padding-top:60px"><Skel n={4} h={130} /></div>}>{d => { const r = d.restaurant; const hot = d.items.filter(i => i.isPopular && i.isAvailable); return <div ref={root}>
      <span class="bleed" style={{ background: `radial-gradient(circle at 50% 40%, ${r.color}99, ${r.color})` }}>{r.coverUrl ? <Pic u={r.coverUrl} /> : <span style="position:absolute;inset:0;display:grid;place-items:center"><Food icon={r.icon} size={150} /></span>}</span>
      <div class="over"><button class="ib" aria-label="رجوع" onClick={() => back('/')}><ArrowRight size={21} /></button><button class="ib" aria-label="مفضلة" aria-pressed={r.isFavorite} style={r.isFavorite ? { color: '#a3123a' } : undefined} onClick={() => favorite(r, on => q.setData({ ...d, restaurant: { ...r, isFavorite: on } }))}><Heart size={20} fill={r.isFavorite ? 'currentColor' : 'none'} /></button></div>
      <div class="stack"><div class="card" style="margin-top:-44px;padding:16px 18px;position:relative;z-index:3;border-radius:28px;background-color:var(--solid)"><div class="row t" style="gap:14px"><span style="margin-top:-40px"><LogoBox r={r} size={82} /></span><span class="grow"><h1 class="clip">{r.name}</h1></span></div><p class="mut sm" style="margin:8px 0 14px">{r.description}</p>
        <div class="grid3 sm c"><span class="well" style="padding:9px 4px"><span class="row" style="gap:4px"><Star size={15} fill="#e79a1f" stroke="#e79a1f" /><span class="num">{r.rating ? r.rating.toFixed(1) : 'جديد'}</span></span><span class="mut xs">{r.ratingCount} تقييم</span></span><span class="well" style="padding:9px 4px"><span class="num">{r.etaMinutes} د</span><span class="mut xs">حتى بابك</span></span><span class="well" style="padding:9px 4px"><Money v={r.deliveryFee} /><span class="mut xs">التوصيل</span></span></div>
        {!r.isOpen ? <p class="bad b sm c" style="margin-top:12px">مغلق الآن، يمكنك تصفح القائمة</p> : !r.inRange ? <p class="warn b sm c" style="margin-top:12px">خارج نطاق عنوانك الحالي</p> : r.minOrder > 0 && <p class="mut xs c" style="margin-top:12px">الحد الأدنى للطلب <Money v={r.minOrder} /></p>}</div>
      <Seg value={tab} set={setTab} items={[['menu', 'القائمة'], ['reviews', 'التقييمات']]} />
      {tab === 'menu' ? <>{hot.length > 1 && <section><h2 style="margin-bottom:8px">يحبها الزبائن</h2><div class="hs">{hot.map(i => <button key={i.id} class="card" style="width:168px;padding:0;overflow:hidden" onClick={() => setItem(i)}><span style={{ display: 'grid', placeItems: 'center', height: 124, position: 'relative', background: tint(r.color, .13) }}>{i.imageUrl ? <Pic u={i.imageUrl} /> : <Food icon={i.icon} size={98} />}</span><span class="stack s" style="padding:10px 13px 13px;gap:2px"><h3 class="clip">{i.name}</h3><span class="b"><Money v={i.price} /></span></span></button>)}</div></section>}
        {d.sections.length > 1 && <div class={'sticky' + (cur ? ' pane' : '')}><div class="hs">{d.sections.map(s => <button key={s.id} class={'chip' + (cur === s.id ? ' on' : '')} onClick={() => sec.current[s.id]?.scrollIntoView({ behavior: 'smooth', block: 'start' })}>{s.name}</button>)}</div></div>}
        {d.sections.map(s => { const l = d.items.filter(i => i.sectionId === s.id); return l.length > 0 && <section key={s.id} ref={e => { sec.current[s.id] = e }} class="stack" style="scroll-margin-top:calc(var(--sat) + 68px);margin-bottom:10px"><h2>{s.name}</h2>{l.map(i => <button key={i.id} class="card row" style={{ opacity: i.isAvailable ? 1 : .55, gap: 14, padding: 12 }} onClick={() => setItem(i)}><span class="grow stack s"><h3>{i.name}</h3><span class="mut sm clip2">{i.description}</span><span class="row"><span class="b"><Money v={i.price} /></span>{i.oldPrice > 0 && <s class="xs num">{amount(i.oldPrice)}</s>}{!i.isAvailable && <Tag tone="bad">نفد</Tag>}</span></span><span style="position:relative;flex:none"><span class="well" style={{ width: 106, height: 98, position: 'relative', overflow: 'hidden', background: tint(r.color, .12) }}>{i.imageUrl ? <Pic u={i.imageUrl} /> : <Food icon={i.icon} size={82} />}</span>{i.isAvailable && r.isOpen && <span class="logo" style="position:absolute;bottom:-5px;inset-inline-start:-7px;width:32px;height:32px;border-radius:12px;background:rgb(var(--a));color:var(--on)" aria-hidden="true"><Plus size={18} /></span>}</span></button>)}</section> })}</>
        : <ShopReviews id={id} />}
    </div></div> }}</Load></Page>
    {mine && <div class="dockbar pane"><Btn full onClick={() => go('/cart')}><span class="grow" style="text-align:start">عرض السلة ({count.value})</span><Money v={total.value} /></Btn></div>}
    {item && q.data && <ItemSheet i={item} shop={q.data.restaurant} close={() => setItem(null)} />}</>
}
