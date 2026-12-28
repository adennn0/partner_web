import { useCallback, useEffect, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { ArrowDown, Heart, Send } from 'lucide-react';
import { HubConnectionBuilder, HubConnectionState, type HubConnection } from '@microsoft/signalr';
import { drainAfter, mergeById } from './roomMessageSync';
import type { Language } from './i18n';

type Participant = { userId: string; displayName?: string | null };
type RoomMessage = { id: number; senderId: string; senderName?: string | null; recipientId?: string | null; recipientName?: string | null; kind: 'chat' | 'emote'; content: string; createdAt: string };
type RoomReport = { id: string; reporterName: string; targetName?: string | null; messageContent?: string | null; reason: string; details?: string | null; status: 'pending' | 'dismissed' | 'actionTaken'; createdAt: string };

type Props = {
  roomId: string;
  userId: string;
  language: Language;
  getCsrfToken: () => Promise<string>;
  isRoomOwner: boolean;
  receiveFocusEmotes: boolean;
  onReceiveFocusEmotesChange: (value: boolean) => void;
  onParticipantRemoved: () => void;
};

export default function FocusRoomChat({ roomId, userId, language, getCsrfToken, isRoomOwner, receiveFocusEmotes, onReceiveFocusEmotesChange, onParticipantRemoved }: Props) {
  const tr = language === 'tr';
  const [participants, setParticipants] = useState<Participant[]>([]);
  const [messages, setMessages] = useState<RoomMessage[]>([]);
  const [draft, setDraft] = useState('');
  const [recipientId, setRecipientId] = useState('');
  const [error, setError] = useState('');
  const [hasOlder, setHasOlder] = useState(false);
  const [loaded, setLoaded] = useState(false);
  const [busy, setBusy] = useState(false);
  const [live, setLive] = useState(false);
  const [reportTarget, setReportTarget] = useState<{ messageId?: number; userId?: string } | null>(null);
  const [reportReason, setReportReason] = useState('harassment');
  const [reportDetails, setReportDetails] = useState('');
  const [reports, setReports] = useState<RoomReport[]>([]);
  const [showReports, setShowReports] = useState(false);
  const [safetyError, setSafetyError] = useState('');
  const [safetyNotice, setSafetyNotice] = useState('');
  const [blockedUserIds, setBlockedUserIds] = useState<string[]>([]);
  const [mutedAt, setMutedAt] = useState<string | null>(null);
  const messagesRef = useRef<RoomMessage[]>([]);
  const listRef = useRef<HTMLDivElement>(null);
  const followLatest = useRef(true);
  const previousHeight = useRef<number | null>(null);
  const [newBelow, setNewBelow] = useState(false);
  const [historyBusy, setHistoryBusy] = useState(false);
  const [syncError, setSyncError] = useState(false);
  const retrySync = useRef<() => void>(() => {});
  const labels = {
    chat: tr ? 'Oda sohbeti' : 'Room chat',
    placeholder: tr ? 'Odaya mesaj yaz…' : 'Write a message to the room…',
    send: tr ? 'Gönder' : 'Send',
    people: tr ? 'Odada' : 'In this room',
    choose: tr ? 'Kime destek göndermek istersin?' : 'Who would you like to encourage?',
    keepUp: tr ? 'Devam et!' : 'Keep it up!',
    youGotThis: tr ? 'Başarabilirsin!' : 'You’ve got this!',
    niceWork: tr ? 'Güzel iş!' : 'Nice work!',
    showEmotes: tr ? 'Destek emojilerini göster' : 'Show encouragement',
    muteRoom: tr ? 'Sohbeti sessize al' : 'Mute room chat',
    unmuteRoom: tr ? 'Sohbet sesini aç' : 'Unmute room chat',
    mutedNotice: tr ? 'Sohbet sessizde. Yeni mesajlar burada gizlenir; sesi açınca tekrar görebilirsin.' : 'Room chat is muted. New messages are hidden here and will reappear when you unmute.',
    muteFailed: tr ? 'Sohbet tercihi kaydedilemedi.' : 'Could not save the chat preference.',
    earlier: tr ? 'Önceki mesajları yükle' : 'Load earlier messages',
    member: tr ? 'Katılımcı' : 'Room member',
    loading: tr ? 'Sohbet yükleniyor…' : 'Loading chat…',
    empty: tr ? 'Henüz mesaj yok. Kısa bir merhaba ile başlat.' : 'No messages yet. Start with a quick hello.',
    live: tr ? 'Canlı' : 'Live',
    reconnecting: tr ? 'Bağlanıyor' : 'Connecting',
    report: tr ? 'Bildir' : 'Report',
    reportParticipant: tr ? 'Katılımcıyı bildir' : 'Report participant',
    blockUser: tr ? 'Kullanıcıyı engelle' : 'Block user',
    unblockUser: tr ? 'Engeli kaldır' : 'Unblock user',
    blockSaved: tr ? 'Engelleme tercihin kaydedildi.' : 'Block preference saved.',
    blockFailed: tr ? 'Engelleme tercihi kaydedilemedi.' : 'Could not save block preference.',
    reportTitle: tr ? 'Neden bildiriyorsun?' : 'Why are you reporting this?',
    details: tr ? 'İsteğe bağlı açıklama' : 'Optional details',
    submitReport: tr ? 'Bildirimi gönder' : 'Send report',
    reportSent: tr ? 'Bildirimin oda sahibine iletildi.' : 'Your report was sent to the room owner.',
    reports: tr ? 'Güvenlik bildirimleri' : 'Safety reports',
    noReports: tr ? 'Bekleyen bildirim yok.' : 'No open reports.',
    dismiss: tr ? 'Reddet' : 'Dismiss',
    remove: tr ? 'Oturumdan çıkar' : 'Remove from session',
    pending: tr ? 'İnceleniyor' : 'Pending',
    reportFailed: tr ? 'Bildirim gönderilemedi.' : 'Could not submit the report.',
    reviewFailed: tr ? 'Moderasyon işlemi tamamlanamadı.' : 'Moderation action failed.',
    target: tr ? 'Bildirilen' : 'Reported',
    reasonLabels: {
      harassment: tr ? 'Taciz veya zorbalık' : 'Harassment or bullying',
      hateOrAbuse: tr ? 'Nefret söylemi veya hakaret' : 'Hate or abusive content',
      sexualContent: tr ? 'Cinsel içerik' : 'Sexual content',
      spam: tr ? 'Spam' : 'Spam',
      disruption: tr ? 'Odayı rahatsız etme' : 'Disruptive behavior',
      other: tr ? 'Diğer' : 'Other',
    } as Record<string, string>,
    failed: tr ? 'Sohbet yüklenemedi. Odada olduğundan emin ol ve tekrar dene.' : 'Chat could not be loaded. Make sure you are in the room and retry.',
    sendFailed: tr ? 'Mesaj gönderilemedi. Biraz bekleyip tekrar dene.' : 'Message could not be sent. Wait a moment and retry.',
  };

  const commitMessages = useCallback((update: RoomMessage[] | ((current: RoomMessage[]) => RoomMessage[])) => {
    setMessages(current => {
      const next = typeof update === 'function' ? update(current) : update;
      messagesRef.current = next;
      return next;
    });
  }, []);

  const readMessages = useCallback(async (afterId?: number, beforeId?: number) => {
    const params = new URLSearchParams({ take: '50' });
    if (afterId !== undefined) params.set('afterId', String(afterId));
    if (beforeId) params.set('beforeId', String(beforeId));
    const response = await fetch(`/api/v1/focus/rooms/${roomId}/messages?${params}`, { credentials: 'include' });
    if (!response.ok) throw new Error();
    return await response.json() as RoomMessage[];
  }, [roomId]);

  useEffect(() => {
    let cancelled = false;
    let connection: HubConnection | undefined;
    let cursor = 0;
    let initialized = false;
    let syncing = false;
    let requested = false;
    let starting = false;
    let detailsLoaded = false;
    let detailsLoading = false;
    const accept = (page: RoomMessage[]) => {
      if (cancelled) return;
      if (!followLatest.current) setNewBelow(true);
      commitMessages(current => mergeById(current, page));
    };
    const sync = async () => {
      requested = true;
      if (syncing || !initialized || cancelled) return;
      syncing = true;
      try {
        while (requested && !cancelled) {
          requested = false;
          cursor = await drainAfter(cursor, after => readMessages(after), accept, () => cancelled);
        }
        if (!cancelled) setSyncError(false);
      } catch (error) {
        if (!cancelled) setSyncError(true);
        throw error;
      } finally { syncing = false; }
    };
    const load = async () => {
      const page = await readMessages();
      if (cancelled) return;
      commitMessages(current => mergeById(current, page));
      cursor = page.at(-1)?.id ?? 0;
      initialized = true;
      setHasOlder(page.length === 50);
      setLoaded(true);
      setError('');
    };
    const loadRoomDetails = async () => {
      const participantResponse = await fetch(`/api/v1/focus/rooms/${roomId}/participants`, { credentials: 'include' });
      if (!participantResponse.ok || cancelled) return;
      const members = await participantResponse.json() as Participant[];
      if (cancelled) return;
      setParticipants(members);
      setRecipientId(current => current && members.some(x => x.userId === current && current !== userId) ? current : members.find(x => x.userId !== userId)?.userId ?? '');
      const muteResponse = await fetch(`/api/v1/focus/rooms/${roomId}/mute`, { credentials: 'include' });
      if (muteResponse.ok && !cancelled) setMutedAt((await muteResponse.json() as { mutedAt: string | null }).mutedAt);
      const blockResponse = await fetch('/api/v1/me/blocks', { credentials: 'include' });
      if (blockResponse.ok && !cancelled) {
        const blocks = await blockResponse.json() as { userId: string }[];
        setBlockedUserIds(blocks.map(x => x.userId));
      }
      if (isRoomOwner) {
        const response = await fetch(`/api/v1/focus/rooms/${roomId}/reports`, { credentials: 'include' });
        if (response.ok && !cancelled) setReports(await response.json() as RoomReport[]);
      }
      detailsLoaded = true;
    };
    const refreshParticipants = async () => {
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/participants`, { credentials: 'include' });
      if (response.ok && !cancelled) setParticipants(await response.json() as Participant[]);
    };
    const startHub = async () => {
      if (!connection || starting || cancelled || connection.state !== HubConnectionState.Disconnected) return;
      starting = true;
      try {
        await connection.start();
        if (cancelled) { await connection.stop(); return; }
        await connection.invoke('JoinRoom', roomId);
        if (!cancelled) setLive(true);
        await sync();
      } catch {
        if (!cancelled) setLive(false);
        await connection.stop();
      } finally { starting = false; }
    };
    const tick = async () => {
      try {
        if (!initialized) await load();
        await sync();
      } catch { if (!cancelled && !initialized) setError(labels.failed); }
      if (!cancelled) {
        if (!detailsLoaded && !detailsLoading) {
          detailsLoading = true;
          void loadRoomDetails().catch(() => undefined).finally(() => { detailsLoading = false; });
        } else if (detailsLoaded) void refreshParticipants().catch(() => undefined);
        void startHub();
      }
    };
    retrySync.current = () => { void tick(); };
    connection = new HubConnectionBuilder().withUrl('/hubs/focus', { withCredentials: true }).withAutomaticReconnect().build();
    const hub = connection;
    hub.on('MessageAvailable', () => { void sync().catch(() => undefined); });
    hub.on('ParticipantRemoved', (removedRoomId: string) => {
      if (removedRoomId === roomId) { setLive(false); onParticipantRemoved(); }
    });
    hub.onreconnecting(() => { if (!cancelled) setLive(false); });
    hub.onreconnected(async () => {
      try {
        await hub.invoke('JoinRoom', roomId);
        if (!cancelled) setLive(true);
        await sync();
      } catch { if (!cancelled) setLive(false); await hub.stop(); }
    });
    hub.onclose(() => { if (!cancelled) setLive(false); });
    void tick();
    const interval = window.setInterval(() => void tick(), 20_000);
    return () => { cancelled = true; window.clearInterval(interval); void hub.stop(); };
  }, [roomId, userId, readMessages, commitMessages, labels.failed, isRoomOwner, onParticipantRemoved]);

  useLayoutEffect(() => {
    const list = listRef.current;
    if (!list) return;
    if (previousHeight.current !== null) {
      list.scrollTop += list.scrollHeight - previousHeight.current;
      previousHeight.current = null;
    } else if (followLatest.current) {
      list.scrollTop = list.scrollHeight;
    }
  }, [messages]);
  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const content = draft.trim();
    if (!content || busy) return;
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/messages`, {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ content }),
      });
      if (!response.ok) throw new Error();
      const message = await response.json() as RoomMessage;
      followLatest.current = true;
      setNewBelow(false);
      commitMessages(current => current.some(x => x.id === message.id) ? current : [...current, message].sort((a, b) => a.id - b.id));
      setDraft('');
    } catch { setError(labels.sendFailed); } finally { setBusy(false); }
  }

  async function sendEmote(emoteKey: string) {
    if (!recipientId || busy) return;
    setBusy(true); setError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/emotes`, {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ recipientId, emoteKey }),
      });
      if (!response.ok) throw new Error();
      const message = await response.json() as RoomMessage;
      followLatest.current = true;
      setNewBelow(false);
      commitMessages(current => current.some(x => x.id === message.id) ? current : [...current, message].sort((a, b) => a.id - b.id));
    } catch { setError(labels.sendFailed); } finally { setBusy(false); }
  }

  async function loadEarlier() {
    const firstId = messagesRef.current[0]?.id;
    if (!firstId || historyBusy) return;
    setHistoryBusy(true);
    try {
      const older = await readMessages(undefined, firstId);
      if (older.length) {
        previousHeight.current = listRef.current?.scrollHeight ?? null;
        followLatest.current = false;
        commitMessages(current => mergeById(current, older));
      }
      setHasOlder(older.length === 50);
    } catch { setError(labels.failed); } finally { setHistoryBusy(false); }
  }

  async function submitReport(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!reportTarget || busy) return;
    setBusy(true); setSafetyError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/reports`, {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ targetMessageId: reportTarget.messageId ?? null, targetUserId: reportTarget.userId ?? null, reason: reportReason, details: reportDetails }),
      });
      if (!response.ok) throw new Error();
      setReportTarget(null); setReportDetails(''); setSafetyNotice(labels.reportSent);
    } catch { setSafetyError(labels.reportFailed); } finally { setBusy(false); }
  }

  async function loadReports() {
    try {
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/reports`, { credentials: 'include' });
      if (!response.ok) throw new Error();
      setReports(await response.json() as RoomReport[]);
      setSafetyError('');
    } catch { setSafetyError(labels.reviewFailed); }
  }

  async function reviewReport(reportId: string, decision: 'dismiss' | 'removeParticipant') {
    setBusy(true); setSafetyError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/reports/${reportId}/review`, {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ decision }),
      });
      if (!response.ok) throw new Error();
      await loadReports();
    } catch { setSafetyError(labels.reviewFailed); } finally { setBusy(false); }
  }

  async function toggleBlock(userId: string) {
    setBusy(true); setSafetyError('');
    try {
      const token = await getCsrfToken();
      const blocked = blockedUserIds.includes(userId);
      const response = await fetch(`/api/v1/users/${encodeURIComponent(userId)}/block`, {
        method: blocked ? 'DELETE' : 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token },
      });
      if (!response.ok) throw new Error();
      setBlockedUserIds(current => blocked ? current.filter(x => x !== userId) : [...current, userId]);
      setSafetyNotice(labels.blockSaved);
    } catch { setSafetyError(labels.blockFailed); } finally { setBusy(false); }
  }

  async function toggleRoomMute() {
    setBusy(true); setSafetyError('');
    try {
      const token = await getCsrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${roomId}/mute`, {
        method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ muted: mutedAt === null }),
      });
      if (!response.ok) throw new Error();
      setMutedAt((await response.json() as { mutedAt: string | null }).mutedAt);
    } catch { setSafetyError(labels.muteFailed); } finally { setBusy(false); }
  }

  function toggleEmotes() {
    onReceiveFocusEmotesChange(!receiveFocusEmotes);
  }

  function messageText(message: RoomMessage) {
    const names: Record<string, string> = { 'keep-up': labels.keepUp, 'you-got-this': labels.youGotThis, 'nice-work': labels.niceWork };
    const sender = message.senderId === userId ? (tr ? 'Sen' : 'You') : message.senderName || labels.member;
    if (message.kind !== 'emote') return message.content;
    const recipient = message.recipientId === userId ? (tr ? 'sana' : 'you') : message.recipientName || labels.member;
    return message.senderId === userId
      ? `${sender} → ${recipient}: ${names[message.content] ?? labels.keepUp}`
      : `${sender} ${tr ? 'sana destek gönderdi:' : 'sent you encouragement:'} ${names[message.content] ?? labels.keepUp}`;
  }

  const otherParticipants = participants.filter(x => x.userId !== userId);
  const visibleMessages = messages.filter(x => (receiveFocusEmotes || x.kind !== 'emote' || x.senderId === userId) && (!mutedAt || x.senderId === userId || Date.parse(x.createdAt) <= Date.parse(mutedAt)));

  const selectedUserIsBlocked = recipientId ? blockedUserIds.includes(recipientId) : false;

  return <section className="room-chat" aria-label={labels.chat}>
    <div className="room-chat-header"><div><span className="card-kicker">{labels.chat}</span><small>{participants.length} {labels.people.toLowerCase()} · <span className={live ? 'chat-live' : 'chat-connecting'}>{live ? labels.live : labels.reconnecting}</span></small></div><div className="chat-header-actions">{isRoomOwner && <button className="text-link" type="button" onClick={() => { const next = !showReports; setShowReports(next); if (next) void loadReports(); }}>{labels.reports}{reports.filter(x => x.status === 'pending').length ? ` · ${reports.filter(x => x.status === 'pending').length}` : ''}</button>}<button className="text-link" type="button" disabled={busy} aria-pressed={mutedAt !== null} onClick={() => void toggleRoomMute()}>{mutedAt ? labels.unmuteRoom : labels.muteRoom}</button><label className="emote-preference"><input type="checkbox" checked={receiveFocusEmotes} onChange={toggleEmotes}/>{labels.showEmotes}</label></div></div>
    {mutedAt && <p className="chat-safety-notice" role="status">{labels.mutedNotice}</p>}
    {syncError && <p className="chat-safety-notice" role="status">
      {tr ? 'Sohbet geçmişi henüz eşitlenemedi.' : 'Chat history is temporarily out of sync.'}
      <button type="button" className="text-button" onClick={() => retrySync.current()}>{tr ? 'Tekrar dene' : 'Retry'}</button>
    </p>}
    <div className="room-chat-messages" ref={listRef} role="log" aria-live="polite" aria-relevant="additions text" aria-label={tr ? 'Oda sohbet mesajları' : 'Room chat messages'} onScroll={event => {
      const el = event.currentTarget;
      followLatest.current = el.scrollHeight - el.scrollTop - el.clientHeight < 48;
      if (followLatest.current) setNewBelow(false);
    }}>
      {hasOlder && <button type="button" className="chat-earlier" disabled={historyBusy} onClick={() => void loadEarlier()}><ArrowDown size={14}/>{labels.earlier}</button>}
      {!messages.length && !error && <p className="chat-empty">{loaded ? labels.empty : labels.loading}</p>}
      {visibleMessages.map(item => <article className={`chat-message ${item.senderId === userId ? 'mine' : ''} ${item.kind === 'emote' ? 'encouragement' : ''}`} key={item.id}>
        {item.kind === 'emote' && <Heart size={14} aria-hidden="true"/>}
        <div><strong>{item.kind === 'emote' ? (item.senderId === userId ? (tr ? `Sen → ${item.recipientName || labels.member}` : `You → ${item.recipientName || labels.member}`) : item.senderName || labels.member) : item.senderId === userId ? (tr ? 'Sen' : 'You') : item.senderName || labels.member}</strong><p>{messageText(item)}</p>{item.senderId !== userId && <button className="chat-report-button" type="button" onClick={() => setReportTarget({ messageId: item.id })}>{labels.report}</button>}</div>
        <time>{new Intl.DateTimeFormat(language, { hour: '2-digit', minute: '2-digit' }).format(new Date(item.createdAt))}</time>
      </article>)}
    </div>
    {newBelow && <button type="button" className="chat-new-messages" onClick={() => {
      followLatest.current = true;
      if (listRef.current) listRef.current.scrollTop = listRef.current.scrollHeight;
      setNewBelow(false);
    }}><ArrowDown size={15}/>{tr ? 'Yeni mesajlara git' : 'Go to new messages'}</button>}
    {reportTarget && <form className="room-report-form" onSubmit={submitReport}><strong>{labels.reportTitle}</strong><select aria-label={labels.reportTitle} value={reportReason} onChange={event => setReportReason(event.target.value)}>{Object.entries(labels.reasonLabels).map(([value, label]) => <option value={value} key={value}>{label}</option>)}</select><textarea aria-label={labels.details} value={reportDetails} onChange={event => setReportDetails(event.target.value)} maxLength={500} placeholder={labels.details}/><div><button className="primary" type="submit" disabled={busy}>{labels.submitReport}</button><button className="text-button" type="button" onClick={() => setReportTarget(null)}>{tr ? 'Vazgeç' : 'Cancel'}</button></div></form>}
    {isRoomOwner && showReports && <section className="room-report-queue"><div className="room-report-queue-heading"><strong>{labels.reports}</strong><button className="text-link" type="button" onClick={() => void loadReports()}>{tr ? 'Yenile' : 'Refresh'}</button></div>{reports.filter(x => x.status === 'pending').length === 0 ? <p>{labels.noReports}</p> : reports.filter(x => x.status === 'pending').map(item => <article className="room-report-item" key={item.id}><div><strong>{labels.target}: {item.targetName || labels.member}</strong><small>{labels.reasonLabels[item.reason] || item.reason} · {item.reporterName}</small>{item.messageContent && <p>{item.messageContent}</p>}{item.details && <p>{item.details}</p>}</div><div className="room-report-actions"><button type="button" className="text-link" disabled={busy} onClick={() => void reviewReport(item.id, 'dismiss')}>{labels.dismiss}</button><button type="button" className="danger-button" disabled={busy} onClick={() => void reviewReport(item.id, 'removeParticipant')}>{labels.remove}</button></div></article>)}</section>}
    {safetyError && <p className="chat-error" role="alert">{safetyError}</p>}
    {safetyNotice && <p className="chat-safety-notice" role="status">{safetyNotice}</p>}
    {error && <p className="chat-error" role="alert">{error}</p>}
    <form className="room-chat-compose" onSubmit={send}><input aria-label={labels.placeholder} value={draft} onChange={event => setDraft(event.target.value)} maxLength={1000} placeholder={labels.placeholder}/><button className="primary" type="submit" disabled={busy || !draft.trim()} aria-label={labels.send}><Send size={16}/>{labels.send}</button></form>
    <div className="room-emote-row"><label><span>{labels.choose}</span><select value={recipientId} onChange={event => setRecipientId(event.target.value)} disabled={!otherParticipants.length || busy}><option value="">{otherParticipants.length ? (tr ? 'Katılımcı seç' : 'Choose a participant') : (tr ? 'Başka katılımcı yok' : 'No other participants')}</option>{otherParticipants.map(person => <option key={person.userId} value={person.userId}>{person.displayName || labels.member}{blockedUserIds.includes(person.userId) ? ` · ${labels.unblockUser}` : ''}</option>)}</select></label>{recipientId && <div className="room-recipient-actions"><button type="button" className="chat-report-button" onClick={() => setReportTarget({ userId: recipientId })}>{labels.reportParticipant}</button><button type="button" className="chat-report-button" disabled={busy} onClick={() => void toggleBlock(recipientId)}>{selectedUserIsBlocked ? labels.unblockUser : labels.blockUser}</button></div>}<div className="emote-actions"><button type="button" onClick={() => void sendEmote('keep-up')} disabled={!recipientId || selectedUserIsBlocked || busy}>💙 {labels.keepUp}</button><button type="button" onClick={() => void sendEmote('you-got-this')} disabled={!recipientId || selectedUserIsBlocked || busy}>✨ {labels.youGotThis}</button><button type="button" onClick={() => void sendEmote('nice-work')} disabled={!recipientId || selectedUserIsBlocked || busy}>👏 {labels.niceWork}</button></div></div>
  </section>;
}
