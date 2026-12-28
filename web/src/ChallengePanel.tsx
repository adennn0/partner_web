import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ArrowDownLeft, CalendarDays, Check, Plus, Trophy, X } from 'lucide-react';
import type { Language } from './i18n';
import ChallengeAchievements from './ChallengeAchievements';

type Goal = { id: string; title: string };
type Connection = { userId: string; displayName: string };
type ChallengeStatus = 'scheduled' | 'active' | 'completed' | 'cancelled';
type ParticipantStatus = 'invited' | 'accepted' | 'declined' | 'left';
type Challenge = { id: string; title: string; description?: string | null; goalId?: string | null; targetValue: number; metricUnit: string; category: string; capacity: number; myProgress: number; awarded: boolean; type: 'private'|'group'; startsAt: string; endsAt: string; timezone: string; allowLateJoin: boolean; visibility: string; status: ChallengeStatus; myStatus: ParticipantStatus; canCancel: boolean; participantCount: number; acceptedCount: number };
type Progress = { id: string; userId: string; displayName: string; value: number; note?: string | null; recordedAt: string };

export default function ChallengePanel({ language, goals, getCsrfToken, onClose }: { language: Language; userId: string; goals: Goal[]; getCsrfToken: () => Promise<string>; onClose: () => void }) {
  const tr = language === 'tr';
  const [items, setItems] = useState<Challenge[]>([]); const [connections, setConnections] = useState<Connection[]>([]);
  const [progress, setProgress] = useState<Record<string, Progress[]>>({}); const [showForm, setShowForm] = useState(false);
  const [moreHistory, setMoreHistory] = useState<Record<string, boolean>>({});
  const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [invitees, setInvitees] = useState<string[]>([]);
  const [kind, setKind] = useState<'private'|'group'>('private');
  const [capacity, setCapacity] = useState(10);
  const [view, setView] = useState<'pending'|'upcoming'|'created'|'calendar'|'past'>('upcoming');
  const [showAchievements, setShowAchievements] = useState(false);
  const [confirmAction, setConfirmAction] = useState<{ id: string; action: 'leave' | 'cancel' } | null>(null);
  const [editing, setEditing] = useState<Challenge | null>(null);
  const [month, setMonth] = useState(() => new Date(new Date().getFullYear(), new Date().getMonth(), 1));
  const [selectedDay, setSelectedDay] = useState<number | null>(null);
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('all');
  const [statusFilter, setStatusFilter] = useState('all');
  const [categoryFilter, setCategoryFilter] = useState('all');
  const [hasMore, setHasMore] = useState(false);
  const [counts, setCounts] = useState({ upcoming:0, created:0, pending:0, past:0 });
  const [dayCounts, setDayCounts] = useState<Record<string, number>>({});
  const categories = tr ? {fitness:'Spor',learning:'Öğrenme',language:'Dil',creative:'Yaratıcılık',career:'Kariyer',wellbeing:'İyi yaşam',social:'Sosyal',other:'Diğer'} : {fitness:'Fitness',learning:'Learning',language:'Language',creative:'Creative',career:'Career',wellbeing:'Wellbeing',social:'Social',other:'Other'};
  const pending = items.filter(x => x.myStatus === 'invited' && (x.status === 'scheduled' || x.status === 'active' && x.allowLateJoin));
  const upcoming = items.filter(x => !x.canCancel && x.myStatus === 'accepted' && (x.status === 'scheduled' || x.status === 'active'));
  const past = items.filter(x => x.status === 'completed' || x.status === 'cancelled' || x.myStatus === 'declined' || x.myStatus === 'left' ||
    x.myStatus === 'invited' && x.status === 'active' && !x.allowLateJoin);
  const monthItems = items.filter(x => { const date = new Date(x.startsAt); return date.getFullYear() === month.getFullYear() && date.getMonth() === month.getMonth(); });
  const visible = (view === 'pending' ? pending : view === 'upcoming' ? upcoming : view === 'created' ? items.filter(x => x.canCancel) : view === 'past' ? past : monthItems.filter(x => selectedDay === null || new Date(x.startsAt).getDate() === selectedDay))
    .filter(x => (categoryFilter === 'all' || x.category === categoryFilter) && (typeFilter === 'all' || x.type === typeFilter) && (statusFilter === 'all' || x.status === statusFilter) && `${x.title} ${x.description ?? ''} ${x.metricUnit}`.toLocaleLowerCase(language).includes(search.toLocaleLowerCase(language)));
  const [starts, setStarts] = useState(() => new Date(Date.now() + 60 * 60_000).toISOString().slice(0,16));
  const [ends, setEnds] = useState(() => new Date(Date.now() + 25 * 60 * 60_000).toISOString().slice(0,16));
  const labels = tr ? { title:'Meydan okumalar', intro:'Bir hedef seçin, ölçülebilir bir adım belirleyin ve birlikte ilerleyin.', create:'Meydan okuma oluştur', empty:'Henüz meydan okuma yok', emptyHint:'Bir bağlantını davet ederek başlayabilirsin.', name:'Başlık', description:'Açıklama (isteğe bağlı)', type:'Tür', private:'Bire bir', group:'Grup', goal:'İlişkili hedef (isteğe bağlı)', target:'Hedef miktarı', unit:'Birim', starts:'Başlangıç', ends:'Bitiş', invites:'Bağlantılarından davet et', late:'Geç katılıma izin ver', visibility:'İlerleme görünürlüğü', participants:'Sadece katılımcılar', sharedHint:'Kaydettiğin ilerleme ve notlar kabul etmiş katılımcılarla paylaşılır.', submit:'Oluştur', cancel:'Vazgeç', accept:'Kabul et', decline:'Reddet', leave:'Ayrıl', stop:'İptal et', record:'İlerleme ekle', amount:'Miktar', note:'Not (isteğe bağlı)', logged:'Kaydet', invited:'Davet edildi', invitationClosed:'Davet süresi doldu', invitationClosedHint:'Bu meydan okuma başladı ve geç katılıma izin verilmiyor. Artık katılım kabul edilmiyor.', accepted:'Katılıyorsun', declined:'Reddedildi', left:'Ayrıldın', scheduled:'Planlandı', active:'Devam ediyor', completed:'Tamamlandı', cancelled:'İptal edildi', people:'katılımcı', progress:'İlerleme', error:'İşlem tamamlanamadı. Bilgileri kontrol edip tekrar dene.', noConnections:'Davet edebileceğin bağlantın yok.', close:'Kapat' }
    : { title:'Challenges', intro:'Choose a goal, set a measurable step, and make progress together.', create:'Create a challenge', empty:'No challenges yet', emptyHint:'Start by inviting one of your connections.', name:'Title', description:'Description (optional)', type:'Type', private:'One to one', group:'Group', goal:'Related goal (optional)', target:'Target amount', unit:'Unit', starts:'Starts', ends:'Ends', invites:'Invite from your connections', late:'Allow late joining', visibility:'Progress visibility', participants:'Participants only', sharedHint:'Progress and notes are visible to accepted participants.', submit:'Create', cancel:'Cancel', accept:'Accept', decline:'Decline', leave:'Leave', stop:'Cancel challenge', record:'Add progress', amount:'Amount', note:'Note (optional)', logged:'Save', invited:'Invited', invitationClosed:'Invitation expired', invitationClosedHint:'This challenge has started and does not allow late joining. It is no longer accepting participants.', accepted:'Joined', declined:'Declined', left:'Left', scheduled:'Scheduled', active:'In progress', completed:'completed', cancelled:'cancelled', people:'participants', progress:'Progress', error:'Could not complete that action. Check the details and try again.', noConnections:'You have no connections to invite yet.', close:'Close' };

  const load = useCallback(async (offset = 0) => {
    const params = new URLSearchParams({ offset:String(offset), limit:'50', view, category:categoryFilter, type:typeFilter, status:statusFilter, search });
    if (view === 'calendar') {
      const start = month;
      const end = new Date(month.getFullYear(), month.getMonth()+1, 1);
      params.set('from', start.toISOString()); params.set('to', end.toISOString());
    }
    const countParams = new URLSearchParams({ category:categoryFilter, type:typeFilter, status:statusFilter, search });
    const [challengeResponse, connectionResponse, countResponse] = await Promise.all([
      fetch(`/api/v1/challenges?${params}`, { credentials:'include' }), fetch('/api/v1/connect/connections', { credentials:'include' }),
      fetch(`/api/v1/challenges/counts?${countParams}`, { credentials:'include' })
    ]);
    if (!challengeResponse.ok || !connectionResponse.ok || !countResponse.ok) throw new Error();
    setCounts(await countResponse.json() as typeof counts);
    const challengeList = await challengeResponse.json() as Challenge[];
    const connectionList = await connectionResponse.json() as Connection[];
    setItems(previous => offset ? [...previous, ...challengeList.filter(x => !previous.some(y => y.id === x.id))] : challengeList);
    setHasMore(challengeList.length === 50); setConnections(connectionList);
    const accepted = challengeList.filter(x => x.myStatus === 'accepted');
    const histories = await Promise.all(accepted.map(async x => {
      const response = await fetch(`/api/v1/challenges/${x.id}/progress`, { credentials:'include' });
      return [x.id, response.ok ? await response.json() as Progress[] : []] as const;
    }));
    setMoreHistory(previous => ({ ...(offset ? previous : {}), ...Object.fromEntries(histories.map(([id, entries]) => [id, entries.length === 50])) }));
    setProgress(previous => offset ? { ...previous, ...Object.fromEntries(histories) } : Object.fromEntries(histories));
  }, [view, categoryFilter, typeFilter, statusFilter, search, month]);
  useEffect(() => {
    let active = true;
    const timeout = window.setTimeout(() => { if (active) void load().catch(() => { if (active) setError(labels.error); }); }, 250);
    return () => { active = false; window.clearTimeout(timeout); };
  }, [load, labels.error]);
  useEffect(() => {
    if (view !== 'calendar') return;
    const controller = new AbortController();
    const end = new Date(month.getFullYear(), month.getMonth()+1, 1);
    const params = new URLSearchParams({ from:month.toISOString(), to:end.toISOString(), timezone:Intl.DateTimeFormat().resolvedOptions().timeZone,
      category:categoryFilter, type:typeFilter, status:statusFilter, search });
    setDayCounts({});
    void fetch(`/api/v1/challenges/calendar-counts?${params}`, { credentials:'include', signal:controller.signal })
      .then(response => { if (!response.ok) throw new Error(); return response.json() as Promise<Record<string,number>>; })
      .then(setDayCounts).catch(() => { if (!controller.signal.aborted) setError(labels.error); });
    return () => controller.abort();
  }, [view, month, categoryFilter, typeFilter, statusFilter, search, labels.error]);

  async function mutate(url: string, body?: unknown) {
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(url, { method: body === undefined ? 'POST' : 'POST', credentials:'include', headers:{ 'Content-Type':'application/json', 'X-CSRF-TOKEN':token }, ...(body === undefined ? {} : { body:JSON.stringify(body) }) });
      if (!response.ok) throw new Error(); await load(); return true;
    } catch { setError(labels.error); return false; } finally { setBusy(false); }
  }
  async function saveEdit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editing) return;
    const form = new FormData(event.currentTarget);
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/challenges/${editing.id}`, { method:'PUT', credentials:'include',
        headers:{ 'Content-Type':'application/json', 'X-CSRF-TOKEN':token },
        body:JSON.stringify({ title:form.get('title'), description:form.get('description'), capacity:Number(form.get('capacity')) }) });
      if (!response.ok) throw new Error(`${labels.error} (HTTP ${response.status})`);
      setEditing(null); await load();
    } catch (error) { setError(error instanceof Error ? error.message : labels.error); }
    finally { setBusy(false); }
  }
  async function loadOlder(id: string) {
    setBusy(true); setError('');
    try {
      const offset = (progress[id] ?? []).length;
      const response = await fetch(`/api/v1/challenges/${id}/progress?offset=${offset}&limit=50`, { credentials:'include' });
      if (!response.ok) throw new Error();
      const entries = await response.json() as Progress[];
      setMoreHistory(previous => ({ ...previous, [id]:entries.length === 50 }));
      setProgress(previous => ({ ...previous, [id]: [...(previous[id] ?? []), ...entries.filter(entry => !(previous[id] ?? []).some(x => x.id === entry.id))] }));
    } catch { setError(labels.error); } finally { setBusy(false); }
  }
  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const form = new FormData(event.currentTarget); setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch('/api/v1/challenges', { method:'POST', credentials:'include', headers:{ 'Content-Type':'application/json','X-CSRF-TOKEN':token }, body:JSON.stringify({
        title:form.get('title'), description:form.get('description'), category:form.get('category'), goalId:form.get('goalId') || null,
        targetValue:Number(form.get('targetValue')), metricUnit:form.get('metricUnit'), type:kind,
        capacity:kind === 'private' ? 2 : capacity, startsAt:new Date(starts).toISOString(), endsAt:new Date(ends).toISOString(), timezone:Intl.DateTimeFormat().resolvedOptions().timeZone,
        allowLateJoin:form.get('allowLateJoin') === 'on', visibility:'participantsOnly', inviteeUserIds:invitees
      }) });
      if (!response.ok) throw new Error(`${labels.error} (HTTP ${response.status})`); setShowForm(false); setInvitees([]); setView('created');
    } catch (error) { setError(error instanceof Error && error.message.includes('HTTP') ? error.message : labels.error); } finally { setBusy(false); }
  }
  function toggleInvite(id: string) { setInvitees(value => value.includes(id) ? value.filter(x => x !== id) : kind === 'private' ? [id] : [...value, id].slice(0,capacity-1)); }
  function statusName(status: ChallengeStatus | ParticipantStatus) { return ({ scheduled:labels.scheduled, active:labels.active, completed:labels.completed, cancelled:labels.cancelled, invited:labels.invited, accepted:labels.accepted, declined:labels.declined, left:labels.left })[status]; }
  function participantStatusName(item: Challenge) {
    return item.myStatus === 'invited' && item.status === 'active' && !item.allowLateJoin ? labels.invitationClosed : statusName(item.myStatus);
  }

  return <section className="challenge-panel" id="challenges">
    <header className="challenge-heading"><div><span className="eyebrow">PARTNER</span><h2>{labels.title}</h2><p>{labels.intro}</p></div><div className="challenge-heading-actions"><button className="primary" onClick={() => { setShowForm(x => !x); setError(''); }}><Plus size={16}/>{labels.create}</button><button className="text-button" onClick={onClose}>{labels.close}</button></div></header>
    {error && <div className="auth-error" role="alert">{error}</div>}
    {editing && <form className="challenge-form" onSubmit={saveEdit}>
      <div className="challenge-form-intro"><h3>{tr?'Meydan okumayı düzenle':'Edit challenge'}</h3></div>
      <label>{labels.name}<input name="title" defaultValue={editing.title} maxLength={120} required/></label>
      <label>{labels.description}<input name="description" defaultValue={editing.description ?? ''} maxLength={800}/></label>
      <label>{tr?'Katılımcı sınırı':'Participant limit'}<input name="capacity" type="number" min={2} max={editing.type === 'private'?2:100} defaultValue={editing.capacity} required/></label>
      <div className="challenge-form-actions"><button className="primary" disabled={busy}>{labels.logged}</button><button type="button" className="text-button" onClick={() => setEditing(null)}>{labels.cancel}</button></div>
    </form>}
    <nav className="challenge-tabs" aria-label={tr?'Meydan okuma görünümleri':'Challenge views'}>
      {([['upcoming',tr?'Aktif ve yaklaşan katılımlarım':'Joined: active and upcoming',counts.upcoming],['created',tr?'Oluşturduklarım':'Created',counts.created],['pending',tr?'Bekleyen davetler':'Invitations',counts.pending],['calendar',tr?'Takvim':'Calendar',null],['past',tr?'Sona erenler ve ayrıldıklarım':'Ended and left',counts.past]] as const).map(([key,label,count]) =>
        <button key={key} type="button" aria-current={!showAchievements && view === key?'page':undefined} onClick={() => { setShowAchievements(false); setView(key); setSelectedDay(null); }}>{label}{count !== null && <span>{count}</span>}</button>)}
      <button type="button" aria-current={showAchievements ? 'page' : undefined} onClick={() => setShowAchievements(true)}>{tr ? 'Başarılarım' : 'My achievements'}</button>
    </nav>
    {showAchievements ? <ChallengeAchievements language={language}/> : <>
    <div className="challenge-filters">
      <label>{tr?'Kategori':'Category'}<select value={categoryFilter} onChange={e => setCategoryFilter(e.target.value)}><option value="all">{tr?'Tümü':'All'}</option>{Object.entries(categories).map(([key,label]) => <option key={key} value={key}>{label}</option>)}</select></label>
      <label>{tr?'Ara':'Search'}<input type="search" value={search} onChange={e => setSearch(e.target.value)} placeholder={tr?'Başlık veya açıklama':'Title or description'}/></label>
      <label>{tr?'Tür':'Type'}<select value={typeFilter} onChange={e => setTypeFilter(e.target.value)}><option value="all">{tr?'Tümü':'All'}</option><option value="private">{labels.private}</option><option value="group">{labels.group}</option></select></label>
      <label>{tr?'Durum':'Status'}<select value={statusFilter} onChange={e => setStatusFilter(e.target.value)}><option value="all">{tr?'Tümü':'All'}</option>{(['scheduled','active','completed','cancelled'] as const).map(s => <option key={s} value={s}>{statusName(s)}</option>)}</select></label>
      <button className="text-button" type="button" onClick={() => { setSearch(''); setTypeFilter('all'); setStatusFilter('all'); setCategoryFilter('all'); }}>{tr?'Temizle':'Clear'}</button>
    </div>
    {view === 'calendar' && <div className="challenge-calendar">
      <div className="challenge-month">
        <button type="button" className="text-button" aria-label={tr?'Önceki ay':'Previous month'} onClick={() => { setMonth(new Date(month.getFullYear(),month.getMonth()-1,1)); setSelectedDay(null); }}>‹</button>
        <strong>{month.toLocaleDateString(language,{month:'long',year:'numeric'})}</strong>
        <button type="button" className="text-button" aria-label={tr?'Sonraki ay':'Next month'} onClick={() => { setMonth(new Date(month.getFullYear(),month.getMonth()+1,1)); setSelectedDay(null); }}>›</button>
      </div>
      <div className="challenge-days">
        {(tr?['Pzt','Sal','Çar','Per','Cum','Cmt','Paz']:['Mon','Tue','Wed','Thu','Fri','Sat','Sun']).map(d => <span key={d}>{d}</span>)}
        {Array.from({length:(month.getDay()+6)%7},(_,i) => <span key={'blank'+i}/>)}
        {Array.from({length:new Date(month.getFullYear(),month.getMonth()+1,0).getDate()},(_,i) => {
          const count = dayCounts[String(i+1)] ?? 0;
          return <button type="button" key={i} aria-label={`${i+1}: ${count} ${tr?'meydan okuma':'challenges'}`} aria-pressed={selectedDay === i+1} onClick={() => setSelectedDay(selectedDay === i+1?null:i+1)}>{i+1}{count > 0 && <small>{count} {tr?'etkinlik':'events'}</small>}</button>;
        })}
      </div>
    </div>}
    {showForm && <form className="challenge-form" onSubmit={create}>
      <label>{tr?'Kategori':'Category'}<select name="category" defaultValue="other">{Object.entries(categories).map(([key,label]) => <option key={key} value={key}>{label}</option>)}</select></label>
      <div className="challenge-form-intro"><h3>{tr?'Meydan okuma ayrıntıları':'Challenge details'}</h3><p>{tr?'Ne yapacağınızı ve nasıl ölçeceğinizi belirleyin.':'Describe what you will do and how to measure it.'}</p></div><label>{labels.name}<input name="title" required maxLength={120}/></label>
      <label>{labels.description}<input name="description" maxLength={800}/></label>
      <div className="challenge-field-pair"><label>{labels.type}<select value={kind} onChange={e => { setKind(e.target.value as 'private'|'group'); setInvitees([]); }}><option value="private">{labels.private}</option><option value="group">{labels.group}</option></select></label>
      <label>{labels.goal}<small>{tr?'İstersen kişisel hedeflerinden biriyle ilişkilendir.' : 'Optionally link one of your personal goals.'}</small><select name="goalId"><option value="">—</option>{goals.map(goal => <option key={goal.id} value={goal.id}>{goal.title}</option>)}</select></label></div>
      {kind === 'group' && <label>{tr?'En fazla katılımcı (sen dahil)':'Maximum participants (including you)'}<input type="number" min={2} max={100} value={capacity} onChange={e => setCapacity(Number(e.target.value))} required/></label>}
      <div className="challenge-field-pair"><label>{labels.target}<small>{tr?'Örneğin 200 sayfa için 200 yaz.' : 'For 200 pages, enter 200.'}</small><input name="targetValue" type="number" min="0.001" step="0.001" required/></label><label>{labels.unit}<small>{tr?'Neyi sayıyorsunuz? Örneğin sayfa veya km.' : 'What are you counting? For example pages or km.'}</small><input name="metricUnit" maxLength={32} placeholder={tr?'dakika, km, sayfa…':'minutes, km, pages…'} required/></label></div>
      <div className="challenge-field-pair"><label>{labels.starts}<input type="datetime-local" value={starts} onChange={e => setStarts(e.target.value)} required/></label><label>{labels.ends}<input type="datetime-local" value={ends} onChange={e => setEnds(e.target.value)} required/></label></div>
      <fieldset className="challenge-invitees"><legend>{labels.invites}</legend>{connections.length ? connections.map(person => <label key={person.userId}><input type="checkbox" checked={invitees.includes(person.userId)} onChange={() => toggleInvite(person.userId)}/>{person.displayName}</label>) : <small>{labels.noConnections}</small>}</fieldset>
      <label className="challenge-check"><input type="checkbox" name="allowLateJoin"/>{labels.late}</label>
      <label>{labels.visibility}<span className="challenge-privacy-default">{labels.participants}</span></label>
      <div className="challenge-form-actions"><button className="primary" disabled={busy}>{labels.submit}</button><button type="button" className="text-button" onClick={() => setShowForm(false)}>{labels.cancel}</button></div>
    </form>}
    {!visible.length && !showForm ? <div className="empty-state challenge-empty"><Trophy size={24}/><h3>{tr?'Bu görünümde meydan okuma yok':'No challenges in this view'}</h3></div> : <div className="challenge-list">{visible.map(item => <article className="challenge-card" key={item.id}>
      <div className="challenge-card-heading"><div><span className="eyebrow">{statusName(item.status)} · {participantStatusName(item)}</span><h3>{item.title}</h3></div><span className="challenge-type">{item.type === 'private' ? labels.private : labels.group}</span></div>
      {item.description && <p>{item.description}</p>}
      <div className="challenge-facts"><span><CalendarDays size={14}/>{new Date(item.startsAt).toLocaleString(language)} – {new Date(item.endsAt).toLocaleString(language)}</span><span>{item.acceptedCount}/{item.capacity} {labels.people}</span><span>{item.targetValue} {item.metricUnit}</span></div>
      <div className="challenge-actions">
        {item.myStatus === 'invited' && item.status !== 'completed' && item.status !== 'cancelled' && (item.status === 'scheduled' || item.allowLateJoin) && <><button className="primary" disabled={busy} onClick={() => void mutate(`/api/v1/challenges/${item.id}/invitation/accept`)}><Check size={15}/>{labels.accept}</button><button className="text-button" disabled={busy} onClick={() => void mutate(`/api/v1/challenges/${item.id}/invitation/decline`)}><X size={15}/>{labels.decline}</button></>}
        {item.myStatus === 'invited' && item.status === 'active' && !item.allowLateJoin && <small className="challenge-shared-hint">{labels.invitationClosedHint}</small>}
        {item.myStatus === 'invited' && (item.status === 'completed' || item.status === 'cancelled') && <small className="challenge-shared-hint">{tr ? 'Bu davet sona ermiş meydan okumaya ait; artık katılım kabul edilmiyor.' : 'This invitation belongs to a finished challenge, which is no longer accepting participants.'}</small>}
        {item.myStatus === 'accepted' && item.status === 'active' && <><ProgressForm labels={labels} tr={tr} unit={item.metricUnit} total={item.myProgress} busy={busy} onSubmit={entry => mutate(`/api/v1/challenges/${item.id}/progress`, entry)}/><small className="challenge-shared-hint">{labels.sharedHint}</small></>}
        {item.myStatus === 'accepted' && item.status !== 'completed' && item.status !== 'cancelled' && <button className="text-button" disabled={busy} onClick={() => setConfirmAction({ id:item.id, action:'leave' })}>{labels.leave}</button>}
        {item.myStatus === 'accepted' && <div className="challenge-progress-list"><strong>{labels.progress}: {item.myProgress} / {item.targetValue} {item.metricUnit}</strong><div className="challenge-progress-track" role="progressbar" aria-label={`${labels.progress}: ${item.myProgress} / ${item.targetValue} ${item.metricUnit}`} aria-valuemin={0} aria-valuemax={item.targetValue} aria-valuenow={Math.min(item.targetValue, item.myProgress)} aria-valuetext={tr ? `${Math.min(item.myProgress, item.targetValue)} / ${item.targetValue} ${item.metricUnit}` : `${Math.min(item.myProgress, item.targetValue)} ${item.metricUnit} of ${item.targetValue} ${item.metricUnit}`}><span style={{ width:`${Math.min(100, item.myProgress / item.targetValue * 100)}%` }}/></div>{item.awarded && <span className="challenge-award" role="status">🏅 {tr ? "Hedefe ulaştın · Özel başarı" : "Target reached · Private achievement"}</span>}{(progress[item.id] ?? []).map(entry => <span key={entry.id}><b>{entry.displayName}:</b> +{entry.value} {item.metricUnit}{entry.note ? ` · ${entry.note}` : ''}</span>)}</div>}
        {item.myStatus === 'accepted' && <small className="challenge-privacy">{labels.participants}</small>}
        {item.myStatus === 'accepted' && moreHistory[item.id] &&
          <button type="button" className="text-button" disabled={busy} onClick={() => void loadOlder(item.id)}>{tr?'Daha eski kayıtları yükle':'Load older entries'}</button>}
        <span className="challenge-actions-spacer"/>
        {item.canCancel && item.status !== 'completed' && item.status !== 'cancelled' && <button type="button" className="text-button" onClick={() => { setEditing(item); setShowForm(false); }}>{tr?'Düzenle':'Edit'}</button>}
        {item.canCancel && item.status !== 'cancelled' && item.status !== 'completed' && <button className="text-button challenge-cancel" disabled={busy} onClick={() => setConfirmAction({ id:item.id, action:'cancel' })}>{labels.stop}</button>}
        {confirmAction?.id === item.id && <div className="challenge-confirm" role="group" aria-label={tr ? 'İşlemi onayla' : 'Confirm action'}>
          <p>{confirmAction.action === 'cancel'
            ? (tr ? 'Meydan okuma herkes için iptal edilecek.' : 'This cancels the challenge for everyone.')
            : (tr ? 'Bu meydan okumadan ayrılacaksın.' : 'You will leave this challenge.')}</p>
          <button className="primary" disabled={busy} onClick={async () => {
            if (await mutate(`/api/v1/challenges/${item.id}/${confirmAction.action}`)) setConfirmAction(null);
          }}>{tr ? 'Onayla' : 'Confirm'}</button>
          <button className="text-button" disabled={busy} onClick={() => setConfirmAction(null)}>{labels.cancel}</button>
        </div>}
      </div>
    </article>)}</div>}
    {hasMore && <button type="button" className="text-button" disabled={busy} onClick={async () => {
      setBusy(true); setError('');
      try { await load(items.length); } catch { setError(labels.error); } finally { setBusy(false); }
    }}>{tr?'Daha fazla yükle':'Load more'}</button>}
    </>}
  </section>;
}

function ProgressForm({ labels, tr, unit, total, busy, onSubmit }: { labels: Record<string,string>; tr: boolean; unit: string; total: number; busy: boolean; onSubmit: (body: {value:number;note:string;sourceKey:string}) => Promise<boolean> }) {
  const [amount, setAmount] = useState('');
  const [note, setNote] = useState('');
  const value = Number(amount);
  return <form className="challenge-progress-form" onSubmit={async event => {
    event.preventDefault();
    if (await onSubmit({ value, note, sourceKey:crypto.randomUUID() })) { setAmount(''); setNote(''); }
  }}>
    <strong className="progress-form-title">{labels.record}</strong>
    <label>{tr?'Bu oturumda eklediğin':'Added this session'} ({unit})<input type="number" min="0.001" step="0.001" value={amount} onChange={e => setAmount(e.target.value)} required/></label>
    <label>{labels.note}<input value={note} onChange={e => setNote(e.target.value)} maxLength={280} placeholder={labels.note}/></label>
    {value > 0 && <small className="progress-preview" aria-live="polite">{tr?'Yeni toplam':'New total'}: {Number((total + value).toFixed(3))} {unit}</small>}
    <button className="primary" disabled={busy || value <= 0}><ArrowDownLeft size={14}/>{labels.logged}</button>
  </form>;
}
