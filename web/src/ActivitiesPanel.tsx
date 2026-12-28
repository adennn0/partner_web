import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react';
import { Activity as ActivityIcon, ArrowRight, CalendarDays, Check, Clock3, Globe2, MapPin, Plus, Search, Users, X } from 'lucide-react';
import type { Language } from './i18n';
import { useAccessibleDialog } from './useAccessibleDialog';

type Category = { id: string; tr: string; en: string };
type ActivityFormat = 'online' | 'inPerson';
type JoinPolicy = 'open' | 'approval';
type ActivityStatus = 'scheduled' | 'cancelled' | 'completed';
type ParticipationStatus = 'requested' | 'accepted' | 'declined' | 'withdrawn';
type ActivityRequest = { userId: string; displayName: string; requestedAt: string };
type ActivityItem = {
  id: string; title: string; description?: string | null; categoryId: string; format: ActivityFormat;
  startsAt: string; endsAt: string; timezone: string; city?: string | null; area?: string | null;
  privateJoinDetails?: string | null; joinPolicy: JoinPolicy; capacity: number; participantCount: number;
  status: ActivityStatus; myStatus?: ParticipationStatus | null; isOwner: boolean; canEdit: boolean;
  ownerDisplayName: string; pendingRequests: ActivityRequest[]; createdAt: string;
};
type Page = { items: ActivityItem[]; hasMore: boolean };
type Counts = { discover: number; joined: number; created: number; requests: number; past: number };
type View = keyof Counts;

const blankCounts: Counts = { discover: 0, joined: 0, created: 0, requests: 0, past: 0 };
const localDateTime = (hoursFromNow: number) => {
  const date = new Date(Date.now() + hoursFromNow * 3_600_000);
  date.setMinutes(date.getMinutes() - date.getTimezoneOffset());
  return date.toISOString().slice(0, 16);
};
const dateBoundary = (value: string, endOfDay = false) => {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - 1, day + (endOfDay ? 1 : 0), endOfDay ? 0 : 0, 0, 0, endOfDay ? 0 : 0).toISOString();
};

export default function ActivitiesPanel({ language, getCsrfToken }: { language: Language; getCsrfToken: () => Promise<string> }) {
  const tr = language === 'tr';
  const labels = useMemo(() => tr ? {
    title: 'Aktiviteler', intro: 'Bugün ya da yakın zamanda birlikte yapmak istediğin şeyler için plan oluştur veya katıl.',
    discover: 'Keşfet', joined: 'Katıldıklarım', created: 'Oluşturduklarım', requests: 'İstekler', past: 'Geçmiş',
    create: 'Aktivite oluştur', search: 'Başlık veya açıklama ara', category: 'Kategori', format: 'Biçim', city: 'Şehir',
    all: 'Tümü', online: 'Çevrim içi', inPerson: 'Yüz yüze', choose: 'Kategori seç', date: 'Tarih ve saat',
    name: 'Ne yapacaksın?', description: 'Açıklama (isteğe bağlı)', timezone: 'Saat dilimi', area: 'Yaklaşık bölge (isteğe bağlı)',
    privateDetails: 'Buluşma yeri veya katılım bilgisi (yalnızca kabul edilenlere)', joinPolicy: 'Katılım biçimi', open: 'Yer varsa doğrudan katıl', approval: 'Ev sahibi onayı gerekli',
    capacity: 'En fazla kişi (ev sahibi dahil)', starts: 'Başlangıç', ends: 'Bitiş', save: 'Yayınla', update: 'Değişiklikleri kaydet', cancel: 'Vazgeç',
    edit: 'Düzenle', cancelActivity: 'Aktiviteyi iptal et', join: 'Katıl', request: 'Katılım isteği gönder', leave: 'Ayrıl', approve: 'Kabul et', decline: 'Reddet',
    empty: 'Burada henüz aktivite yok', emptyHint: 'Filtreleri değiştirebilir veya ilk aktiviteyi oluşturabilirsin.',
    loading: 'Aktiviteler yükleniyor…', error: 'İşlem tamamlanamadı. Bilgileri kontrol edip tekrar dene.',
    full: 'Kontenjan dolu', seats: 'kişi', host: 'Düzenleyen', requested: 'Onay bekliyor', accepted: 'Katılıyorsun',
    cancelled: 'İptal edildi', completed: 'Tamamlandı', scheduled: 'Yaklaşıyor', joinHint: 'Katılım, Partner bağlantısı veya özel mesaj oluşturmaz.',
    capacityHint: 'Kontenjan ev sahibi dahil toplam kişi sayısıdır.', privateHint: 'Tam yer veya çevrim içi bağlantı herkese açık gösterilmez.',
    noCity: 'Şehir seçilmedi', loadMore: 'Daha fazla yükle', requestsFor: 'Katılım istekleri', createdSuccess: 'Aktivite oluşturuldu.', updatedSuccess: 'Aktivite güncellendi.',
    cancelledSuccess: 'Aktivite iptal edildi.', confirmCancel: 'Bu aktiviteyi iptal etmek istiyor musun? Katılımcılara durum değişikliği gösterilecek.',
    pendingDetails: 'İstek gönderildi. Ev sahibi onayladığında katılımın kesinleşir.',
  } : {
    title: 'Activities', intro: 'Create or join a plan for something you want to do together today or soon.',
    discover: 'Discover', joined: 'Joined', created: 'Created', requests: 'Requests', past: 'Past',
    create: 'Create an activity', search: 'Search title or description', category: 'Category', format: 'Format', city: 'City',
    all: 'All', online: 'Online', inPerson: 'In person', choose: 'Choose a category', date: 'Date and time',
    name: 'What are you planning?', description: 'Description (optional)', timezone: 'Time zone', area: 'Approximate area (optional)',
    privateDetails: 'Meeting place or joining details (accepted participants only)', joinPolicy: 'How people can join', open: 'Join directly while seats remain', approval: 'Host approval required',
    capacity: 'Maximum people (including host)', starts: 'Starts', ends: 'Ends', save: 'Publish', update: 'Save changes', cancel: 'Cancel',
    edit: 'Edit', cancelActivity: 'Cancel activity', join: 'Join', request: 'Request to join', leave: 'Leave', approve: 'Accept', decline: 'Decline',
    empty: 'No activities here yet', emptyHint: 'Adjust the filters or create the first activity.',
    loading: 'Loading activities…', error: 'Could not complete the action. Check the details and try again.',
    full: 'Full', seats: 'people', host: 'Hosted by', requested: 'Awaiting approval', accepted: 'You’re going',
    cancelled: 'Cancelled', completed: 'Completed', scheduled: 'Coming up', joinHint: 'Joining does not create a Partner connection or private message.',
    capacityHint: 'The capacity includes the host.', privateHint: 'The exact meeting place or online link is never shown publicly.',
    noCity: 'No city selected', loadMore: 'Load more', requestsFor: 'Join requests', createdSuccess: 'Activity published.', updatedSuccess: 'Activity updated.',
    cancelledSuccess: 'Activity cancelled.', confirmCancel: 'Cancel this activity? Participants will see that its status changed.',
    pendingDetails: 'Your request was sent. You’ll be a participant once the host approves it.',
  }, [tr]);

  const [view, setView] = useState<View>('discover');
  const [items, setItems] = useState<ActivityItem[]>([]);
  const [counts, setCounts] = useState<Counts>(blankCounts);
  const [categories, setCategories] = useState<Category[]>([]);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('all');
  const [format, setFormat] = useState('all');
  const [city, setCity] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [hasMore, setHasMore] = useState(false);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [showForm, setShowForm] = useState(false);
  const [editing, setEditing] = useState<ActivityItem | null>(null);
  const [formatDraft, setFormatDraft] = useState<ActivityFormat>('inPerson');
  const [joinDraft, setJoinDraft] = useState<JoinPolicy>('open');
  const [capacityDraft, setCapacityDraft] = useState(8);
  const [startDraft, setStartDraft] = useState(() => localDateTime(24));
  const [endDraft, setEndDraft] = useState(() => localDateTime(25));
  const activityDialogRef = useAccessibleDialog<HTMLFormElement>(showForm, () => {
    if (!busy) { setShowForm(false); setEditing(null); }
  });

  const params = useMemo(() => {
    const query = new URLSearchParams({ view, offset: '0', limit: '30', category, format, city, search });
    if (from) query.set('from', dateBoundary(from));
    if (to) query.set('to', dateBoundary(to, true));
    return query;
  }, [view, category, format, city, search, from, to]);
  const countParams = useMemo(() => new URLSearchParams({ category, format, city, search,
    ...(from ? { from: dateBoundary(from) } : {}), ...(to ? { to: dateBoundary(to, true) } : {}) }), [category, format, city, search, from, to]);

  const load = useCallback(async (offset = 0, signal?: AbortSignal) => {
    const [listResponse, countResponse] = await Promise.all([
      fetch(`/api/v1/activities?${params.toString().replace('offset=0', `offset=${offset}`)}`, { credentials: 'include', signal }),
      fetch(`/api/v1/activities/counts?${countParams}`, { credentials: 'include', signal }),
    ]);
    if (!listResponse.ok || !countResponse.ok) throw new Error(labels.error);
    const page = await listResponse.json() as Page;
    setItems(previous => offset ? [...previous, ...page.items.filter(item => !previous.some(old => old.id === item.id))] : page.items);
    setHasMore(page.hasMore);
    setCounts(await countResponse.json() as Counts);
  }, [params, countParams, labels.error]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true); setError('');
    const timeout = window.setTimeout(() => {
      void load(0, controller.signal).catch(() => { if (!controller.signal.aborted) setError(labels.error); })
        .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    }, 180);
    return () => { window.clearTimeout(timeout); controller.abort(); };
  }, [load, labels.error]);

  useEffect(() => {
    const controller = new AbortController();
    void fetch('/api/v1/goals/categories', { credentials: 'include', signal: controller.signal })
      .then(response => { if (!response.ok) throw new Error(); return response.json() as Promise<Category[]>; })
      .then(setCategories).catch(() => { if (!controller.signal.aborted) setError(labels.error); });
    return () => controller.abort();
  }, [labels.error]);

  async function mutate(url: string, body?: unknown, method = 'POST') {
    setBusy(true); setError(''); setNotice('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(url, { method, credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, ...(body === undefined ? {} : { body: JSON.stringify(body) }) });
      if (!response.ok) throw new Error(labels.error);
      await load();
      return true;
    } catch { setError(labels.error); return false; }
    finally { setBusy(false); }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true); setError(''); setNotice('');
    try {
      const token = await getCsrfToken();
      const body = {
        title: form.get('title'), description: form.get('description') || null, categoryId: form.get('categoryId'),
        format: formatDraft, startsAt: new Date(startDraft).toISOString(), endsAt: new Date(endDraft).toISOString(),
        timezone: Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC',
        city: formatDraft === 'inPerson' ? form.get('city') || null : null,
        area: formatDraft === 'inPerson' ? form.get('area') || null : null,
        privateJoinDetails: form.get('privateJoinDetails') || null, joinPolicy: joinDraft,
        capacity: Number(capacityDraft),
      };
      const response = await fetch(editing ? `/api/v1/activities/${editing.id}` : '/api/v1/activities', {
        method: editing ? 'PUT' : 'POST', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify(body),
      });
      if (!response.ok) throw new Error(labels.error);
      setShowForm(false); setEditing(null); setView('created'); setNotice(editing ? labels.updatedSuccess : labels.createdSuccess);
      await load();
    } catch { setError(labels.error); }
    finally { setBusy(false); }
  }

  function openCreate() {
    setEditing(null); setFormatDraft('inPerson'); setJoinDraft('open'); setCapacityDraft(8);
    setStartDraft(localDateTime(24)); setEndDraft(localDateTime(25)); setError(''); setShowForm(true);
  }

  function openEdit(item: ActivityItem) {
    const toLocal = (value: string) => { const date = new Date(value); date.setMinutes(date.getMinutes() - date.getTimezoneOffset()); return date.toISOString().slice(0, 16); };
    setEditing(item); setFormatDraft(item.format);
    setJoinDraft(item.joinPolicy); setCapacityDraft(item.capacity); setStartDraft(toLocal(item.startsAt)); setEndDraft(toLocal(item.endsAt)); setError(''); setShowForm(true);
  }

  function categoryName(id: string) {
    const found = categories.find(x => x.id === id);
    return found ? (tr ? found.tr : found.en) : id;
  }
  function statusLabel(item: ActivityItem) {
    if (item.status === 'cancelled') return labels.cancelled;
    if (item.status === 'completed') return labels.completed;
    if (item.myStatus === 'requested') return labels.requested;
    if (item.myStatus === 'accepted' && !item.isOwner) return labels.accepted;
    return labels.scheduled;
  }
  function formatDate(item: ActivityItem) {
    return new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'short', timeZone: item.timezone }).format(new Date(item.startsAt));
  }

  return <section className="activities-panel" aria-labelledby="activities-title">
    <header className="activities-heading"><div><span className="eyebrow">PARTNER</span><h1 id="activities-title">{labels.title}</h1><p>{labels.intro}</p></div><button className="primary" onClick={openCreate}><Plus size={17}/>{labels.create}</button></header>
    {notice && <div className="notice" role="status">{notice}<button aria-label={tr ? 'Kapat' : 'Dismiss'} onClick={() => setNotice('')}><X size={16}/></button></div>}
    {error && <div className="auth-error" role="alert">{error}</div>}
    <nav className="activity-tabs" aria-label={tr ? 'Aktivite görünümleri' : 'Activity views'}>
      {(['discover', 'joined', 'created', 'requests', 'past'] as const).map(tab => <button key={tab} className={view === tab ? 'active' : ''} onClick={() => setView(tab)}>{labels[tab]} <span>{counts[tab]}</span></button>)}
    </nav>
    <div className="activity-filters">
      <label><span>{labels.search}</span><span className="activity-search"><Search size={16}/><input type="search" aria-label={labels.search} value={search} onChange={event => setSearch(event.target.value)} /></span></label>
      <label><span>{labels.category}</span><select value={category} onChange={event => setCategory(event.target.value)}><option value="all">{labels.all}</option>{categories.map(item => <option key={item.id} value={item.id}>{tr ? item.tr : item.en}</option>)}</select></label>
      <label><span>{labels.format}</span><select value={format} onChange={event => setFormat(event.target.value)}><option value="all">{labels.all}</option><option value="online">{labels.online}</option><option value="inPerson">{labels.inPerson}</option></select></label>
      <label><span>{labels.city}</span><input value={city} onChange={event => setCity(event.target.value)} placeholder={tr ? 'Örn. Ankara' : 'e.g. Ankara'} /></label>
      <label><span>{tr ? 'Başlangıç tarihi' : 'From date'}</span><input aria-label={tr ? 'Başlangıç tarihi' : 'From date'} type="date" value={from} onChange={event => setFrom(event.target.value)} /></label>
      <label><span>{tr ? 'Bitiş tarihi' : 'To date'}</span><input aria-label={tr ? 'Bitiş tarihi' : 'To date'} type="date" value={to} onChange={event => setTo(event.target.value)} /></label>
      <button className="text-button activity-clear" onClick={() => { setCategory('all'); setFormat('all'); setCity(''); setSearch(''); setFrom(''); setTo(''); }}>{tr ? 'Filtreleri temizle' : 'Clear filters'}</button>
    </div>
    {showForm && <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget && !busy) setShowForm(false); }}>
      <form ref={activityDialogRef} className="activity-form-dialog" role="dialog" aria-modal="true" aria-labelledby="activity-form-title" onSubmit={submit}>
        <button type="button" className="dialog-close" aria-label={tr ? 'Kapat' : 'Close'} onClick={() => { setShowForm(false); setEditing(null); }}><X size={18}/></button>
        <span className="eyebrow">{tr ? 'BİRLİKTE PLANLA' : 'PLAN TOGETHER'}</span>
        <h2 id="activity-form-title">{editing ? (tr ? 'Aktiviteyi düzenle' : 'Edit activity') : labels.create}</h2>
        <p>{tr ? 'Birini davet etmeden de aktivite oluşturabilirsin.' : 'You can publish an activity without inviting anyone.'}</p>
        <div className="activity-form-grid">
          <label className="activity-field-wide">{labels.name}<input name="title" defaultValue={editing?.title ?? ''} maxLength={120} required autoFocus /></label>
          <label className="activity-field-wide">{labels.description}<textarea name="description" defaultValue={editing?.description ?? ''} maxLength={1000} rows={3}/></label>
          <label>{labels.category}<select name="categoryId" defaultValue={editing?.categoryId ?? ''} required><option value="" disabled>{labels.choose}</option>{categories.map(item => <option key={item.id} value={item.id}>{tr ? item.tr : item.en}</option>)}</select></label>
          <label>{labels.format}<select value={formatDraft} onChange={event => setFormatDraft(event.target.value as ActivityFormat)}><option value="inPerson">{labels.inPerson}</option><option value="online">{labels.online}</option></select></label>
          <label>{labels.starts}<input type="datetime-local" value={startDraft} onChange={event => setStartDraft(event.target.value)} required /></label>
          <label>{labels.ends}<input type="datetime-local" value={endDraft} onChange={event => setEndDraft(event.target.value)} required /></label>
          {formatDraft === 'inPerson' && <><label>{labels.city}<input name="city" defaultValue={editing?.city ?? ''} maxLength={100} required /></label><label>{labels.area}<input name="area" defaultValue={editing?.area ?? ''} maxLength={100}/></label></>}
          <label className="activity-field-wide">{labels.privateDetails}<textarea name="privateJoinDetails" defaultValue={editing?.privateJoinDetails ?? ''} maxLength={1000} rows={2}/><small>{labels.privateHint}</small></label>
          <label>{labels.joinPolicy}<select value={joinDraft} onChange={event => setJoinDraft(event.target.value as JoinPolicy)}><option value="open">{labels.open}</option><option value="approval">{labels.approval}</option></select></label>
          <label>{labels.capacity}<input type="number" min={2} max={100} value={capacityDraft} onChange={event => setCapacityDraft(Number(event.target.value))} required/><small>{labels.capacityHint}</small></label>
        </div>
        <div className="activity-form-footer"><small>{labels.joinHint}</small><div><button type="button" className="text-button" disabled={busy} onClick={() => { setShowForm(false); setEditing(null); }}>{labels.cancel}</button><button className="primary" disabled={busy || categories.length === 0}>{busy ? labels.loading : editing ? labels.update : labels.save}</button></div></div>
      </form>
    </div>}
    {loading ? <div className="loading-card" role="status">{labels.loading}</div> : items.length === 0 ? <div className="empty-state"><span className="discover-icon"><ActivityIcon size={20}/></span><h2>{labels.empty}</h2><p>{labels.emptyHint}</p>{view === 'created' && <button className="primary" onClick={openCreate}><Plus size={16}/>{labels.create}</button>}</div> : <div className="activity-list">
      {items.map(item => <article className="activity-card" key={item.id}>
        <div className="activity-card-main"><div className="activity-card-kicker"><span>{categoryName(item.categoryId)}</span><span className={`activity-status ${item.status}`}>{statusLabel(item)}</span></div><h2>{item.title}</h2>{item.description && <p className="activity-description">{item.description}</p>}
          <div className="activity-meta"><span><CalendarDays size={15}/>{formatDate(item)}</span><span>{item.format === 'online' ? <Globe2 size={15}/> : <MapPin size={15}/>} {item.format === 'online' ? labels.online : [item.area, item.city].filter(Boolean).join(', ') || labels.noCity}</span><span><Users size={15}/>{item.participantCount}/{item.capacity} {labels.seats}</span><span><Clock3 size={15}/>{item.ownerDisplayName}</span></div>
          {(item.isOwner || item.myStatus === 'accepted') && item.privateJoinDetails && <div className="activity-private-details"><strong>{tr ? 'Katılım bilgisi' : 'Joining details'}</strong><p>{item.privateJoinDetails}</p></div>}
          {item.myStatus === 'requested' && <p className="activity-hint" role="status">{labels.pendingDetails}</p>}
          {item.isOwner && item.pendingRequests.length > 0 && <section className="activity-requests"><h3>{labels.requestsFor} ({item.pendingRequests.length})</h3>{item.pendingRequests.map(request => <div className="activity-request" key={request.userId}><span>{request.displayName}</span><div><button className="primary small" disabled={busy} onClick={() => void mutate(`/api/v1/activities/${item.id}/requests/${encodeURIComponent(request.userId)}/approve`)}><Check size={14}/>{labels.approve}</button><button className="text-button" disabled={busy} onClick={() => void mutate(`/api/v1/activities/${item.id}/requests/${encodeURIComponent(request.userId)}/decline`)}><X size={14}/>{labels.decline}</button></div></div>)}</section>}
        </div>
        <div className="activity-actions">
          {item.isOwner && item.canEdit && <><button className="text-button" disabled={busy} onClick={() => openEdit(item)}>{labels.edit}</button><button className="text-button danger" disabled={busy} onClick={() => { if (window.confirm(labels.confirmCancel)) void mutate(`/api/v1/activities/${item.id}/cancel`).then(ok => { if (ok) setNotice(labels.cancelledSuccess); }); }}>{labels.cancelActivity}</button></>}
          {!item.isOwner && (item.myStatus === 'accepted' || item.myStatus === 'requested') && <button className="text-button" disabled={busy} onClick={() => void mutate(`/api/v1/activities/${item.id}/leave`)}>{labels.leave}</button>}
          {!item.isOwner && !item.myStatus && item.status === 'scheduled' && <button className="primary" disabled={busy || item.participantCount >= item.capacity} onClick={() => void mutate(`/api/v1/activities/${item.id}/join`).then(ok => { if (ok && item.joinPolicy === 'approval') setNotice(labels.pendingDetails); })}>{item.participantCount >= item.capacity ? labels.full : item.joinPolicy === 'approval' ? labels.request : labels.join}<ArrowRight size={15}/></button>}
        </div>
      </article>)}
      {hasMore && <button className="text-link activity-load-more" disabled={loading || busy} onClick={() => { setLoading(true); void load(items.length).catch(() => setError(labels.error)).finally(() => setLoading(false)); }}>{labels.loadMore}<ArrowRight size={16}/></button>}
    </div>}
  </section>;
}
