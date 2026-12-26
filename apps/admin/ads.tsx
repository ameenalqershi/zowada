import { useEffect, useState } from 'preact/hooks'
import { Eye, MousePointerClick, Plus, Trash2 } from 'lucide-preact'
import { config, date, del, post, session, toast, useBusy, useData } from '@shared/core'
import { ask, Btn, Empty, Field, In, Load, Page, Seg, Sheet, Tag } from '@shared/ui'
import { Ad, AdCard, LibraryGrid, PhotoField, SaveBtn } from '@shared/media'
import { isAdmin, role } from './home'
import { CheckRow, Colors, COLORS, IconPick, NumIn, Rest } from './restaurants'

interface Row extends Ad { layout: 'icon' | 'photo' | 'full'; sort: number; isActive: boolean; startsAt: number; endsAt: number; status: 'Approved' | 'Pending' | 'Rejected'; rejectReason?: string; ownerId?: number | null; ownerName?: string; views: number; clicks: number }
const state = (b: Row): [string, string] => { const n = Date.now(); return b.status === 'Pending' ? ['بانتظار الموافقة', 'warn'] : b.status === 'Rejected' ? ['مرفوض', 'bad'] : !b.isActive ? ['متوقف', ''] : b.endsAt && b.endsAt < n ? ['انتهى', ''] : b.startsAt > n ? [`يبدأ ${date(b.startsAt)}`, 'acc'] : ['ظاهر الآن', 'ok'] }

export function Banners() {
  const q = useData<Row[]>('/admin/banners', ['notify']); const [b, set] = useState<Row | null>(null); const [, run] = useBusy(); const mgr = role() === 'Manager'; const can = mgr || isAdmin()
  const blank = (): Row => ({ id: 0, title: '', subtitle: '', icon: 'gift', color: COLORS[0], layout: 'photo', imageUrl: null, restaurantId: mgr ? session.value!.user.restaurantId : null, sort: (q.data?.length ?? 0) + 1, isActive: true, startsAt: 0, endsAt: 0, status: 'Approved', views: 0, clicks: 0 })
  const review = (x: Row, approve: boolean) => run(async () => { const reason = approve ? '' : await ask({ title: 'رفض الإعلان؟', text: `يصل السبب إلى ${x.ownerName ?? 'المطعم'} ليعدّله ويرسله من جديد`, yes: 'رفض', danger: true, reason: 'سبب الرفض' }); if (reason === null) return; await post(`/admin/banners/${x.id}/review`, { approve, reason }); await q.reload(); toast(approve ? 'اعتُمد الإعلان ويظهر الآن' : 'رُفض الإعلان') })
  return <Page title={mgr ? 'إعلانات المطعم' : 'الإعلانات'} backTo="/more" right={can && <button class="ib pane acc" aria-label="إعلان جديد" onClick={() => set(blank())}><Plus size={21} /></button>}><Load q={q}>{d => d.length ? <div class="cols stack l">{d.map(x => { const [t, tone] = state(x); return <div key={x.id} class="card stack" style="padding:10px 10px 14px;border-radius:32px"><div style={{ opacity: tone === 'ok' || tone === 'warn' ? 1 : .6 }}><AdCard a={x} onClick={can ? () => set(x) : undefined} /></div>
      <div class="row between" style="padding:0 8px"><Tag tone={tone}>{t}</Tag><span class="row sm mut" style="gap:14px"><span class="row" style="gap:5px" aria-label="مرات الظهور"><Eye size={16} /><span class="num">{x.views}</span></span><span class="row" style="gap:5px" aria-label="النقرات"><MousePointerClick size={16} /><span class="num">{x.clicks}</span></span>{x.views > 0 && <span class="num">{(x.clicks / x.views * 100).toFixed(1)}%</span>}</span></div>
      {x.ownerName && !mgr && <span class="mut sm" style="padding:0 8px">من {x.ownerName}</span>}{x.status === 'Rejected' && <p class="bad sm" style="padding:0 8px">السبب: {x.rejectReason}</p>}
      {x.status === 'Pending' && isAdmin() && <div class="grid2"><Btn small onClick={() => review(x, true)}>اعتماد ونشر</Btn><Btn small kind="danger" onClick={() => review(x, false)}>رفض</Btn></div>}
      {x.status === 'Approved' && can && <div style="padding:0 8px"><CheckRow t="ظاهر للعملاء" on={x.isActive} set={v => run(async () => { await post(`/admin/banners/${x.id}/active`, { isActive: v }); await q.reload() })} /></div>}</div> })}</div> : <Empty icon="gift" title="لا إعلانات بعد" text={mgr ? 'صمّم إعلانك وأرسله، ويظهر أعلى الشاشة الرئيسية للعملاء بعد الموافقة' : 'تظهر الإعلانات أعلى الشاشة الرئيسية للعميل'} action={can ? 'تصميم إعلان' : undefined} to={() => set(blank())} />}</Load>
    {b && <Editor b={b} close={() => set(null)} done={() => { set(null); q.reload() }} />}</Page>
}

function Editor({ b, close, done }: { b: Row; close: () => void; done: () => void }) {
  const [x, set] = useState(b); const [busy, run] = useBusy(); const up = (p: Partial<Row>) => set(v => ({ ...v, ...p })); const mgr = role() === 'Manager'; const rs = useData<Rest[]>(mgr ? null : '/admin/restaurants'); const off = config.value.utcOffsetMinutes * 60000
  const iso = (t: number) => t ? new Date(t + off).toISOString().slice(0, 10) : ''; const day = (v: string, end: boolean) => v ? Date.parse(v) - off + (end ? 864e5 - 1000 : 0) : 0
  const problem = !x.title.trim() ? 'اكتب عنوان الإعلان' : x.layout !== 'icon' && !x.imageUrl ? 'أضف صورة الإعلان' : x.endsAt && x.endsAt <= x.startsAt ? 'راجع تاريخ الانتهاء' : ''
  return <Sheet title={b.id ? 'تعديل الإعلان' : 'إعلان جديد'} close={close} foot={<div class="row"><span class="grow"><SaveBtn busy={busy} disabled={!!problem} onClick={() => run(async () => { await post('/admin/banners', x); toast(mgr ? 'أُرسل الإعلان للموافقة' : 'حُفظ الإعلان'); done() })}>{problem || (mgr ? 'إرسال للموافقة' : 'حفظ الإعلان')}</SaveBtn></span>{b.id > 0 && <Btn kind="danger" onClick={async () => { if (await ask({ title: 'حذف الإعلان؟', yes: 'حذف', danger: true }) !== null) run(async () => { await del(`/admin/banners/${b.id}`); done() }) }}><Trash2 size={18} /></Btn>}</div>}><div class="stack">
    <div class="live"><span class="mut xs">كما يراه العميل</span><AdCard a={x} /></div>
    <Seg value={x.layout} set={layout => up({ layout })} items={[['photo', 'صورة ونص'], ['full', 'تصميم جاهز'], ['icon', 'لون وأيقونة']]} />
    {x.layout === 'full' && <p class="mut sm">ارفع تصميمك كاملًا بنصوصه، ويظهر كما هو. العنوان يُستخدم لقارئ الشاشة والتقارير.</p>}
    {x.layout !== 'icon' && <PhotoField kind="banner" label="صورة الإعلان" restaurantId={mgr ? undefined : x.ownerId ?? undefined} v={x.imageUrl} set={imageUrl => up({ imageUrl })} />}
    <Field label="العنوان"><In v={x.title} set={title => up({ title })} maxLength={50} placeholder="عرض نهاية الأسبوع" /></Field>{x.layout !== 'full' && <Field label="النص"><In v={x.subtitle} set={subtitle => up({ subtitle })} maxLength={100} placeholder="اختياري" /></Field>}
    {x.layout !== 'full' && <Field label="لون الخلفية والتظليل"><Colors v={x.color} set={color => up({ color })} /></Field>}{x.layout === 'icon' && <IconPick v={x.icon} set={icon => up({ icon })} />}
    <div class="grid2"><Field label="يبدأ" hint="فارغ يعني الآن"><input class="in ltr" type="date" value={iso(x.startsAt)} onInput={e => up({ startsAt: day((e.target as HTMLInputElement).value, false) })} /></Field><Field label="ينتهي" hint="فارغ يعني مستمر"><input class="in ltr" type="date" value={iso(x.endsAt)} onInput={e => up({ endsAt: day((e.target as HTMLInputElement).value, true) })} /></Field></div>
    {!mgr && <><Field label="عند الضغط يفتح"><select class="in" value={x.restaurantId ?? 0} onChange={e => up({ restaurantId: +(e.target as HTMLSelectElement).value || null })}><option value={0}>صفحة الكوبونات</option>{rs.data?.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}</select></Field><div class="grid2"><Field label="رمز كوبون يظهر"><In v={x.couponCode ?? ''} set={couponCode => up({ couponCode: couponCode.toUpperCase() })} dir="ltr" maxLength={20} placeholder="اختياري" /></Field><Field label="الترتيب"><NumIn v={x.sort} set={sort => up({ sort })} /></Field></div></>}
    {mgr && b.id > 0 && b.status === 'Approved' && <p class="warn sm b">أي تعديل يُخفي الإعلان حتى توافق الإدارة عليه من جديد</p>}</div></Sheet>
}

export function MediaPage() {
  const mgr = role() === 'Manager'; const rs = useData<Rest[]>('/admin/restaurants'); const [r, setR] = useState(0)
  useEffect(() => { if (mgr) setR(session.value!.user.restaurantId!) }, [])
  return <Page title="مكتبة الصور" backTo="/more"><div class="stack">{!mgr && <select class="in" aria-label="المطعم" value={r} onChange={e => setR(+(e.target as HTMLSelectElement).value)}><option value={0}>كل المطاعم</option>{rs.data?.map(x => <option key={x.id} value={x.id}>{x.name}</option>)}</select>}<LibraryGrid key={r} restaurantId={r || undefined} /></div></Page>
}
