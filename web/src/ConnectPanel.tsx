import { useEffect, useState, type FormEvent } from 'react';
import { Check, ChevronDown, MessageCircle, Search, UserRoundPlus, Users } from 'lucide-react';
import type { Language } from './i18n';
import { useAccessibleDialog } from './useAccessibleDialog';

type Profile = { displayName: string | null; bio: string | null; languages: string[]; timezone: string; discoverable: boolean };
type Person = { categories: string[]; userId: string; displayName: string; bio?: string | null; languages: string[]; matchScore: number; matchReasons: string[]; workMode: string };
type Availability = { days: number; startHour: number; endHour: number };
type MatchPreference = { languages: string[]; categories: string[]; workMode: 'any' | 'quiet' | 'lightChat';
  level: 'unspecified' | 'beginner' | 'intermediate' | 'advanced';
  desiredLevel: 'any' | 'peer' | 'moreExperienced' | 'lessExperienced'; availability: Availability; shareCategories: boolean };
type Request = { id: string; requesterUserId: string; requesterName: string; recipientUserId: string; recipientName: string; message?: string | null; createdAt: string };
type Connection = { id: string; userId: string; displayName: string; bio?: string | null; languages: string[]; conversationId: string; connectedAt: string };
type DirectMessage = { id: number; senderUserId: string; senderName: string; body: string; createdAt: string };
type Tab = 'discover' | 'requests' | 'connections';

export default function ConnectPanel({ userId, language, getCsrfToken }: { userId: string; language: Language; getCsrfToken: () => Promise<string> }) {
  const tr = language === 'tr';
  const [profile, setProfile] = useState<Profile | null>(null);
  const [people, setPeople] = useState<Person[]>([]);
  const [knownLanguages, setKnownLanguages] = useState<string[]>([]);
  const [requests, setRequests] = useState<Request[]>([]);
  const [connections, setConnections] = useState<Connection[]>([]);
  const [matchPreference, setMatchPreference] = useState<MatchPreference>({ languages: [], categories: [], workMode: 'any', level: 'unspecified', desiredLevel: 'any', shareCategories: false, availability: { days: 0, startHour: 9, endHour: 17 } });
  const [languageDraft, setLanguageDraft] = useState('');
  const [showMatchSettings, setShowMatchSettings] = useState(false);
  const [activeConversation, setActiveConversation] = useState<Connection | null>(null);
  const [messages, setMessages] = useState<DirectMessage[]>([]);
  const [draft, setDraft] = useState('');
  const [tab, setTab] = useState<Tab>('discover');
  const [query, setQuery] = useState('');
  const [interestFilter, setInterestFilter] = useState('all');
  const [languageFilter, setLanguageFilter] = useState('all');
  const [sort, setSort] = useState('match');
  const [showProfile, setShowProfile] = useState(false);
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const chatDialogRef = useAccessibleDialog(!!activeConversation, () => { setActiveConversation(null); setMessages([]); });

  function discoveryUrl() {
    const params = new URLSearchParams();
    if (interestFilter !== 'all') params.set('category', interestFilter);
    if (languageFilter !== 'all') params.set('language', languageFilter);
    if (query.trim()) params.set('search', query.trim());
    if (sort === 'name') params.set('byName', 'true');
    return '/api/v1/connect/discover' + (params.size ? '?' + params.toString() : '');
  }
  function updatePeople(rows: Person[]) {
    setPeople(rows);
    setKnownLanguages(current => Array.from(new Set([...current, ...rows.flatMap(p => p.languages.map(l => l.toLowerCase()))])).sort());
  }
  async function refresh() {
    setError('');
    const responses = await Promise.all([
      fetch('/api/v1/me/profile', { credentials: 'include' }),
      fetch(discoveryUrl(), { credentials: 'include' }),
      fetch('/api/v1/connect/requests', { credentials: 'include' }),
      fetch('/api/v1/connect/connections', { credentials: 'include' }),
      fetch('/api/v1/connect/preferences', { credentials: 'include' }),
    ]);
    if (responses.some(response => !response.ok)) throw new Error();
    const [profileData, peopleData, requestData, connectionData, preferenceData] = await Promise.all(responses.map(response => response.json()));
    setProfile(profileData as Profile); updatePeople(peopleData as Person[]); setRequests(requestData as Request[]); setConnections(connectionData as Connection[]);
    setMatchPreference(preferenceData as MatchPreference);
    setLanguageDraft((preferenceData as MatchPreference).languages.join(', '));
  }

  useEffect(() => { void refresh().catch(() => setError(tr ? 'Sayfa yüklenemedi. Yeniden deneyin.' : 'This page could not load. Please try again.')).finally(() => setLoading(false)); }, [userId]);

  useEffect(() => {
    const controller = new AbortController();
    const timeout = window.setTimeout(() => {
      fetch(discoveryUrl(), { credentials: 'include', signal: controller.signal })
        .then(r => { if (!r.ok) throw new Error(); return r.json() as Promise<Person[]>; })
        .then(updatePeople)
        .catch(() => { if (!controller.signal.aborted) setError(tr ? 'Kişiler yüklenemedi.' : 'Could not load people.'); });
    }, 200);
    return () => { window.clearTimeout(timeout); controller.abort(); };
  }, [interestFilter, languageFilter, query, sort, userId]);
  async function refreshMessages(conversation: Connection) {
    const response = await fetch(`/api/v1/connect/conversations/${conversation.conversationId}/messages?take=100`, { credentials: 'include' });
    if (!response.ok) throw new Error();
    setMessages(await response.json() as DirectMessage[]);
  }

  useEffect(() => {
    if (!activeConversation) return;
    void refreshMessages(activeConversation).catch(() => setError(tr ? 'Sohbet yüklenemedi.' : 'Could not load conversation.'));
    const interval = window.setInterval(() => { void refreshMessages(activeConversation).catch(() => undefined); }, 6000);
    return () => window.clearInterval(interval);
  }, [activeConversation?.conversationId]);

  async function sendDirectMessage(event: FormEvent) {
    event.preventDefault();
    if (!activeConversation || !draft.trim()) return;
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/connect/conversations/${activeConversation.conversationId}/messages`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ body: draft }) });
      if (!response.ok) throw new Error();
      setDraft(''); await refreshMessages(activeConversation);
    } catch { setError(tr ? 'Mesaj gönderilemedi. Bağlantı veya engelleme durumunu kontrol edin.' : 'Could not send message. Check the connection or block status.'); }
    finally { setBusy(false); }
  }

  async function saveProfile(nextDiscoverable = profile?.discoverable ?? false) {
    if (!profile) return;
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch('/api/v1/me/profile', { method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ ...profile, timezone: profile.timezone || Intl.DateTimeFormat().resolvedOptions().timeZone, discoverable: nextDiscoverable }) });
      if (!response.ok) throw new Error();
      await refresh();
    } catch { setError(tr ? 'Profil ayarı kaydedilemedi.' : 'Could not save this profile setting.'); }
    finally { setBusy(false); }
  }

  async function sendRequest(person: Person) {
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch('/api/v1/connect/requests', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ recipientUserId: person.userId }) });
      if (!response.ok) throw new Error();
      setTab('requests'); await refresh();
    } catch { setError(tr ? 'İstek gönderilemedi. Bu kişiyle bekleyen bir isteğiniz olabilir.' : 'Could not send request. One may already be pending.'); }
    finally { setBusy(false); }
  }

  async function saveMatchPreference() {
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch('/api/v1/connect/preferences', { method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ ...matchPreference, languages: languageDraft.split(',').map(value => value.trim()).filter(Boolean).slice(0, 5) }) });
      if (!response.ok) throw new Error();
      await refresh(); setShowMatchSettings(false);
    } catch { setError(tr ? 'Eşleşme tercihleri kaydedilemedi.' : 'Could not save matching preferences.'); }
    finally { setBusy(false); }
  }

  async function endConnection(connection: Connection) {
    if (!window.confirm(tr ? `${connection.displayName} ile bağlantıyı kesmek istiyor musun? Özel sohbet erişimi de kapanacak.` : `End your connection with ${connection.displayName}? Private chat access will close too.`)) return;
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/connect/connections/${connection.id}`, { method: 'DELETE', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } });
      if (!response.ok) throw new Error();
      await refresh();
    } catch { setError(tr ? 'Bağlantı sonlandırılamadı.' : 'Could not end this connection.'); }
    finally { setBusy(false); }
  }

  async function decide(request: Request, action: 'accept' | 'decline' | 'withdraw') {
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/connect/requests/${request.id}/${action}`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } });
      if (!response.ok) throw new Error();
      if (action === 'accept') setTab('connections');
      await refresh();
    } catch { setError(tr ? 'İşlem tamamlanamadı. İsteğin durumu değişmiş olabilir.' : 'Could not complete this action. The request may have changed.'); }
    finally { setBusy(false); }
  }

  const incoming = requests.filter(request => request.recipientUserId === userId);
  const outgoing = requests.filter(request => request.requesterUserId === userId);
  const visiblePeople = people;
  const categoryNames: Record<string, string> = tr
    ? { fitness:'Spor ve açık hava',language:'Dil pratiği',learning:'Öğrenme',creative:'Yaratıcı uğraşlar',reading:'Okuma ve yazma',career:'Kariyer ve projeler',wellbeing:'İyi yaşam',social:'Sosyal etkinlikler' }
    : { fitness:'Fitness & outdoors',language:'Language practice',learning:'Learning',creative:'Creative activities',reading:'Reading & writing',career:'Career & projects',wellbeing:'Wellbeing',social:'Social activities' };
  const formatReason = (reason: string) => reason.startsWith('shared-category:') ? `${tr ? 'Ortak ilgi' : 'Shared interest'}: ${reason.split(':')[1].split(',').map(key => categoryNames[key] ?? key).join(', ')}` : reason.startsWith('shared-language:') ? `${tr ? 'Ortak dil' : 'Shared language'}: ${reason.split(':')[1].toUpperCase()}` : reason === 'availability-overlap' ? (tr ? 'Uygun saatler örtüşüyor' : 'Overlapping availability') : reason === 'preferred-level' ? (tr ? 'Seviye tercihinle uyumlu' : 'Fits your level preference') : reason === 'similar-work-mode' ? (tr ? 'Benzer çalışma tarzı' : 'Similar work style') : (tr ? 'Farklı alanlardan tanışmaya açık' : 'Open to cross-category connections');

  return <section className="connect-panel" id="people">
    <header className="connect-header"><span className="eyebrow">{tr ? 'BİRLİKTE İLERLE' : 'MOVE FORWARD TOGETHER'}</span><h2>{tr ? 'Çalışma arkadaşı bul' : 'Find a partner'}</h2><p>{tr ? 'Bir hedefi paylaş, birlikte ilerleyebileceğin insanlarla tanış.' : 'Share a goal and meet people you can make progress with.'}</p></header>
    {error && !activeConversation && <div className="notice" role="alert">{error}<button type="button" onClick={() => void refresh()}>{tr ? 'Yenile' : 'Refresh'}</button></div>}
    {loading ? <div className="loading-card">{tr ? 'Yükleniyor…' : 'Loading…'}</div> : <>
      <div className={`connect-profile-summary ${profile?.discoverable ? 'is-visible' : ''}`}>
        <div className="connect-profile-icon"><Users size={18}/></div>
        <div className="connect-profile-status"><strong>{profile?.discoverable ? (tr ? 'Profilin keşfedilebilir' : 'Your profile is discoverable') : (tr ? 'Profilin gizli' : 'Your profile is private')} </strong><span>{profile?.discoverable ? (tr ? 'Diğer üyeler seni keşfedebilir.' : 'Other members can find you.') : (tr ? 'İstek almak ve kişileri görmek için profilini aç.' : 'Turn on your profile to see people and receive requests.')}</span></div>
        <button className={profile?.discoverable ? 'connect-visibility-button is-on' : 'primary connect-visibility-button'} disabled={busy || !profile} onClick={() => void saveProfile(!profile?.discoverable)}>{profile?.discoverable ? (tr ? 'Görünürlüğü kapat' : 'Turn off') : (tr ? 'Görünürlüğü aç' : 'Turn on')}</button>
        <button className="connect-profile-edit" onClick={() => setShowProfile(open => !open)} aria-expanded={showProfile}><span>{tr ? 'Profil bilgileri' : 'Profile details'}</span><ChevronDown size={16}/></button>
        {showProfile && profile && <div id="match-profile-editor" className="connect-profile-editor"><label>{tr ? 'Görünen ad' : 'Display name'}<input maxLength={50} value={profile.displayName ?? ''} onChange={event => setProfile({ ...profile, displayName: event.target.value })} placeholder={tr ? 'Örn. Deniz' : 'For example, Alex'} /></label><label>{tr ? 'Diller (virgülle ayır)' : 'Languages (comma separated)'}<input maxLength={70} value={profile.languages.join(', ')} onChange={event => setProfile({ ...profile, languages: event.target.value.split(',').map(item => item.trim()).filter(Boolean).slice(0, 5) })} placeholder="English, Türkçe" /></label><label>{tr ? 'Saat dilimi' : 'Time zone'}<input value={profile.timezone} onChange={event => setProfile({ ...profile, timezone: event.target.value })} placeholder="Europe/Istanbul" /></label><button className="text-button" disabled={busy} onClick={() => void saveProfile()}>{tr ? 'Değişiklikleri kaydet' : 'Save changes'}</button><small>{tr ? 'E-posta adresin hiçbir zaman gösterilmez.' : 'Your email address is never shown.'}</small></div>}
      </div>
      <nav className="connect-tabs" aria-label={tr ? 'Çalışma arkadaşı bölümleri' : 'Partner sections'}>
        <button type="button" className={tab === 'discover' ? 'active' : ''} aria-current={tab === 'discover' ? 'page' : undefined} onClick={() => setTab('discover')}>{tr ? 'Kişileri keşfet' : 'Discover'}<span>{people.length}</span></button>
        <button type="button" className={tab === 'requests' ? 'active' : ''} aria-current={tab === 'requests' ? 'page' : undefined} onClick={() => setTab('requests')}>{tr ? 'İstekler' : 'Requests'}<span>{incoming.length + outgoing.length}</span></button>
        <button type="button" className={tab === 'connections' ? 'active' : ''} aria-current={tab === 'connections' ? 'page' : undefined} onClick={() => setTab('connections')}>{tr ? 'Bağlantılar' : 'Connections'}<span>{connections.length}</span></button>
      </nav>

      {tab === 'discover' && <div className="connect-tab-content">
        {!profile?.discoverable ? <div className="connect-empty-state"><div className="connect-empty-icon"><Search size={22}/></div><h3>{tr ? 'Önce profilini keşfe aç' : 'Make your profile discoverable first'}</h3><p>{tr ? 'Görünürlüğünü açtığında bu alanda çalışma arkadaşı profillerini görebilirsin. İstediğin zaman tekrar gizleyebilirsin.' : 'When you turn on visibility, you can browse potential partners here. You can hide your profile again at any time.'}</p><button className="primary" disabled={busy} onClick={() => void saveProfile(true)}>{tr ? 'Profilimi keşfe aç' : 'Make my profile discoverable'}</button></div> : <>
          <div className="connect-discover-toolbar"><div><h3>{tr ? 'Birlikte çalışabileceğin kişiler' : 'People you could work with'}</h3><p>{tr ? 'Kategori fark etmez; öneriler dil ve çalışma tarzı tercihlerini dikkate alır.' : 'People can work across categories. Suggestions consider your language and work-style preferences.'}</p></div><label className="connect-search"><Search size={17}/><input value={query} onChange={event => setQuery(event.target.value)} aria-label={tr ? 'İsim veya ilgi alanı ara' : 'Search name or interests'} placeholder={tr ? 'İsim veya ilgi alanı ara' : 'Search name or interests'} />{query && <button type="button" aria-label={tr?'Aramayı temizle':'Clear search'} className="text-button" onClick={() => setQuery('')}>×</button>}</label></div>
          <div className="match-settings"><button type="button" className="match-settings-button" aria-expanded={showMatchSettings} onClick={() => setShowMatchSettings(open => !open)}>{tr ? 'Eşleşme tercihleri' : 'Matching preferences'}<ChevronDown size={16} className={showMatchSettings?'is-open':''}/></button>{showMatchSettings && <div className="match-settings-form"><fieldset className="match-category-select"><legend>{tr ? 'Birlikte yapmak istediklerin' : 'What would you like to do together?'}</legend>{[['fitness','Spor ve açık hava','Fitness & outdoors'],['language','Dil pratiği','Language practice'],['learning','Bir şeyler öğrenme','Learning'],['creative','Yaratıcı uğraşlar','Creative activities'],['reading','Okuma ve yazma','Reading & writing'],['career','Kariyer ve projeler','Career & projects'],['wellbeing','İyi yaşam','Wellbeing'],['social','Sosyal etkinlikler','Social activities']].map(([key,trLabel,enLabel]) => <label key={key} className="match-category-option"><input type="checkbox" checked={matchPreference.categories.includes(key)} onChange={event => setMatchPreference(current => ({ ...current, categories: event.target.checked ? [...current.categories,key] : current.categories.filter(value => value !== key) }))}/><span>{tr ? trLabel : enLabel}</span></label>)}</fieldset><label>{tr ? 'Tercih ettiğin diller' : 'Preferred languages'}<input value={languageDraft} onChange={event => setLanguageDraft(event.target.value)} placeholder="English, Türkçe" /></label><label>{tr ? 'Çalışma tarzı (isteğe bağlı)' : 'Work style (optional)'}<select value={matchPreference.workMode} onChange={event => setMatchPreference(current => ({ ...current, workMode: event.target.value as MatchPreference['workMode'] }))}><option value="any">{tr ? 'Fark etmez' : 'No preference'}</option><option value="quiet">{tr ? 'Sessiz odak' : 'Quiet focus'}</option><option value="lightChat">{tr ? 'Ara sıra sohbet' : 'Light chat'}</option></select></label><label className="match-category-option"><input type="checkbox" checked={matchPreference.shareCategories}
          onChange={e => setMatchPreference(c => ({ ...c, shareCategories: e.target.checked }))}/>
          {tr ? 'Seçtiğim kategoriler keşif filtrelerinde görünsün' : 'Show my selected categories in discovery filters'}</label>
        <fieldset className="match-category-select"><legend>{tr ? 'Seviye ve beklenti (isteğe bağlı)' : 'Level and preference (optional)'}</legend>
          <label>{tr ? 'Seçtiğin etkinliklerde genel seviyen' : 'Your overall level in the selected activities'}
            <select value={matchPreference.level} onChange={e => setMatchPreference(c => ({ ...c, level: e.target.value as MatchPreference['level'] }))}>
              {([['unspecified',tr?'Belirtmek istemiyorum':'Unspecified'],['beginner',tr?'Başlangıç':'Beginner'],['intermediate',tr?'Orta':'Intermediate'],['advanced',tr?'İleri':'Advanced']] as const).map(([v,l]) => <option key={v} value={v}>{l}</option>)}
            </select></label>
          <label>{tr ? 'Partnerde tercih ettiğin seviye' : 'Preferred partner level'}
            <select value={matchPreference.desiredLevel} onChange={e => setMatchPreference(c => ({ ...c, desiredLevel: e.target.value as MatchPreference['desiredLevel'] }))}>
              {([['any',tr?'Fark etmez':'No preference'],['peer',tr?'Benzer seviye':'Similar level'],['moreExperienced',tr?'Daha deneyimli':'More experienced'],['lessExperienced',tr?'Daha az deneyimli':'Less experienced']] as const).map(([v,l]) => <option key={v} value={v}>{l}</option>)}
            </select></label>
        </fieldset>
        <fieldset className="match-category-select"><legend>{tr ? 'Haftalık uygunluk (isteğe bağlı)' : 'Weekly availability (optional)'}</legend>
          <small>{tr ? 'Profilindeki saat dilimine göre değerlendirilir. Gün seçmezsen uygunluk puanlanmaz.' : 'Uses your profile time zone. No selected days means availability is not scored.'}</small>
          <div className="match-timezone-note">{tr ? 'Saat dilimin' : 'Your time zone'} · {profile?.timezone ?? 'UTC'}
            <button type="button" className="text-button" onClick={() => {
              setShowProfile(true);
              window.setTimeout(() => document.getElementById('match-profile-editor')?.scrollIntoView({ block: 'center' }), 0);
            }}>{tr ? 'Profilden düzenle' : 'Edit in profile'}</button>
          </div>
          {((tr ? ['Pzt','Sal','Çar','Per','Cum','Cmt','Paz'] : ['Mon','Tue','Wed','Thu','Fri','Sat','Sun'])).map((day,i) =>
            <label key={day} className="match-category-option"><input type="checkbox" checked={!!(matchPreference.availability.days & (1 << i))}
              onChange={e => setMatchPreference(c => ({ ...c, availability: { ...c.availability, days: e.target.checked ? c.availability.days | (1 << i) : c.availability.days & ~(1 << i) } }))}/>{day}</label>)}
          <label>{tr ? 'Başlangıç saati' : 'Start hour'}<select value={matchPreference.availability.startHour} onChange={e => setMatchPreference(c => ({ ...c, availability: { ...c.availability, startHour: Number(e.target.value) } }))}>
            {Array.from({length: 24}, (_,i) => <option key={i} value={i}>{String(i).padStart(2,'0')}:00</option>)}</select></label>
          <label>{tr ? 'Bitiş saati' : 'End hour'}<select value={matchPreference.availability.endHour} onChange={e => setMatchPreference(c => ({ ...c, availability: { ...c.availability, endHour: Number(e.target.value) } }))}>
            {Array.from({length: 24}, (_,i) => <option key={i+1} value={i+1}>{String(i+1).padStart(2,'0')}:00</option>)}</select></label>
          {matchPreference.availability.startHour >= matchPreference.availability.endHour && <p role="alert">{tr ? 'Bitiş saati başlangıçtan sonra olmalı.' : 'End time must be after start time.'}</p>}
        </fieldset>
        <button className="primary" disabled={busy || matchPreference.availability.startHour >= matchPreference.availability.endHour} onClick={() => void saveMatchPreference()}>{tr ? 'Tercihleri kaydet' : 'Save preferences'}</button><small>{tr ? 'Seçtiğin aktiviteler öneri sırasını etkiler; diğer alanlardan insanlarla tanışman engellenmez.' : 'Selected activities influence ranking; people from other areas can still appear.'}</small></div>}</div>
          <div className="connect-discovery-filters">
            <label>{tr?'Kategori':'Category'}<select value={interestFilter} onChange={e => setInterestFilter(e.target.value)}><option value="all">{tr?'Tümü':'All'}</option>{Object.entries(categoryNames).map(([key,label]) => <option key={key} value={key}>{label}</option>)}</select></label>
            <label>{tr?'Dil':'Language'}<select value={languageFilter} onChange={e => setLanguageFilter(e.target.value)}><option value="all">{tr?'Tümü':'All'}</option>{knownLanguages.map(l => <option key={l} value={l}>{l.toUpperCase()}</option>)}</select></label>
            <label>{tr?'Sıralama':'Sort'}<select value={sort} onChange={e => setSort(e.target.value)}><option value="match">{tr?'Uyuma göre':'Match score'}</option><option value="name">{tr?'İsme göre':'Name'}</option></select></label>
            <button type="button" className="text-button" onClick={() => { setQuery(''); setInterestFilter('all'); setLanguageFilter('all'); setSort('match'); }}>{tr?'Temizle':'Clear'}</button>
          </div>
          {visiblePeople.length ? <div className="connect-people-grid">{visiblePeople.map(person => <article className="connect-person-card" key={person.userId}><div className="connect-person-avatar">{person.displayName.slice(0, 1).toLocaleUpperCase()}</div><div className="connect-person-details"><h4>{person.displayName}</h4>{person.bio && <p>{person.bio}</p>}<div className="connect-language-tags">{person.languages.map(item => <span key={item}>{item.toUpperCase()}</span>)}</div><div className="match-reasons">{person.matchReasons.map(reason => <small key={reason}>{formatReason(reason)}</small>)}</div></div><button className="primary" disabled={busy} onClick={() => void sendRequest(person)}><UserRoundPlus size={16}/>{tr ? 'İstek gönder' : 'Send request'}</button></article>)}</div> : <div className="connect-empty-state compact"><h3>{query ? (tr ? 'Eşleşen profil bulunamadı' : 'No profiles match your search') : (tr ? 'Şimdilik yeni profil yok' : 'No profiles to show yet')}</h3><p>{tr ? 'Yeni kişiler katıldıkça burada görünecek.' : 'New people will appear here as they join.'}</p></div>}
        </>}
      </div>}

      {tab === 'requests' && <div className="connect-tab-content"><div className="connect-request-columns"><section><h3>{tr ? 'Gelen istekler' : 'Received'}</h3>{incoming.length ? incoming.map(request => <article className="connect-request-card" key={request.id}><div className="connect-person-avatar small">{request.requesterName.slice(0, 1).toLocaleUpperCase()}</div><div><strong>{request.requesterName}</strong>{request.message && <p>{request.message}</p>}</div><div className="connect-request-actions"><button className="primary" disabled={busy} onClick={() => void decide(request, 'accept')}><Check size={15}/>{tr ? 'Kabul et' : 'Accept'}</button><button className="text-button" disabled={busy} onClick={() => void decide(request, 'decline')}>{tr ? 'Reddet' : 'Decline'}</button></div></article>) : <p className="connect-muted">{tr ? 'Henüz gelen istek yok.' : 'No received requests yet.'}</p>}</section><section><h3>{tr ? 'Gönderilen istekler' : 'Sent'}</h3>{outgoing.length ? outgoing.map(request => <article className="connect-request-card" key={request.id}><div className="connect-person-avatar small">{request.recipientName.slice(0, 1).toLocaleUpperCase()}</div><div><strong>{request.recipientName}</strong><p>{tr ? 'Yanıt bekleniyor' : 'Waiting for a response'}</p></div><button className="text-button" disabled={busy} onClick={() => void decide(request, 'withdraw')}>{tr ? 'Geri çek' : 'Withdraw'}</button></article>) : <p className="connect-muted">{tr ? 'Gönderdiğin istek yok.' : 'No sent requests.'}</p>}</section></div></div>}

      {tab === 'connections' && <div className="connect-tab-content">{connections.length ? <div className="connect-people-grid">{connections.map(connection => <article className="connect-person-card" key={connection.id}><div className="connect-person-avatar"><MessageCircle size={18}/></div><div className="connect-person-details"><h4>{connection.displayName}</h4><p>{tr ? 'Bağlantı kuruldu' : 'Connected'} · {new Date(connection.connectedAt).toLocaleDateString(language)}</p></div><button className="text-button" onClick={() => { setActiveConversation(connection); setShowProfile(true); }}>{tr ? 'Profili incele' : 'View profile'}</button><button className="primary" onClick={() => { setActiveConversation(connection); setShowProfile(false); }}><MessageCircle size={16}/>{tr ? 'Mesajlaş' : 'Message'}</button><button className="disconnect-link" disabled={busy} onClick={() => void endConnection(connection)}>{tr ? 'Bağlantıyı kes' : 'End connection'}</button></article>)}</div> : <div className="connect-empty-state compact"><h3>{tr ? 'Henüz bağlantın yok' : 'No connections yet'}</h3><p>{tr ? 'Bir istek kabul edildiğinde bağlantıların burada görünür.' : 'When a request is accepted, your connection will appear here.'}</p><button className="text-button" onClick={() => setTab('discover')}>{tr ? 'Kişileri keşfet' : 'Discover people'}</button></div>}</div>}
      {activeConversation && <div className="direct-chat-overlay" onMouseDown={event => { if (event.target === event.currentTarget) { setActiveConversation(null); setMessages([]); } }}><section ref={chatDialogRef} className="direct-chat-window" role="dialog" aria-modal="true" aria-label={tr ? `${activeConversation.displayName} ile sohbet` : `Chat with ${activeConversation.displayName}`}><header className="direct-chat-header"><div className="connect-person-avatar">{activeConversation.displayName.slice(0,1).toLocaleUpperCase()}</div><div><strong>{activeConversation.displayName}</strong><button type="button" className="text-link" onClick={() => setShowProfile(open => !open)}>{tr ? 'Profili incele' : 'View profile'}</button></div><button type="button" className="dialog-close" aria-label={tr ? 'Sohbeti kapat' : 'Close chat'} onClick={() => { setActiveConversation(null); setMessages([]); }}>×</button></header>{error && <div className="notice" role="alert">{error}</div>}{showProfile && <aside className="direct-profile-card"><h3>{activeConversation.displayName}</h3><p>{activeConversation.bio || (tr ? 'Henüz biyografi eklenmemiş.' : 'No bio added yet.')}</p>{activeConversation.languages.length > 0 && <small>{activeConversation.languages.join(' · ').toUpperCase()}</small>}</aside>}<div className="direct-chat-messages" role="log" aria-live="polite" aria-relevant="additions text" aria-label={tr ? 'Sohbet mesajları' : 'Conversation messages'}>{messages.map(item => <article key={item.id} className={`direct-message ${item.senderUserId === userId ? 'mine' : ''}`}><small>{item.senderUserId === userId ? (tr ? 'Sen' : 'You') : item.senderName} · {new Date(item.createdAt).toLocaleTimeString(language, { hour: '2-digit', minute: '2-digit' })}</small><p>{item.body}</p></article>)}{messages.length === 0 && <p className="connect-muted">{tr ? 'Sohbeti başlatmak için bir mesaj gönder.' : 'Send a message to start the conversation.'}</p>}</div><form className="direct-chat-compose" onSubmit={sendDirectMessage}><textarea maxLength={1000} rows={2} value={draft} onChange={event => setDraft(event.target.value)} placeholder={tr ? 'Mesajını yaz…' : 'Write a message…'} aria-label={tr ? 'Mesaj' : 'Message'} /><button className="primary" disabled={busy || !draft.trim()}>{tr ? 'Gönder' : 'Send'}</button></form><small className="connect-chat-note">{tr ? 'Yalnızca bu bağlantının katılımcıları sohbeti görebilir.' : 'Only members of this connection can read this chat.'}</small></section></div>}
    </>}
  </section>;
}
