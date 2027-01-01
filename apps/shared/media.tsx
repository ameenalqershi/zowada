import { useEffect, useRef, useState } from 'preact/hooks'
import { signal } from '@preact/signals'
import { Camera, Check, Crop, ImageUp, Images, RotateCw, RefreshCcw, Star, Trash2, X, ZoomIn, ZoomOut } from 'lucide-preact'
import { ApiError, del, freshToken, haptic, media, server, thumb, toast, useBusy, usePages } from './core'
import { ask, Btn, Empty, Load, More, Sheet } from './ui'

export type Kind = 'logo' | 'cover' | 'dish' | 'banner' | 'avatar' | 'receipt'
/** One place for the shape of every picture in the platform. */
export const SPEC: Record<Kind, { w: number; h: number; small: number; name: string; round?: boolean; whole?: boolean }> = {
  logo: { w: 640, h: 640, small: 192, name: 'مربع 1:1' }, cover: { w: 1440, h: 810, small: 480, name: 'عريض 16:9' }, dish: { w: 1200, h: 900, small: 400, name: '4:3' },
  banner: { w: 1440, h: 720, small: 640, name: 'عريض 2:1' }, avatar: { w: 480, h: 480, small: 144, name: 'مربع 1:1', round: true },
  receipt: { w: 1100, h: 1400, small: 300, name: 'كما هي', whole: true },
}
/** How many pictures are on their way; forms wait for zero before saving. */
export const uploading = signal(0)

// ---------- preparing ----------
type Source = HTMLCanvasElement
interface View { s: number; x: number; y: number; r: number } // zoom over "cover", offset as a share of the frame, quarter turns
const START: View = { s: 1, x: 0, y: 0, r: 0 }

/** Opens a photo once, upright, and no larger than needed, so a 50 MP picture does not choke the phone. */
async function open(src: Blob | string): Promise<Source> {
  const im = new Image(); const url = typeof src === 'string' ? src : URL.createObjectURL(src)
  if (typeof src === 'string') im.crossOrigin = 'anonymous'
  try { im.src = url; await im.decode() } catch { throw new ApiError('تعذّر فتح هذه الصورة، جرّب JPG أو PNG', 0) } finally { if (typeof src !== 'string') URL.revokeObjectURL(url) }
  const k = Math.min(1, 2600 / Math.max(im.naturalWidth, im.naturalHeight)); const c = document.createElement('canvas'); c.width = Math.max(1, Math.round(im.naturalWidth * k)); c.height = Math.max(1, Math.round(im.naturalHeight * k)); c.getContext('2d')!.drawImage(im, 0, 0, c.width, c.height)
  if (Math.min(c.width, c.height) < 120) throw new ApiError('الصورة صغيرة جدًا، اختر صورة أوضح', 0)
  return c
}
const dims = (c: Source, r: number) => r % 2 ? [c.height, c.width] : [c.width, c.height]
const cover = (c: Source, r: number, w: number, h: number) => { const [a, b] = dims(c, r); return Math.max(w / a, h / b) }
function draw(c: Source, v: View, w: number, h: number) {
  const o = document.createElement('canvas'); o.width = w; o.height = h; const g = o.getContext('2d')!; g.imageSmoothingQuality = 'high'; g.fillStyle = '#fff'; g.fillRect(0, 0, w, h)
  const k = cover(c, v.r, w, h) * v.s; g.translate(w / 2 + v.x * w, h / 2 + v.y * h); g.rotate(v.r * Math.PI / 2); g.drawImage(c, -c.width * k / 2, -c.height * k / 2, c.width * k, c.height * k)
  return o
}
const encode = (c: HTMLCanvasElement, q: number) => new Promise<Blob>((ok, no) => c.toBlob(b => b ? ok(b) : no(new ApiError('تعذّر تجهيز الصورة', 0)), 'image/webp', q))
/** The full picture, only made smaller: for documents, where cropping could cut a number off. */
const shrink = (c: Source, max: number) => { const k = Math.min(1, max / Math.max(c.width, c.height)); const o = document.createElement('canvas'); o.width = Math.round(c.width * k); o.height = Math.round(c.height * k); o.getContext('2d')!.drawImage(c, 0, 0, o.width, o.height); return o }
async function finish(c: Source, v: View, kind: Kind) {
  const p = SPEC[kind]; if (p.whole) return { file: await encode(shrink(c, 1600), .84), small: await encode(shrink(c, 400), .8) }; const [a, b] = dims(c, v.r); const seen = Math.min(a, b * p.w / p.h) / v.s; const w = Math.round(Math.max(Math.min(p.w, seen), p.small)); const h = Math.round(w * p.h / p.w)
  const big = draw(c, v, w, h); return { file: await encode(big, .86), small: await encode(draw(c, v, p.small, Math.round(p.small * p.h / p.w)), .8) }
}

// ---------- sending ----------
/** XMLHttpRequest, because fetch cannot report how much has been sent. */
async function send(kind: Kind, f: { file: Blob; small: Blob }, restaurantId: number | undefined, progress: (sent: number, total: number) => void, stop: AbortSignal): Promise<string> {
  const token = await freshToken(); const d = new FormData(); const ext = f.file.type.split('/')[1]
  d.append('kind', kind); if (restaurantId) d.append('restaurantId', String(restaurantId)); d.append('file', f.file, 'photo.' + ext); d.append('thumb', f.small, 'thumb.' + ext)
  return new Promise((ok, no) => {
    if (stop.aborted) return no(new ApiError('', 0, 'stopped'))
    const x = new XMLHttpRequest(); x.open('POST', server.value + '/api/media'); x.setRequestHeader('Authorization', 'Bearer ' + token); x.timeout = 120000
    x.upload.onprogress = e => progress(e.loaded, e.total); stop.addEventListener('abort', () => x.abort())
    x.onload = () => { let j: any = null; try { j = JSON.parse(x.responseText) } catch { /* not json */ } x.status < 300 && j?.url ? ok(j.url) : no(new ApiError(j?.message ?? 'لم يقبل الخادم الصورة، أعد المحاولة', x.status)) }
    x.onerror = () => no(new ApiError('انقطع الاتصال أثناء الرفع', 0)); x.ontimeout = () => no(new ApiError('استغرق الرفع وقتًا طويلًا', 0)); x.onabort = () => no(new ApiError('', 0, 'stopped')); x.send(d)
  })
}
export interface Job { id: number; preview: string; stage: 'prepare' | 'send' | 'save' | 'done' | 'failed'; sent: number; total: number; error?: string; retry: () => void; cancel: () => void }
let jobId = 0
/** Runs uploads (two at a time) and exposes each one's real progress. */
export function useUploads(kind: Kind, restaurantId: number | undefined, done: (url: string) => void) {
  const [jobs, setJobs] = useState<Job[]>([]); const active = useRef(new Map<number, AbortController>()); const latest = useRef(done); latest.current = done; const queue = useRef<(() => Promise<void>)[]>([]); const running = useRef(0)
  useEffect(() => () => { queue.current = []; active.current.forEach(a => a.abort()) }, [])
  const patch = (id: number, p: Partial<Job>) => setJobs(l => l.map(j => j.id === id ? { ...j, ...p } : j)); const drop = (id: number) => setJobs(l => l.filter(j => { if (j.id === id) URL.revokeObjectURL(j.preview); return j.id !== id }))
  const pump = () => { while (running.current < 2 && queue.current.length) { running.current++; queue.current.shift()!().finally(() => { running.current--; pump() }) } }
  const add = (preview: string, make: () => Promise<{ file: Blob; small: Blob }>) => {
    const id = ++jobId; let ready: { file: Blob; small: Blob } | null = null
    const start = () => {
      const a = new AbortController(); active.current.set(id, a); uploading.value++
      queue.current.push(async () => {
        try {
          if (a.signal.aborted) return
          ready ??= await make(); if (a.signal.aborted) return
          patch(id, { stage: 'send', sent: 0, total: ready.file.size + ready.small.size })
          const url = await send(kind, ready, restaurantId, (sent, total) => patch(id, { sent, total, stage: sent >= total ? 'save' : 'send' }), a.signal)
          patch(id, { stage: 'done' }); haptic(); latest.current(url); setTimeout(() => drop(id), 650)
        } catch (e: any) { if (e.code !== 'stopped' && !a.signal.aborted) patch(id, { stage: 'failed', error: e.message }) } finally { if (active.current.delete(id)) uploading.value-- }
      }); pump()
    }
    const cancel = () => { const a = active.current.get(id); if (a) { a.abort(); if (active.current.delete(id)) uploading.value-- } drop(id) }
    setJobs(l => [...l, { id, preview, stage: 'prepare', sent: 0, total: 0, cancel, retry: () => { patch(id, { stage: 'prepare', error: undefined, sent: 0 }); start() } }]); start()
  }
  return { jobs, add, finished: jobs.every(j => j.stage === 'failed' || j.stage === 'done') }
}
const size = (b: number) => b < 1048576 ? `${Math.max(1, Math.round(b / 1024))} ك.ب` : `${(b / 1048576).toFixed(1)} م.ب`
export function Progress({ j, small }: { j: Job; small?: boolean }) {
  const p = j.stage === 'done' || j.stage === 'save' ? 1 : j.total ? j.sent / j.total : 0; const n = small ? 50 : 72, r = n / 2 - 5, len = 2 * Math.PI * r
  return <div class="up" role="progressbar" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(p * 100)} aria-label="رفع الصورة"><img src={j.preview} alt="" /><div class="veil">
    {j.stage === 'failed' ? <><b class="sm c">{small ? 'لم تُرفع' : j.error}</b><span class="row" style="gap:8px"><button type="button" class="ib rnd" aria-label="إعادة المحاولة" onClick={j.retry}><RefreshCcw size={18} /></button><button type="button" class="ib rnd" aria-label="إزالة" onClick={j.cancel}><X size={18} /></button></span></>
      : <><span class="ring" style={{ width: n, height: n }}><svg width={n} height={n}><circle cx={n / 2} cy={n / 2} r={r} /><circle class="on" cx={n / 2} cy={n / 2} r={r} stroke-dasharray={len} stroke-dashoffset={len * (1 - p)} /></svg>{j.stage === 'done' ? <Check size={small ? 22 : 30} /> : <span class="num" style={{ fontSize: small ? 13 : 18 }}>{Math.round(p * 100)}%</span>}</span>
        {!small && <span class="xs b">{j.stage === 'prepare' ? 'تجهيز الصورة' : j.stage === 'save' ? 'حفظ الصورة' : j.stage === 'done' ? 'اكتمل الرفع' : `${size(j.sent)} من ${size(j.total)}`}</span>}{j.stage !== 'done' && <button type="button" class="ib rnd x" aria-label="إلغاء الرفع" onClick={j.cancel}><X size={16} /></button>}</>}</div></div>
}

// ---------- crop ----------
export function Cropper({ src, kind, close, done }: { src: Source; kind: Kind; close: () => void; done: (v: View) => void }) {
  const p = SPEC[kind]; const box = useRef<HTMLDivElement>(null); const [w, setW] = useState(0); const [v, setV] = useState<View>(START); const [hold, setHold] = useState(false); const pts = useRef(new Map<number, { x: number; y: number }>()); const h = w * p.h / p.w; const [url] = useState(() => src.toDataURL('image/jpeg', .85))
  useEffect(() => { const f = () => setW(box.current!.clientWidth); f(); const o = new ResizeObserver(f); o.observe(box.current!); return () => o.disconnect() }, [])
  const fix = (n: View): View => { const s = Math.min(5, Math.max(1, n.s)); const k = cover(src, n.r, p.w, p.h) * s; const [a, b] = dims(src, n.r); const mx = Math.max(0, (a * k / p.w - 1) / 2), my = Math.max(0, (b * k / p.h - 1) / 2); return { s, r: n.r, x: Math.min(mx, Math.max(-mx, n.x)), y: Math.min(my, Math.max(-my, n.y)) } }
  const up = (f: (v: View) => View) => setV(x => fix(f(x))); const zoom = (d: number) => up(x => ({ ...x, s: x.s * d, x: x.x * d, y: x.y * d }))
  const k = w ? cover(src, v.r, w, h) * v.s : 0; const seen = Math.min(dims(src, v.r)[0], dims(src, v.r)[1] * p.w / p.h) / v.s
  const move = (e: PointerEvent) => {
    const m = pts.current; const was = m.get(e.pointerId); if (!was) return; const now = { x: e.clientX, y: e.clientY }
    if (m.size === 1) up(x => ({ ...x, x: x.x + (now.x - was.x) / w, y: x.y + (now.y - was.y) / h }))
    else { const other = [...m].find(([i]) => i !== e.pointerId)![1]; zoom(Math.hypot(now.x - other.x, now.y - other.y) / Math.max(1, Math.hypot(was.x - other.x, was.y - other.y))) }
    m.set(e.pointerId, now)
  }
  const end = (e: PointerEvent) => { pts.current.delete(e.pointerId); if (!pts.current.size) setHold(false) }
  return <Sheet title="ضبط الصورة" close={close} foot={<Btn full onClick={() => done(v)}><ImageUp size={19} />رفع الصورة</Btn>}><div class="stack">
    <div ref={box} class={'crop' + (hold ? ' hold' : '')} style={{ height: h || 200, borderRadius: p.round ? '50%' : 20, maxWidth: p.w === p.h ? 270 : undefined, margin: '0 auto', width: '100%' }} onPointerDown={e => { e.preventDefault(); (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId); pts.current.set(e.pointerId, { x: e.clientX, y: e.clientY }); setHold(true) }} onPointerMove={move} onPointerUp={end} onPointerCancel={end} onWheel={e => { e.preventDefault(); zoom(e.deltaY < 0 ? 1.08 : 1 / 1.08) }}>
      {w > 0 && <img src={url} alt="" draggable={false} style={{ width: src.width * k, height: src.height * k, transform: `translate(-50%, -50%) translate(${v.x * w}px, ${v.y * h}px) rotate(${v.r * 90}deg)` }} />}<i /></div>
    <div class="row"><button type="button" class="ib well" aria-label="تصغير" onClick={() => zoom(1 / 1.2)}><ZoomOut size={19} /></button><input class="range" type="range" min={1} max={5} step={.01} value={v.s} aria-label="تكبير الصورة" onInput={e => { const s = +(e.target as HTMLInputElement).value; zoom(s / v.s) }} /><button type="button" class="ib well" aria-label="تكبير" onClick={() => zoom(1.2)}><ZoomIn size={19} /></button><button type="button" class="ib well" aria-label="تدوير" onClick={() => { haptic(); up(x => ({ s: x.s, r: (x.r + 1) % 4, x: 0, y: 0 })) }}><RotateCw size={19} /></button></div>
    {seen < p.w * .5 ? <p class="warn sm b">دقة الصورة منخفضة وقد تظهر غير واضحة، قلّل التكبير أو اختر صورة أكبر</p> : <p class="mut sm c">اسحب لتحديد الجزء الظاهر، وقرّب بإصبعين</p>}</div></Sheet>
}

// ---------- library ----------
interface Row { id: number; url: string; kind: Kind; bytes: number; width: number; height: number; inUse: number; createdAt: number }
export function Library({ restaurantId, kind, pick, close }: { restaurantId?: number; kind?: Kind; pick?: (u: string) => void; close: () => void }) {
  return <Sheet title="مكتبة الصور" close={close}><LibraryGrid restaurantId={restaurantId} kind={kind} pick={pick} /></Sheet>
}
export function LibraryGrid({ restaurantId, kind, pick }: { restaurantId?: number; kind?: Kind; pick?: (u: string) => void }) {
  const [f, setF] = useState<Kind | ''>(kind ?? ''); const q = usePages<Row>(`/admin/media?restaurantId=${restaurantId ?? 0}&kind=${f}`); const [, run] = useBusy()
  const names: [Kind | '', string][] = [['', 'الكل'], ['dish', 'وجبات'], ['banner', 'إعلانات'], ['cover', 'أغلفة'], ['logo', 'شعارات']]
  return <div class="stack"><div class="hs">{names.map(([k, t]) => <button type="button" key={k} class={'chip' + (f === k ? ' on' : '')} onClick={() => setF(k)}>{t}</button>)}</div><Load q={q}>{d => { const l = d; return l.length ? <div class="lib">{l.map(m => <div key={m.id} class="shot"><button type="button" aria-label="اختيار الصورة" disabled={!pick} onClick={() => pick?.(m.url)}><img src={thumb(m.url)} alt="" loading="lazy" /></button>{m.inUse ? <span class="tag on">مستخدمة</span> : <button type="button" class="ib rnd x" aria-label="حذف الصورة" onClick={async () => { if (await ask({ title: 'حذف الصورة نهائيًا؟', yes: 'حذف', danger: true }) !== null) run(async () => { await del(`/admin/media/${m.id}`); await q.reload(); toast('حُذفت الصورة') }) }}><Trash2 size={15} /></button>}</div>)}</div> : <Empty icon="search" title="لا صور هنا بعد" text="كل صورة ترفعها تُحفظ هنا لتستخدمها مرة أخرى" /> }}</Load><More q={q} /></div>
}

// ---------- private pictures ----------
/** Receipts need the person's sign-in, which an <img> cannot send, so the picture is fetched and shown from memory. */
export function SafeImg({ u, small }: { u: string; small?: boolean }) {
  const [src, setSrc] = useState(''); const [bad, setBad] = useState(false)
  useEffect(() => { let url = ''; let live = true; setSrc(''); setBad(false); (async () => { const r = await fetch(`${server.value}/api/media${small ? u.replace(/\.(\w+)$/, '_t.$1') : u}`, { headers: { Authorization: 'Bearer ' + await freshToken() } }); if (!r.ok) throw 0; url = URL.createObjectURL(await r.blob()); if (live) setSrc(url); else URL.revokeObjectURL(url) })().catch(() => live && setBad(true)); return () => { live = false; if (url) URL.revokeObjectURL(url) } }, [u])
  return bad ? <span class="mut sm">تعذّر فتح الصورة</span> : src ? <img src={src} alt="إيصال الحوالة" /> : <span class="spin" />
}

// ---------- fields ----------
export function PhotoField({ kind, v, set, restaurantId, label, library = true, empty }: { kind: Kind; v?: string | null; set: (u: string | null) => void; restaurantId?: number; label?: string; library?: boolean; empty?: preact.ComponentChildren }) {
  const p = SPEC[kind]; const inp = useRef<HTMLInputElement>(null); const [src, setSrc] = useState<Source | null>(null); const [lib, setLib] = useState(false); const [busy, run] = useBusy(); const up = useUploads(kind, restaurantId, set); const job = up.jobs[up.jobs.length - 1]; const last = useRef<{ url?: string; src: Source } | null>(null)
  const take = (f: Blob | string) => run(async () => { const s = await open(f); last.current = { src: s }; if (!p.whole) { setSrc(s); return } shrink(s, 480).toBlob(b => up.add(URL.createObjectURL(b!), () => finish(s, START, kind)), 'image/jpeg', .8) })
  const go = (view: View) => { const s = src!; setSrc(null); up.jobs.forEach(j => j.cancel()); draw(s, view, 480, Math.round(480 * p.h / p.w)).toBlob(b => up.add(URL.createObjectURL(b!), () => finish(s, view, kind)), 'image/jpeg', .8) }
  return <div class="stack s">{label && <div class="row between"><span class="b sm">{label}</span><span class="mut xs">{p.name}</span></div>}
    <div class={'photo' + (p.round ? ' round' : '')} style={{ aspectRatio: p.whole && !v && !job ? '3 / 1' : `${p.w} / ${p.h}`, maxWidth: p.round ? 148 : p.w === p.h ? 168 : undefined }}>{job ? <Progress j={job} /> : v ? <>{p.whole ? <SafeImg u={v} /> : <img src={media(v)} alt={label ?? ''} />}{!p.round && <button type="button" class="ib rnd x" aria-label="إزالة الصورة" onClick={() => { last.current = null; set(null) }}><Trash2 size={16} /></button>}</> : <button type="button" class="drop" disabled={busy} onClick={() => inp.current!.click()}>{busy ? <span class="spin" /> : empty ?? <><ImageUp size={28} /><span class="sm b">إضافة صورة</span></>}</button>}</div>
    {!job && <div class="row wrap" style="gap:8px"><Btn small kind="" busy={busy} onClick={() => inp.current!.click()}><Camera size={17} />{v ? 'تغيير' : 'رفع صورة'}</Btn>{library && <Btn small kind="" onClick={() => setLib(true)}><Images size={17} />المكتبة</Btn>}{v && !p.whole && <Btn small kind="" disabled={busy} onClick={() => last.current ? setSrc(last.current.src) : take(media(v)!)}><Crop size={17} />قص</Btn>}{v && p.round && <Btn small kind="danger" onClick={() => { last.current = null; set(null) }}>إزالة</Btn>}</div>}
    <input ref={inp} type="file" accept="image/*" hidden onChange={e => { const t = e.target as HTMLInputElement; const f = t.files?.[0]; if (f) take(f); t.value = '' }} />
    {src && <Cropper src={src} kind={kind} close={() => setSrc(null)} done={go} />}{lib && <Library restaurantId={restaurantId} kind={kind} close={() => setLib(false)} pick={u => { last.current = null; set(u); setLib(false) }} />}</div>
}

/** Several pictures for one dish: choose many at once, watch each one upload, put the best first. */
export function Gallery({ v, set, restaurantId, max = 6 }: { v: string[]; set: (f: (l: string[]) => string[]) => void; restaurantId?: number; max?: number }) {
  const inp = useRef<HTMLInputElement>(null); const [src, setSrc] = useState<Source | null>(null); const [lib, setLib] = useState(false); const [busy, run] = useBusy(); const up = useUploads('dish', restaurantId, u => set(l => [...l, u].slice(0, max))); const room = max - v.length - up.jobs.filter(j => j.stage !== 'done').length
  const queue = (s: Source, view: View) => new Promise<void>(ok => draw(s, view, 320, 240).toBlob(b => { up.add(URL.createObjectURL(b!), () => finish(s, view, 'dish')); ok() }, 'image/jpeg', .8))
  const take = (fs: File[]) => run(async () => { if (fs.length > room) toast(`تتسع لـ${room} فقط، أخذنا الأولى منها`, 'info'); fs = fs.slice(0, room); if (fs.length === 1) { setSrc(await open(fs[0])); return } for (const f of fs) { try { await queue(await open(f), START) } catch (e: any) { toast(e.message, 'bad') } } })
  return <div class="stack s"><div class="row between"><span class="b sm">صور الوجبة</span><span class="mut xs">{v.length} من {max}، الأولى هي الرئيسية</span></div>
    <div class="lib">{v.map((u, i) => <div key={u} class="shot"><img src={thumb(u)} alt="" />{i === 0 ? <span class="tag on">الرئيسية</span> : <button type="button" class="ib rnd x s2" aria-label="اجعلها الرئيسية" onClick={() => { haptic(); set(l => [u, ...l.filter(x => x !== u)]) }}><Star size={15} /></button>}<button type="button" class="ib rnd x" aria-label="إزالة الصورة" onClick={() => set(l => l.filter(x => x !== u))}><Trash2 size={15} /></button></div>)}
      {up.jobs.map(j => <div key={j.id} class="shot"><Progress j={j} small /></div>)}{room > 0 && <button type="button" class="shot drop" disabled={busy} onClick={() => inp.current!.click()}>{busy ? <span class="spin" /> : <><ImageUp size={24} /><span class="xs b">إضافة</span></>}</button>}</div>
    {room > 0 && <button type="button" class="acc sm b" style="justify-self:start;padding:6px 0" onClick={() => setLib(true)}>اختيار من المكتبة</button>}
    <input ref={inp} type="file" accept="image/*" multiple hidden onChange={e => { const t = e.target as HTMLInputElement; const f = [...(t.files ?? [])]; if (f.length) take(f); t.value = '' }} />
    {src && <Cropper src={src} kind="dish" close={() => setSrc(null)} done={view => { const s = src; setSrc(null); queue(s, view) }} />}{lib && <Library restaurantId={restaurantId} kind="dish" close={() => setLib(false)} pick={u => { set(l => l.includes(u) ? l : [...l, u].slice(0, max)); setLib(false) }} />}</div>
}
/** The save button of a form with pictures. */
export const SaveBtn = ({ busy, disabled, onClick, children }: { busy: boolean; disabled?: boolean; onClick: () => void; children: preact.ComponentChildren }) => <Btn full busy={busy} disabled={disabled || uploading.value > 0} onClick={onClick}>{uploading.value > 0 ? <><span class="spin" />ننتظر اكتمال رفع الصور</> : children}</Btn>

// ---------- showing ----------
/** The small copy appears at once, the full picture replaces it when it arrives. */
export function Pic({ u, class: k = '' }: { u: string; class?: string }) {
  const [ok, setOk] = useState(false); useEffect(() => setOk(false), [u])
  return <span class={'pic ' + k}><img src={thumb(u)} alt="" class="lo" draggable={false} /><img src={media(u)} alt="" class={ok ? 'hi on' : 'hi'} loading="lazy" decoding="async" draggable={false} onLoad={() => setOk(true)} /></span>
}
export interface Ad { id: number; title: string; subtitle: string; icon: string; color: string; imageUrl?: string | null; layout: string; restaurantId?: number | null; couponCode?: string | null }
export function AdCard({ a, onClick }: { a: Ad; onClick?: () => void }) {
  const pic = a.layout !== 'icon' && a.imageUrl; const T = onClick ? 'button' : 'div'
  return <T class="ad tap" onClick={onClick} aria-label={a.title} style={{ background: `linear-gradient(120deg, ${a.color}, ${a.color}dd)` }}>{pic ? <Pic u={a.imageUrl!} /> : <><i /><img class="art" src={`./food/${a.icon}.webp`} alt="" /></>}
    {!(pic && a.layout === 'full') && <span class="txt" style={pic ? { background: `linear-gradient(270deg, ${a.color}f2 8%, ${a.color}a8 38%, ${a.color}00 62%)` } : undefined}><h2>{a.title || 'عنوان الإعلان'}</h2>{a.subtitle && <span class="sm">{a.subtitle}</span>}{a.couponCode && <span class="code ltr">{a.couponCode}</span>}</span>}</T>
}
export const Avatar = ({ u, name, size = 54 }: { u?: string | null; name: string; size?: number }) => u ? <img class="ava" src={thumb(u)} alt="" style={{ width: size, height: size }} /> : <span class="ava d" style={{ width: size, height: size, fontSize: size * .4 }}>{name[0]}</span>
