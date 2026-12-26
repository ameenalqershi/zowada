import { useEffect, useState } from 'preact/hooks'
import { Heart, LifeBuoy, LogOut, MapPin, Pencil, Phone, Plus, Server, TicketPercent, Trash2, WalletMinimal } from 'lucide-preact'
import { call, config, date, del, go, post, put, session, setSession, setUser, Shop, signOut, store, toast, useBusy, useData, when } from '@shared/core'
import { ask, Btn, canChangeServer, changeServer, Empty, Field, Food, Go, In, Load, Logo, Money, Page, PickPoint, Seg, Sheet, Tag, ThemeRow } from '@shared/ui'
import { Avatar, AvatarEdit } from '@shared/avatar'
import { Addr, addresses, at, choose, loadAddresses } from './state'
import { ShopCard } from './browse'

export function Login() {
  const [step, setStep] = useState<'phone' | 'code' | 'name'>('phone'); const [phone, setPhone] = useState(''); const [code, setCode] = useState(''); const [name, setName] = useState(''); const [dev, setDev] = useState(''); const [wait, setWait] = useState(0); const [busy, run] = useBusy()
  useEffect(() => { if (wait > 0) { const t = setTimeout(() => setWait(wait - 1), 1000); return () => clearTimeout(t) } }, [wait])
  const send = () => run(async () => { const r = await post('/auth/otp', { phone }); setDev(r.devCode ?? ''); setCode(''); setStep('code'); setWait(30) })
  const verify = (c = code) => run(async () => { const r = await post('/auth/otp/verify', { phone, code: c, name: name || null }); if (r.needsName) setStep('name'); else setSession(r) })
  return <div class="page"><div style="min-height:100%;display:flex;flex-direction:column">
    <div class="grow" style="position:relative;min-height:300px"><div style="position:absolute;inset:0;display:grid;place-items:center"><div style="position:relative;width:290px;height:270px"><span style="position:absolute;inset:20px 28px 16px;border-radius:50% 50% 46% 46%" class="card" /><span style="position:absolute;left:84px;top:66px"><Food icon="burger" size={128} /></span><span style="position:absolute;left:2px;top:112px"><Food icon="wrap" size={92} /></span><span style="position:absolute;right:0;top:104px"><Food icon="curry" size={94} /></span><span style="position:absolute;left:52px;top:8px"><Food icon="iced" size={70} /></span><span style="position:absolute;right:46px;top:12px"><Food icon="cake" size={70} /></span></div></div></div>
    <div class="stack l" style="padding-bottom:18px"><div><div class="row"><Logo size={44} /><h1 style="font-size:32px">{config.value.appName}</h1></div><p class="mut" style="font-size:16px;margin-top:6px">أكلك المفضل، مربوط بعناية، وعلى الطريق إليك</p></div>
      <form class="card stack" style="padding:18px;border-radius:28px" onSubmit={e => { e.preventDefault(); step === 'phone' ? send() : verify() }}>
        {step === 'phone' && <><Field label="رقم الجوال"><In v={phone} set={setPhone} type="tel" inputMode="tel" dir="ltr" autocomplete="tel" placeholder="05XXXXXXXX" /></Field><Btn full type="submit" busy={busy} disabled={phone.replace(/\D/g, '').length < 8}>إرسال رمز الدخول</Btn></>}
        {step === 'code' && <><Field label={`الرمز المرسل إلى ${phone}`}><In v={code} set={v => { const d = v.replace(/[٠-٩]/g, x => String(x.charCodeAt(0) - 1632)).replace(/\D/g, '').slice(0, 4); setCode(d); if (d.length === 4) verify(d) }} inputMode="numeric" autocomplete="one-time-code" dir="ltr" style="text-align:center;font:600 26px var(--display);letter-spacing:12px" /></Field>{dev && <button type="button" class="tag warn" style="justify-self:center;padding:6px 14px" onClick={() => { setCode(dev); verify(dev) }}>وضع التجربة، الرمز {dev}</button>}<Btn full type="submit" busy={busy} disabled={code.length < 4}>دخول</Btn><div class="row between sm"><button type="button" class="mut" style="padding:8px 0" onClick={() => setStep('phone')}>تغيير الرقم</button><button type="button" class={wait ? 'mut' : 'acc b'} style="padding:8px 0" disabled={wait > 0} onClick={send}>{wait ? `إعادة الإرسال بعد ${wait} ث` : 'إعادة الإرسال'}</button></div></>}
        {step === 'name' && <><Field label="أهلًا بك، ما اسمك؟"><In v={name} set={setName} autocomplete="name" maxLength={60} placeholder="الاسم كما تحب أن نناديك" /></Field><Btn full type="submit" busy={busy} disabled={name.trim().length < 2}>إنشاء الحساب</Btn></>}
      </form>{canChangeServer && <button class="mut sm c" onClick={changeServer}>تغيير عنوان الخادم</button>}</div></div></div>
}

export function Account() {
  const u = session.value!.user; const [edit, setEdit] = useState(false); const [n, setN] = useState(u.name); const [busy, run] = useBusy(); const w = useData<{ balance: number }>('/wallet')
  return <Page tabs title="حسابي"><div class="stack">
    <div class="card row" style="padding:18px"><Avatar u={u.avatarUrl} name={u.name} size={62} /><span class="grow"><h2>{u.name}</h2><span class="mut ltr">{u.phone}</span></span><button class="ib" aria-label="تعديل الحساب" onClick={() => setEdit(true)}><Pencil size={19} /></button></div>
    <button class="hero row tap" onClick={() => go('/wallet')}><span class="well" style="width:46px;height:46px"><WalletMinimal size={23} /></span><span class="grow"><span class="mut sm" style="display:block">رصيد المحفظة</span></span><span style="font-size:27px">{w.data && <Money v={w.data.balance} />}</span></button>
    <div class="card flush list"><Go icon={<MapPin size={20} />} title="عناويني" onClick={() => go('/addresses')} /><Go icon={<Heart size={20} />} title="المطاعم المفضلة" onClick={() => go('/favorites')} /><Go icon={<TicketPercent size={20} />} title="الكوبونات" onClick={() => go('/coupons')} /></div>
    <div class="card flush list"><Go icon={<LifeBuoy size={20} />} title="الدعم" onClick={() => go('/support')} />{config.value.supportPhone && <Go icon={<Phone size={20} />} title="اتصل بنا" sub={<span class="ltr">{config.value.supportPhone}</span>} onClick={() => call(config.value.supportPhone)} />}<ThemeRow />{canChangeServer && <Go icon={<Server size={20} />} title="تغيير عنوان الخادم" onClick={changeServer} />}</div>
    <div class="card flush list"><Go icon={<LogOut size={20} />} title="تسجيل الخروج" onClick={() => signOut()} /><Go icon={<Trash2 size={20} class="bad" />} title="حذف الحساب" onClick={async () => { if (await ask({ title: 'حذف الحساب نهائيًا؟', text: 'تُحذف عناوينك وبياناتك الشخصية، ويضيع رصيد المحفظة. لا يمكن التراجع.', yes: 'حذف الحساب', danger: true }) !== null) run(async () => { await del('/me'); signOut(false) }) }} /></div>
  </div>{edit && <Sheet title="حسابي" close={() => setEdit(false)} foot={<Btn full busy={busy} onClick={() => run(async () => { setUser(await put('/me', { name: n })); setEdit(false); toast('حُفظ الاسم') })}>حفظ</Btn>}><div class="stack"><AvatarEdit /><Field label="الاسم"><In v={n} set={setN} maxLength={60} /></Field></div></Sheet>}</Page>
}

export function Addresses() {
  const [, run] = useBusy()
  return <Page title="عناويني" backTo="/account"><div class="stack">{addresses.value?.length ? <div class="card flush list">{addresses.value.map(a => <div key={a.id}><Food icon={a.label === 'العمل' ? 'work' : 'home'} size={38} /><button class="grow" onClick={() => go(`/address/${a.id}`)}><span class="b">{a.label} {a.isDefault && <Tag tone="acc">الأساسي</Tag>}</span><span class="mut sm clip2">{a.line}{a.details && '، ' + a.details}</span></button><button class="ib" aria-label="حذف العنوان" onClick={async () => { if (await ask({ title: `حذف «${a.label}»؟`, yes: 'حذف', danger: true }) !== null) run(async () => { await del(`/addresses/${a.id}`); await loadAddresses() }) }}><Trash2 size={18} class="bad" /></button></div>)}</div> : <Empty icon="pin" title="لا عناوين محفوظة" text="أضف عنوانك مرة واحدة ونوصل إليه كل مرة" />}<Btn full onClick={() => go('/address/0')}><Plus size={18} />عنوان جديد</Btn></div></Page>
}

export function AddressEdit({ id }: { id: number }) {
  const old = addresses.value?.find(a => a.id === id); const [a, set] = useState<Addr>(old ?? { id: 0, label: 'البيت', line: '', details: '', lat: config.value.centerLat, lng: config.value.centerLng, isDefault: !addresses.value?.length }); const [busy, run] = useBusy()
  const [moved, setMoved] = useState(!!old); const up = (p: Partial<Addr>) => set(x => ({ ...x, ...p }))
  return <Page title={old ? 'تعديل العنوان' : 'عنوان جديد'} backTo="/addresses"><div class="stack"><PickPoint lat={a.lat} lng={a.lng} set={(lat, lng) => { up({ lat, lng }); setMoved(true) }} /><p class="mut sm">حرّك الخريطة حتى يقف الدبوس على باب المبنى</p>
    <Seg value={['البيت', 'العمل'].includes(a.label) ? a.label : 'آخر'} set={v => up({ label: v })} items={[['البيت', 'البيت'], ['العمل', 'العمل'], ['آخر', 'آخر']]} />{!['البيت', 'العمل'].includes(a.label) && <Field label="اسم العنوان"><In v={a.label} set={v => up({ label: v })} maxLength={30} /></Field>}
    <Field label="الحي والشارع"><In v={a.line} set={v => up({ line: v })} maxLength={160} placeholder="حي العليا، شارع التحلية" /></Field><Field label="المبنى والدور والشقة"><In v={a.details} set={v => up({ details: v })} maxLength={160} placeholder="اختياري" /></Field>
    <button class={'chip' + (a.isDefault ? ' on' : '')} style="justify-self:start" onClick={() => up({ isDefault: !a.isDefault })}>العنوان الأساسي</button>
    <Btn full busy={busy} disabled={!a.line.trim() || !moved} onClick={() => run(async () => { const b = { label: a.label, line: a.line, details: a.details, lat: a.lat, lng: a.lng, isDefault: a.isDefault }; const r = old ? await put(`/addresses/${id}`, b) : await post('/addresses', b); await loadAddresses(); choose(r.id); toast('حُفظ العنوان'); history.length > 1 ? history.back() : go('/', true) })}>{moved ? 'حفظ العنوان' : 'حدد الموقع على الخريطة'}</Btn></div></Page>
}

export function Wallet() {
  const q = useData<{ balance: number; items: { id: number; amount: number; note: string; createdAt: number }[] }>('/wallet', ['notify'])
  return <Page title="المحفظة" backTo="/account"><Load q={q}>{d => <div class="stack"><div class="card c" style="padding:28px;border-radius:28px"><span class="mut">رصيدك</span><div style="font-size:42px;line-height:1.4"><Money v={d.balance} /></div><p class="mut sm">تعود إليه مبالغ الطلبات الملغاة، ويُستخدم للدفع مباشرة</p></div>{d.items.length ? <div class="card flush list">{d.items.map(t => <div key={t.id}><span class="grow"><span class="b">{t.note}</span><span class="mut xs" style="display:block">{when(t.createdAt)}</span></span><span class={t.amount > 0 ? 'ok' : ''}><Money plus v={t.amount} /></span></div>)}</div> : <Empty icon="wallet" title="لا حركات بعد" />}</div>}</Load></Page>
}
export function Coupons() {
  const q = useData<{ code: string; description: string; minOrder: number; endsAt: number }[]>('/coupons')
  return <Page title="الكوبونات" backTo="/account"><Load q={q}>{d => d.length ? <div class="stack">{d.map(c => <div key={c.code} class="card row" style="padding:16px"><Food icon="ticket" size={54} /><span class="grow"><h3>{c.description}</h3><span class="mut sm">{c.minOrder > 0 && <>للطلبات من <Money v={c.minOrder} />{c.endsAt > 0 && '، '}</>}{c.endsAt > 0 && `حتى ${date(c.endsAt)}`}</span></span><Btn small onClick={() => { store.set('coupon', c.code); toast('سيُطبّق الكوبون في السلة'); go('/cart') }}>{c.code}</Btn></div>)}</div> : <Empty icon="ticket" title="لا كوبونات الآن" text="نرسل لك إشعارًا حين يتوفر عرض جديد" />}</Load></Page>
}
export function Favorites() {
  const q = useData<{ restaurants: Shop[] }>(`/home?${at()}`)
  return <Page title="المفضلة" backTo="/account"><Load q={q}>{d => { const l = d.restaurants.filter(r => r.isFavorite); return l.length ? <div class="stack">{l.map(r => <ShopCard key={r.id} r={r} />)}</div> : <Empty icon="heart" title="احفظ مطاعمك المفضلة" text="اضغط القلب في صفحة أي مطعم لتجده هنا" action="تصفح المطاعم" to={() => go('/browse')} /> }}</Load></Page>
}
