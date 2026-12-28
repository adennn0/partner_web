import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ArrowRight, BookOpen, CalendarDays, Check, CircleHelp, Compass, Goal, LayoutDashboard, Menu, Plus, Settings2, Sun, Users, X, Activity, UsersRound, Trophy, Sparkles } from 'lucide-react';
import { copy, focusText, goalText, privacyText, recoveryText, timerText, type Language } from './i18n';
import FocusRoomChat from './FocusRoomChat';
import ConnectPanel from './ConnectPanel';
import ChallengePanel from './ChallengePanel';
import ActivitiesPanel from './ActivitiesPanel';
import GoalTasks from './GoalTasks';
import GoalStreak from './GoalStreak';
import GoalCategoryField from './GoalCategoryField';
import GoalCategorySuggestions from './GoalCategorySuggestions';
import { ReminderBanner, ReminderSettings } from './GoalReminders';
import ProductAnalyticsSettings from './ProductAnalyticsSettings';
import FocusValueFeedback from './FocusValueFeedback';
import GoalDashboard from './GoalDashboard';
import { useAccessibleDialog } from './useAccessibleDialog';
import { authEmailCopy } from './authEmailCopy';

type GoalItem = { id: string; title: string; description?: string | null; categoryId?: string | null; status: string; targetDate?: string | null; createdAt: string };
type GoalMetricView = { id: string; type: string; unit: string; targetValue?: number | null; total: number };
type GoalProgressView = { id: string; metricId: string; value: number; occurredAt: string; note?: string | null };
type GoalDetails = { goal: GoalItem; metrics: GoalMetricView[]; progress: GoalProgressView[] };
type FocusRoom = { id: string; title: string; purpose: string; language: string; capacity: number; participantCount: number; joinedByMe: boolean; createdByMe: boolean; createdAt: string };
type FocusTimer = { isRunning: boolean; isPaused: boolean; isCompleted: boolean; totalFocusSeconds: number; runningSince?: string | null };
type Account = { userId: string; email: string };
type ThemePreference = 'system' | 'light' | 'dark';

function metricSummary(metric: GoalMetricView, labels: Record<string, string>) {
  const type = metric.type.toLowerCase();
  if (type === 'milestone') return metric.total ? labels.milestoneReached : labels.milestonePending;
  if (type === 'level')
    return `${labels.latestLevel}: ${metric.total} ${metric.unit}${metric.targetValue != null ? ` / ${metric.targetValue} ${metric.unit}` : ''}`;
  return `${labels.total}: ${metric.total} ${metric.unit}${metric.targetValue != null ? ` / ${metric.targetValue} ${metric.unit}` : ''}`;
}

function progressSummary(entry: GoalProgressView, metric: GoalMetricView | undefined, labels: Record<string, string>) {
  if (metric?.type.toLowerCase() === 'milestone') return labels.milestoneEntry;
  if (metric?.type.toLowerCase() === 'level') return `${labels.latestLevel}: ${entry.value} ${metric.unit}`;
  return `+${entry.value} ${metric?.unit ?? ''}`.trim();
}

function formatDuration(totalSeconds: number) {
  const hours = Math.floor(totalSeconds / 3600).toString().padStart(2, '0');
  const minutes = Math.floor((totalSeconds % 3600) / 60).toString().padStart(2, '0');
  const seconds = Math.floor(totalSeconds % 60).toString().padStart(2, '0');
  return `${hours}:${minutes}:${seconds}`;
}

function FocusTimerDisplay({ timer, activeLabel, pausedLabel, completedLabel }: { timer: FocusTimer; activeLabel: string; pausedLabel: string; completedLabel: string }) {
  const [now, setNow] = useState(Date.now());
  useEffect(() => {
    if (!timer.isRunning) return;
    const interval = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(interval);
  }, [timer.isRunning, timer.runningSince]);
  const seconds = timer.totalFocusSeconds + (timer.isRunning && timer.runningSince ? Math.max(0, Math.floor((now - Date.parse(timer.runningSince)) / 1000)) : 0);
  return <><strong className="timer-display">{formatDuration(seconds)}</strong><small>{timer.isRunning ? activeLabel : timer.isPaused ? pausedLabel : timer.isCompleted ? completedLabel : ''}</small></>;
}

function BrandMark({ className = '' }: { className?: string }) {
  return <img className={className} src="/partner-mark.png" alt="" />;
}

function AnimatedBrandMark() {
  return <div className="animated-brand-mark" role="img" aria-label="Partner'ın mavi ve turuncu halkaları birleşiyor">
    <img className="animated-mark-piece animated-mark-blue" src="/partner-mark-blue.svg" alt="" />
    <img className="animated-mark-piece animated-mark-orange" src="/partner-mark-orange.svg" alt="" />
  </div>;
}

function AuthRecoveryDialog({ language, initialEmail, onClose }: { language: Language; initialEmail: string; onClose: () => void }) {
  const tr = language === 'tr';
  const labels = recoveryText[language];
  const [email, setEmail] = useState(initialEmail);
  const [code, setCode] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [step, setStep] = useState<'request' | 'reset' | 'done'>('request');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const dialogRef = useAccessibleDialog(true, onClose);

  async function request(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try {
      const token = await csrfToken();
      const response = await fetch(import.meta.env.DEV ? '/api/dev/recovery/request' : '/api/auth/forgotPassword', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ email }) });
      if (!response.ok) throw new Error();
      setStep('reset');
      if (import.meta.env.DEV) {
        const mailbox = await fetch(`/api/dev/recovery-mailbox?email=${encodeURIComponent(email)}`, { credentials: 'include' });
        if (mailbox.ok) setCode((await mailbox.json() as { code: string }).code);
      }
    } catch { setError(labels.failed); } finally { setBusy(false); }
  }

  async function reset(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try {
      const token = await csrfToken();
      const response = await fetch(import.meta.env.DEV ? '/api/dev/recovery/reset' : '/api/auth/resetPassword', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ email, resetCode: code.trim(), newPassword }) });
      if (!response.ok) { setError(await identityErrorMessage(response, copy[language])); return; }
      setNewPassword(''); setStep('done');
    } catch { setError(labels.failed); } finally { setBusy(false); }
  }

  return <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) onClose(); }}>
    <section ref={dialogRef} className="auth-dialog" role="dialog" aria-modal="true" aria-labelledby="recovery-title">
      <button className="dialog-close" type="button" aria-label={tr ? 'Kapat' : 'Close'} onClick={onClose}><X size={19}/></button>
      <BrandMark className="auth-brand-mark"/><h2 id="recovery-title">{labels.title}</h2>
      {step === 'request' && <><p>{labels.hint}</p><form onSubmit={request}><label htmlFor="recovery-email">{tr ? 'E-posta' : 'Email'}</label><input id="recovery-email" type="email" autoComplete="email" required value={email} onChange={event => setEmail(event.target.value)}/>{error && <div className="auth-error" role="alert">{error}</div>}<button className="primary auth-submit" disabled={busy}>{busy ? (tr ? 'Gönderiliyor…' : 'Sending…') : labels.send}</button></form></>}
      {step === 'reset' && <><p>{import.meta.env.DEV ? labels.devSent : labels.sent}</p><form onSubmit={reset}><label htmlFor="recovery-code">{labels.code}</label><input id="recovery-code" autoComplete="one-time-code" required value={code} onChange={event => setCode(event.target.value)}/><label htmlFor="recovery-password">{labels.newPassword}</label><input id="recovery-password" type="password" autoComplete="new-password" minLength={10} required value={newPassword} onChange={event => setNewPassword(event.target.value)}/><small className="password-hint">{copy[language].passwordRules}</small>{import.meta.env.DEV && code && <small className="password-hint">{labels.devCode}: {code}</small>}{error && <div className="auth-error" role="alert">{error}</div>}<button className="primary auth-submit" disabled={busy}>{busy ? (tr ? 'Kaydediliyor…' : 'Saving…') : labels.reset}</button></form></>}
      {step === 'done' && <><p role="status">{labels.resetSuccess}</p><button className="primary auth-submit" type="button" onClick={onClose}>{labels.back}</button></>}
      {step !== 'done' && <button type="button" className="text-link auth-switch" onClick={onClose}>{labels.back}</button>}
    </section>
  </div>;
}

async function csrfToken() {
  const response = await fetch('/api/antiforgery', { credentials: 'include' });
  if (!response.ok) throw new Error('Could not get request token.');
  return (await response.json() as { requestToken: string }).requestToken;
}

async function identityErrorMessage(response: Response, labels: Record<string, string>) {
  const problem = await response.json().catch(() => ({})) as { errors?: Record<string, string[]> };
  const codes = Object.keys(problem.errors ?? {});
  const messages = new Set<string>();
  for (const code of codes) {
    if (code === 'PasswordTooShort') messages.add(labels.passwordShort);
    else if (code === 'PasswordRequiresUpper') messages.add(labels.passwordUpper);
    else if (code === 'PasswordRequiresLower') messages.add(labels.passwordLower);
    else if (code === 'PasswordRequiresDigit') messages.add(labels.passwordDigit);
    else if (code === 'PasswordRequiresNonAlphanumeric') messages.add(labels.passwordSymbol);
    else if (code === 'InvalidEmail') messages.add(labels.emailInvalid);
    else if (code === 'DuplicateEmail' || code === 'DuplicateUserName' || code === 'EmailAlreadyRegistered') messages.add(labels.emailInUse);
  }
  return messages.size ? [...messages].join(' ') : labels.authFailed;
}

export default function App() {
  const [goals, setGoals] = useState<GoalItem[]>([]);
  const [dashboardRevision, setDashboardRevision] = useState(0);
  const [goalDetails, setGoalDetails] = useState<GoalDetails | null>(null);
  const [editingGoal, setEditingGoal] = useState(false);
  const [metricType, setMetricType] = useState('Duration');
  const [metricUnit, setMetricUnit] = useState('minutes');
  const [metricTarget, setMetricTarget] = useState('');
  const [progressMetric, setProgressMetric] = useState('');
  const [progressValue, setProgressValue] = useState('');
  const [progressNote, setProgressNote] = useState('');
  const [goalBusy, setGoalBusy] = useState(false);
  const [accountSettings, setAccountSettings] = useState(false);
  const [deletePassword, setDeletePassword] = useState('');
  const [deleteEmail, setDeleteEmail] = useState('');
  const [privacyBusy, setPrivacyBusy] = useState(false);
  const [focusOpen, setFocusOpen] = useState(() => window.location.hash === '#focus');
  const [focusRooms, setFocusRooms] = useState<FocusRoom[]>([]);
  const [showFocusFeedback, setShowFocusFeedback] = useState(false);
  const [focusTimer, setFocusTimer] = useState<FocusTimer | null>(null);
  const [focusFormOpen, setFocusFormOpen] = useState(false);
  const [focusBusy, setFocusBusy] = useState(false);
  const [connectOpen, setConnectOpen] = useState(() => window.location.hash === '#people');
  const [challengeOpen, setChallengeOpen] = useState(() => window.location.hash === '#challenges');
  const [goalsOpen, setGoalsOpen] = useState(() => window.location.hash === '#goals');
  const [discoverOpen, setDiscoverOpen] = useState(() => window.location.hash === '#discover');
  const [activitiesOpen, setActivitiesOpen] = useState(() => window.location.hash === '#activities');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [goalSearch, setGoalSearch] = useState('');
  const [createGoalError, setCreateGoalError] = useState('');
  useEffect(() => {
    const syncPage = () => {
      setChallengeOpen(window.location.hash === '#challenges');
      setFocusOpen(window.location.hash === '#focus');
      setConnectOpen(window.location.hash === '#people');
      setGoalsOpen(window.location.hash === '#goals');
      setDiscoverOpen(window.location.hash === '#discover');
      setActivitiesOpen(window.location.hash === '#activities');
      setMobileNavOpen(false);
      if (window.location.hash === '#goals') window.scrollTo(0, 0);
    };
    window.addEventListener('hashchange', syncPage);
    return () => window.removeEventListener('hashchange', syncPage);
  }, []);
  useEffect(() => {
    if (!mobileNavOpen) return;
    const close = (event: KeyboardEvent) => { if (event.key === 'Escape') setMobileNavOpen(false); };
    window.addEventListener('keydown', close);
    return () => window.removeEventListener('keydown', close);
  }, [mobileNavOpen]);
  const [loading, setLoading] = useState(true);
  const [authResolved, setAuthResolved] = useState(false);
  const [message, setMessage] = useState('');
  const [showForm, setShowForm] = useState(false);
  const [title, setTitle] = useState('');
  const [theme, setTheme] = useState<ThemePreference>(() => (localStorage.getItem('partner-theme') as ThemePreference | null) ?? 'system');
  const [receiveFocusEmotes, setReceiveFocusEmotes] = useState(true);
  const dark = theme === 'dark' || (theme === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);
  const [language, setLanguage] = useState<Language>(() => localStorage.getItem('partner-language') === 'tr' ? 'tr' : navigator.language.toLowerCase().startsWith('tr') ? 'tr' : 'en');
  const [account, setAccount] = useState<Account | null>(null);
  const [authMode, setAuthMode] = useState<'login' | 'register' | null>(null);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [authBusy, setAuthBusy] = useState(false);
  const [authError, setAuthError] = useState('');
  const [recoveryOpen, setRecoveryOpen] = useState(false);
  const t = copy[language];
  const gt = goalText[language];
  const pt = privacyText[language];
  const ft = focusText[language];
  const tt = timerText[language];
  const rt = recoveryText[language];
  const isErrorMessage = [t.serviceDown, t.authFailed, pt.exportFailed, pt.deleteFailed, ft.failed, gt.actionFailed].includes(message);
  const authDialogRef = useAccessibleDialog(!!authMode, () => { setAuthMode(null); setAuthError(''); });
  const privacyDialogRef = useAccessibleDialog(accountSettings && !!account, () => setAccountSettings(false));
  const goalDialogRef = useAccessibleDialog(!!goalDetails, () => setGoalDetails(null));

  useEffect(() => {
    document.documentElement.dataset.theme = dark ? 'dark' : 'light';
    localStorage.setItem('partner-theme', theme);
  }, [dark, theme]);

  useEffect(() => {
    localStorage.setItem('partner-language', language);
    document.documentElement.lang = language;
  }, [language]);

  useEffect(() => {
    fetch('/api/v1/goals', { credentials: 'include' })
      .then(async response => {
        if (response.status === 401) { setMessage(t.signedOut); return []; }
        if (!response.ok) throw new Error('Goals could not be loaded.');
        return response.json() as Promise<GoalItem[]>;
      })
      .then(setGoals)
      .catch(() => setMessage(t.serviceDown))
      .finally(() => setLoading(false));
  }, [t.serviceDown, t.signedOut]);

  useEffect(() => {
    fetch('/api/v1/me', { credentials: 'include' }).then(async response => {
      if (!response.ok) return;
      const current = await response.json() as Account;
      setAccount(current);
      const preferencesResponse = await fetch('/api/v1/me/preferences', { credentials: 'include', headers: { 'Accept-Language': navigator.language } });
      if (!preferencesResponse.ok) return;
      const preferences = await preferencesResponse.json() as { locale: string; theme: ThemePreference; receiveFocusEmotes: boolean };
      setLanguage(preferences.locale.toLowerCase().startsWith('tr') ? 'tr' : 'en');
      setTheme(preferences.theme);
      setReceiveFocusEmotes(preferences.receiveFocusEmotes);
    }).catch(() => undefined).finally(() => setAuthResolved(true));
  }, []);

  async function savePreferences(nextLanguage: Language, nextTheme: ThemePreference, nextReceiveFocusEmotes = receiveFocusEmotes) {
    if (!account) return;
    try {
      const token = await csrfToken();
      const response = await fetch('/api/v1/me/preferences', {
        method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ locale: nextLanguage, theme: nextTheme, reducedMotion: false, receiveFocusEmotes: nextReceiveFocusEmotes }),
      });
      if (!response.ok) setMessage(t.authFailed);
    } catch { setMessage(t.serviceDown); }
  }

  async function changeLanguage() {
    const next = language === 'en' ? 'tr' : 'en';
    setLanguage(next);
    await savePreferences(next, theme);
  }

  async function changeTheme() {
    const next = dark ? 'light' : 'dark';
    setTheme(next);
    await savePreferences(language, next);
  }

  async function submitAuth(event: FormEvent) {
    event.preventDefault(); setAuthBusy(true); setAuthError('');
    try {
      const token = await csrfToken();
      const authHeaders = { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token };
      if (authMode === 'register') {
        const registration = await fetch('/api/auth/register', { method: 'POST', credentials: 'include', headers: authHeaders, body: JSON.stringify({ email, password }) });
        if (!registration.ok) { setAuthError(await identityErrorMessage(registration, t)); return; }
        setAuthMode('login');
      }
      const login = await fetch('/api/auth/login?useCookies=true', { method: 'POST', credentials: 'include', headers: authHeaders, body: JSON.stringify({ email, password }) });
      if (!login.ok) { setAuthError(authMode === 'login' ? t.authFailed : t.confirmEmail); return; }
      const currentResponse = await fetch('/api/v1/me', { credentials: 'include' });
      if (!currentResponse.ok) { setAuthError(t.authFailed); return; }
      const current = await currentResponse.json() as Account;
      setAccount(current); setAuthMode(null); setPassword(''); setMessage('');
      const headers = { 'Accept-Language': navigator.language };
      const [preferenceResponse, goalsResponse] = await Promise.all([
        fetch('/api/v1/me/preferences', { credentials: 'include', headers }), fetch('/api/v1/goals', { credentials: 'include' }),
      ]);
      if (preferenceResponse.ok) {
        const preferences = await preferenceResponse.json() as { locale: string; theme: ThemePreference; receiveFocusEmotes: boolean };
        setLanguage(preferences.locale.toLowerCase().startsWith('tr') ? 'tr' : 'en'); setTheme(preferences.theme);
        setReceiveFocusEmotes(preferences.receiveFocusEmotes);
      }
      if (goalsResponse.ok) setGoals(await goalsResponse.json() as GoalItem[]);
    } catch { setAuthError(t.serviceDown); }
    finally { setAuthBusy(false); }
  }

  async function resendConfirmation() {
    setAuthBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch('/api/auth/resendConfirmationEmail', {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ email }),
      });
      setAuthError(response.ok ? authEmailCopy[language].resent : authEmailCopy[language].resendFailed);
    } catch { setAuthError(t.serviceDown); }
    finally { setAuthBusy(false); }
  }

  async function signOut() {
    try {
      const token = await csrfToken();
      const response = await fetch('/api/auth/logout', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: '{}' });
      if (!response.ok) { setMessage(t.authFailed); return; }
      setAccount(null); setGoals([]); setMessage(t.signedOut);
    } catch { setMessage(t.serviceDown); }
  }

  async function exportAccountData() {
    setPrivacyBusy(true);
    try {
      const response = await fetch('/api/v1/me/export', { credentials: 'include' });
      if (!response.ok) throw new Error();
      const url = URL.createObjectURL(await response.blob());
      const link = document.createElement('a'); link.href = url; link.download = 'partner-data-export.json'; link.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000); setMessage(pt.exported);
    } catch { setMessage(pt.exportFailed); } finally { setPrivacyBusy(false); }
  }

  async function deleteAccount(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!account) return; setPrivacyBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch('/api/v1/me', { method: 'DELETE', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ password: deletePassword, confirmEmail: deleteEmail }) });
      if (!response.ok) throw new Error();
      setAccount(null); setGoals([]); setAccountSettings(false); setDeletePassword(''); setDeleteEmail(''); setMessage(pt.deleted);
    } catch { setMessage(pt.deleteFailed); } finally { setPrivacyBusy(false); }
  }

  async function refreshFocusRooms() {
    const response = await fetch('/api/v1/focus/rooms', { credentials: 'include' });
    if (!response.ok) throw new Error();
    const rooms = await response.json() as FocusRoom[];
    setFocusRooms(rooms);
    const joined = rooms.find(room => room.joinedByMe);
    if (joined) {
      const timerResponse = await fetch(`/api/v1/focus/rooms/${joined.id}/timer`, { credentials: 'include' });
      setFocusTimer(timerResponse.ok ? await timerResponse.json() as FocusTimer : null);
    } else setFocusTimer(null);
  }

  const handleParticipantRemoved = useCallback(() => { void refreshFocusRooms(); }, []);

  async function openFocusRooms() {
    if (!account) { setMessage(t.signedOut); setAuthMode('login'); return; }
    window.location.hash = 'focus'; setFocusOpen(true); setFocusBusy(true); window.scrollTo(0,0);
    try { await refreshFocusRooms(); } catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  async function createFocusRoom(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const form = new FormData(event.currentTarget); setFocusBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch('/api/v1/focus/rooms', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ title: form.get('roomTitle'), purpose: form.get('purpose'), language, capacity: Number(form.get('capacity')) }) });
      if (!response.ok) throw new Error();
      setFocusFormOpen(false); await refreshFocusRooms(); setMessage(ft.created);
    } catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  async function joinFocusRoom(roomId: string) {
    setFocusBusy(true);
    try { const token = await csrfToken(); const response = await fetch(`/api/v1/focus/rooms/${roomId}/join`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } }); if (!response.ok) throw new Error(); await refreshFocusRooms(); setMessage(ft.joined); }
    catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  async function leaveFocusRoom(roomId: string) {
    setFocusBusy(true);
    try { const token = await csrfToken(); const response = await fetch(`/api/v1/focus/rooms/${roomId}/leave`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } }); if (!response.ok) throw new Error(); await refreshFocusRooms(); setMessage(ft.left); }
    catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  async function closeFocusRoom(roomId: string) {
    if (!window.confirm(ft.confirmClose)) return; setFocusBusy(true);
    try { const token = await csrfToken(); const response = await fetch(`/api/v1/focus/rooms/${roomId}/close`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } }); if (!response.ok) throw new Error(); await refreshFocusRooms(); setMessage(ft.closed); }
    catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  async function applyFocusTimerAction(action: 'start' | 'pause' | 'resume' | 'complete') {
    if (!joinedRoomId) return; setFocusBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch(`/api/v1/focus/rooms/${joinedRoomId}/timer/${action}`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ commandId: crypto.randomUUID() }) });
      if (!response.ok) throw new Error();
      const result = await response.json() as FocusTimer & { eventApplied?: boolean };
      setFocusTimer(result);
      if (action === 'complete' && result.eventApplied) setShowFocusFeedback(true);
      if (action === 'start') setShowFocusFeedback(false);
    } catch { setMessage(ft.failed); } finally { setFocusBusy(false); }
  }

  const joinedRoomId = focusOpen ? focusRooms.find(room => room.joinedByMe)?.id : undefined;
  useEffect(() => {
    if (!account || !focusOpen) return;
    void refreshFocusRooms().catch(() => setMessage(ft.failed));
    const interval = window.setInterval(() => { void refreshFocusRooms().catch(() => undefined); }, 15_000);
    return () => window.clearInterval(interval);
  }, [account?.userId, focusOpen]);

  useEffect(() => {
    if (!account || !joinedRoomId) return;
    const heartbeat = async () => { try { const token = await csrfToken(); await fetch(`/api/v1/focus/rooms/${joinedRoomId}/heartbeat`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } }); } catch { /* lease expiry releases abandoned seats */ } };
    void heartbeat();
    const interval = window.setInterval(heartbeat, 25_000);
    return () => window.clearInterval(interval);
  }, [account?.userId, joinedRoomId]);

  async function createGoal(event: FormEvent) {
    event.preventDefault();
    const form = new FormData(event.currentTarget as HTMLFormElement);
    setCreateGoalError(''); setGoalBusy(true);
    try {
      const token = account ? await csrfToken() : '';
      const response = await fetch('/api/v1/goals', {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', ...(token ? { 'X-CSRF-TOKEN': token } : {}) },
        body: JSON.stringify({ title, categoryId: form.get('categoryId') || null, description: form.get('description') || null,
          targetDate: form.get('targetDate') || null, timezone: Intl.DateTimeFormat().resolvedOptions().timeZone }),
      });
      if (!response.ok) { setCreateGoalError(response.status === 401 ? t.signInFirst : t.goalFailed); return; }
      const created = await response.json() as GoalItem;
      setGoals(current => [created, ...current]);
      setGoalSearch('');
      setTitle(''); setShowForm(false); setMessage(t.added);
    } catch { setCreateGoalError(t.goalFailed); }
    finally { setGoalBusy(false); }
  }

  async function loadGoal(goalId: string) {
    try {
      const response = await fetch(`/api/v1/goals/${goalId}`, { credentials: 'include' });
      if (!response.ok) throw new Error();
      const details = await response.json() as GoalDetails;
      setGoalDetails(details); setEditingGoal(false); setProgressMetric(details.metrics[0]?.id ?? '');
    } catch { setMessage(gt.actionFailed); }
  }

  async function saveGoal(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!goalDetails) return;
    const form = new FormData(event.currentTarget);
    setGoalBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch(`/api/v1/goals/${goalDetails.goal.id}`, { method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ title: form.get('title'), description: form.get('description') || null, targetDate: form.get('targetDate') || null, categoryId: form.get('categoryId') === (goalDetails.goal.categoryId ?? '') ? null : form.get('categoryId') }) });
      if (!response.ok) throw new Error();
      const updated = await response.json() as GoalItem;
      setGoals(items => items.map(item => item.id === updated.id ? updated : item));
      setGoalDetails(current => current ? { ...current, goal: updated } : current); setEditingGoal(false); setMessage(gt.saved);
    } catch { setMessage(gt.actionFailed); } finally { setGoalBusy(false); }
  }

  async function addMetric(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!goalDetails) return; setGoalBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch(`/api/v1/goals/${goalDetails.goal.id}/metrics`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ type: metricType, unit: metricUnit, targetValue: metricTarget ? Number(metricTarget) : null }) });
      if (!response.ok) throw new Error();
      await loadGoal(goalDetails.goal.id); setMessage(gt.metricAdded); setMetricTarget('');
    } catch { setMessage(gt.actionFailed); } finally { setGoalBusy(false); }
  }

  async function recordProgress(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!goalDetails || !progressMetric) return; setGoalBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch(`/api/v1/goals/${goalDetails.goal.id}/progress`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ metricId: progressMetric, value: goalDetails.metrics.find(m => m.id === progressMetric)?.type.toLowerCase() === 'milestone' ? 1 : Number(progressValue), occurredAt: new Date().toISOString(), note: progressNote || null }) });
      if (!response.ok) throw new Error();
      await loadGoal(goalDetails.goal.id); setDashboardRevision(value => value + 1); setMessage(gt.progressAdded); setProgressValue(''); setProgressNote('');
    } catch { setMessage(gt.actionFailed); } finally { setGoalBusy(false); }
  }

  async function archiveGoal() {
    if (!goalDetails || !window.confirm(gt.confirmArchive)) return; setGoalBusy(true);
    try {
      const token = await csrfToken();
      const response = await fetch(`/api/v1/goals/${goalDetails.goal.id}/archive`, { method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token } });
      if (!response.ok) throw new Error();
      setGoals(items => items.filter(item => item.id !== goalDetails.goal.id)); setGoalDetails(null); setMessage(gt.archived);
    } catch { setMessage(gt.actionFailed); } finally { setGoalBusy(false); }
  }

  if (!authResolved && !account) return <div className="public-loading"><img className="public-wordmark" src={dark ? '/partner-wordmark-dark.png' : '/partner-wordmark.png'} alt="Partner"/></div>;

  if (authResolved && !account) return <div className="public-home">
    <header className="public-header">
      <a className="public-brand" href="#home" aria-label="Partner — Don’t do it alone."><span className="public-brand-lockup"><img className="public-wordmark" src={dark ? '/partner-wordmark-dark.png' : '/partner-wordmark.png'} alt="Partner"/><small>Don’t do it alone.</small></span></a>
      <div className="public-actions"><button className="locale-button" onClick={changeLanguage}>{language.toUpperCase()}</button><button className="theme-button" onClick={changeTheme}><Sun size={16}/>{dark ? 'Dark' : 'Light'} {t.mode}</button><button className="text-button" onClick={() => setAuthMode('login')}>{t.signIn}</button><button className="primary small" onClick={() => setAuthMode('register')}>{t.createAccount}<ArrowRight size={15}/></button></div>
    </header>
    <main className="public-main">
      <section className="public-hero">
        <div className="public-copy"><span className="hero-kicker">{language === 'tr' ? 'BİRLİKTE DAHA FAZLASI' : 'MORE, TOGETHER'}</span><h1>{language === 'tr' ? 'Tek başına yapmak zorunda değilsin.' : 'You don’t have to do it alone.'}</h1><p>{language === 'tr' ? 'Hedeflerinde ilerle. Sana eşlik edecek bir partner ya da topluluk bul; kendi temponda, birlikte.' : 'Make progress on what matters to you. Find a partner or a community to join you, at your own pace.'}</p><div className="public-hero-actions"><button className="primary" onClick={() => setAuthMode('register')}>{language === 'tr' ? 'Partner’a katıl' : 'Join Partner'}<ArrowRight size={16}/></button><button className="public-login-link" onClick={() => setAuthMode('login')}>{language === 'tr' ? 'Zaten hesabın var mı? Giriş yap' : 'Already have an account? Sign in'}</button></div></div>
        <div className="public-mark-stage"><div className="public-mark-halo"/><AnimatedBrandMark/><span className="public-mark-caption">{language === 'tr' ? 'Birlikte daha fazlası.' : 'More, together.'}</span></div>
      </section>
      <section className="public-values"><article><span>01</span><h2>{language === 'tr' ? 'Hedefini belirle' : 'Choose what matters'}</h2><p>{language === 'tr' ? 'Küçük veya büyük, senin için anlamlı bir hedefle başla.' : 'Start with a goal that matters to you, big or small.'}</p></article><article><span>02</span><h2>{language === 'tr' ? 'Birlikte ilerle' : 'Find your people'}</h2><p>{language === 'tr' ? 'Benzer hedeflerdeki insanlarla eşleş veya odak odalarına katıl.' : 'Meet people with shared goals or join a quiet focus room.'}</p></article><article><span>03</span><h2>{language === 'tr' ? 'Kendi temponda' : 'At your own pace'}</h2><p>{language === 'tr' ? 'Baskı olmadan, sürdürülebilir adımlarla ilerle.' : 'Build steady momentum without pressure or comparison.'}</p></article></section>
      <footer>{t.privacy} <span>·</span> {t.steady}</footer>
    </main>
    {authMode && <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) { setAuthMode(null); setAuthError(''); } }}><section ref={authDialogRef} className="auth-dialog" role="dialog" aria-modal="true" aria-labelledby="auth-title"><button className="dialog-close" type="button" aria-label={t.close} onClick={() => { setAuthMode(null); setAuthError(''); }}><X size={19}/></button><BrandMark className="auth-brand-mark"/><h2 id="auth-title">{authMode === 'login' ? t.loginTitle : t.registerTitle}</h2><p>{authMode === 'login' ? t.loginHint : t.registerHint}</p><form onSubmit={submitAuth}><label htmlFor="auth-email">{t.email}</label><input id="auth-email" type="email" autoComplete="email" value={email} onChange={event => setEmail(event.target.value)} required/><label htmlFor="auth-password">{t.password}</label><input id="auth-password" type="password" autoComplete={authMode === 'login' ? 'current-password' : 'new-password'} minLength={10} value={password} onChange={event => setPassword(event.target.value)} required/>{authMode === 'register' && <small className="password-hint">{t.passwordRules}</small>}{authError && <div className="auth-error" role="alert">{authError}</div>}{(authError === t.confirmEmail || authError === t.authFailed) && <button className="text-link auth-switch" type="button" disabled={authBusy} onClick={() => void resendConfirmation()}>{authEmailCopy[language].resend}</button>}<button className="primary auth-submit" disabled={authBusy} type="submit">{authBusy ? t.loading : authMode === 'login' ? t.loginSubmit : t.registerSubmit}</button></form>{authMode === 'login' && <button className="text-link auth-switch" type="button" onClick={() => { setAuthMode(null); setRecoveryOpen(true); }}>{rt.forgot}</button>}<button className="text-link auth-switch" onClick={() => { setAuthMode(authMode === 'login' ? 'register' : 'login'); setAuthError(''); }}>{authMode === 'login' ? t.switchRegister : t.switchLogin}</button><small className="auth-footnote">{language === 'tr' ? 'Hedeflerin, paylaşmayı seçmediğin sürece sana özeldir.' : 'Your goals are private unless you choose to share them.'}</small></section></div>}
    {recoveryOpen && <AuthRecoveryDialog language={language} initialEmail={email} onClose={() => { setRecoveryOpen(false); setAuthMode('login'); }} />}
  </div>;

  const visibleGoals = goalsOpen ? goals.filter(goal => (goal.title + " " + (goal.description ?? "")).toLocaleLowerCase(language).includes(goalSearch.trim().toLocaleLowerCase(language))) : goals.slice(0, 3);
  const selectedProgressMetric = goalDetails?.metrics.find(metric => metric.id === progressMetric);
  const milestoneCompleted = selectedProgressMetric?.type.toLowerCase() === 'milestone' && selectedProgressMetric.total > 0;

  return <div className="app-shell">
    {mobileNavOpen && <button className="mobile-nav-scrim" aria-label={t.close} onClick={() => setMobileNavOpen(false)} />}<aside id="app-sidebar" className={`sidebar ${mobileNavOpen ? "mobile-open" : ""}`} onClick={event => { if ((event.target as Element).closest("a, button")) setMobileNavOpen(false); }}>
      <a className="brand" href="#home" aria-label="Partner — Don’t do it alone.">
        <BrandMark className="brand-mark-svg" />
        <span className="brand-lockup"><img className="brand-wordmark-new" src={dark ? '/partner-wordmark-new-dark.png' : '/partner-wordmark-new.png'} alt="Partner" /><span className="brand-tagline">Don’t do it alone.</span></span>
      </a>
      <div className="space-label">{t.space}</div>
      <nav>
        <a className={`nav-item ${challengeOpen || focusOpen || connectOpen || goalsOpen || discoverOpen || activitiesOpen ? '' : 'selected'}`} href="#home" onClick={() => { setChallengeOpen(false); setFocusOpen(false); }}><LayoutDashboard size={18} /> {t.overview}</a>
        <a className={`nav-item ${discoverOpen ? 'selected' : ''}`} href="#discover"><Compass size={18} /> {t.discover}</a>
        <a className={`nav-item ${goalsOpen ? "selected" : ""}`} href="#goals"><Goal size={18} /> {t.goals}</a>
        <a className={`nav-item ${activitiesOpen ? 'selected' : ''}`} href="#activities"><Activity size={18} /> {language === 'tr' ? 'Aktiviteler' : 'Activities'}</a>
        <a className={`nav-item ${focusOpen ? 'selected' : ''}`} href="#focus" onClick={() => void openFocusRooms()}><BookOpen size={18} /> {t.focus}</a>
        <a className={`nav-item ${connectOpen ? 'selected' : ''}`} href="#people" onClick={() => { setConnectOpen(true); window.scrollTo(0,0); }}><Users size={18} /> {t.partner}</a>
        <a className="nav-item" href="#groups"><UsersRound size={18} /> {language === 'tr' ? 'Gruplar' : 'Groups'}<span className="new-pill">{t.soon}</span></a>
        <a className={`nav-item ${challengeOpen ? 'selected' : ''}`} href="#challenges" onClick={() => { setChallengeOpen(true); window.scrollTo(0,0); }}><Trophy size={18} /> {language === 'tr' ? 'Meydan Okumalar' : 'Challenges'}</a>
      </nav>
      <div className="sidebar-bottom">
        <button className="nav-item nav-button" type="button" onClick={() => account ? setAccountSettings(true) : setMessage(t.signedOut)}><Settings2 size={18} /> {t.settings}</button>
        <a className="nav-item" href="#help"><CircleHelp size={18} /> {t.help}</a>
        <div className="profile"><div className="avatar">{account ? account.email.slice(0, 1).toUpperCase() : 'G'}</div><div><strong>{account ? account.email.split('@')[0] : 'Guest'}</strong><small>{account ? t.account : 'Personal space'}</small></div><button aria-label="Theme" className="icon-button" onClick={changeTheme}><Sun size={17} /></button></div>
      </div>
    </aside>

    <main className={`main-content ${challengeOpen ? 'challenge-page' : focusOpen ? 'focus-page' : connectOpen ? 'connect-page' : goalsOpen ? 'goals-page' : discoverOpen ? 'discover-page' : activitiesOpen ? 'activities-page' : ''}`}>
      <header className="topbar"><button className="mobile-menu-button" aria-label={language === "tr" ? "Menüyü aç" : "Open menu"} aria-expanded={mobileNavOpen} aria-controls="app-sidebar" onClick={() => setMobileNavOpen(value => !value)}><Menu size={20}/></button><div className="breadcrumb">{t.yourSpace} <span>/</span> {activitiesOpen ? (language === 'tr' ? 'Aktiviteler' : 'Activities') : discoverOpen ? t.discover : goalsOpen ? t.goals : t.overview}</div><div className="top-actions"><button className="locale-button" onClick={changeLanguage}>{language.toUpperCase()}</button><button className="theme-button" onClick={changeTheme}><Sun size={16} /> {dark ? 'Dark' : 'Light'} {t.mode}</button>{account ? <><button className="text-button" aria-label={t.settings} title={pt.title} onClick={() => setAccountSettings(true)}><Settings2 size={16} />{t.settings}</button><span className="account-email">{account.email}</span><button className="text-button" onClick={signOut}>{t.signOut}</button></> : <><button className="text-button" onClick={() => setAuthMode('login')}>{t.signIn}</button><button className="primary small" onClick={() => setAuthMode('register')}>{t.createAccount} <ArrowRight size={15} /></button></>}</div></header>

      {activitiesOpen && account ? <ActivitiesPanel language={language} getCsrfToken={csrfToken} /> : activitiesOpen ? <section className="auth-required-activities"><h1>{language === 'tr' ? 'Aktiviteler' : 'Activities'}</h1><p>{language === 'tr' ? 'Aktiviteleri görmek ve katılmak için giriş yap.' : 'Sign in to discover and join activities.'}</p><button className="primary" onClick={() => setAuthMode('login')}>{t.signIn}</button></section> : discoverOpen ? <section className="discover-workspace" aria-labelledby="discover-title">
        <div className="discover-heading"><span className="eyebrow">{language === 'tr' ? 'BİRLİKTE DAHA FAZLASI' : 'MORE, TOGETHER'}</span><h1 id="discover-title">{language === 'tr' ? 'Nereden başlamak istersin?' : 'Where would you like to start?'}</h1><p>{language === 'tr' ? 'Hedeflerine eşlik edecek insanları ve birlikte ilerleyebileceğin alanları keşfet.' : 'Find people and spaces that can help you make progress together.'}</p></div>
        <div className="discover-grid">
          <button className="discover-card" onClick={() => { window.location.hash = 'people'; window.scrollTo(0, 0); }}><span className="discover-icon"><Users size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Çalışma arkadaşı bul' : 'Find a partner'}</strong><small>{language === 'tr' ? 'Ortak ilgi ve hedeflerdeki kişilerle tanış.' : 'Meet people with shared interests and goals.'}</small></span><ArrowRight size={18}/></button>
          <button className="discover-card" onClick={() => void openFocusRooms()}><span className="discover-icon orange"><BookOpen size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Odak odaları' : 'Focus rooms'}</strong><small>{language === 'tr' ? 'Sessiz veya sohbetli bir odada birlikte odaklan.' : 'Focus together in a quiet or chat-enabled room.'}</small></span><ArrowRight size={18}/></button>
          <button className="discover-card" onClick={() => { window.location.hash = 'goals'; window.scrollTo(0, 0); }}><span className="discover-icon"><Goal size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Hedefler' : 'Goals'}</strong><small>{language === 'tr' ? 'Kendi temponda ilerlemeni planla ve takip et.' : 'Plan and track progress at your own pace.'}</small></span><ArrowRight size={18}/></button>
          <button className="discover-card" onClick={() => { window.location.hash = 'challenges'; window.scrollTo(0, 0); }}><span className="discover-icon orange"><Trophy size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Meydan okumalar' : 'Challenges'}</strong><small>{language === 'tr' ? 'Bir hedef etrafında başkalarıyla birlikte ilerle.' : 'Make progress with others around a shared goal.'}</small></span><ArrowRight size={18}/></button>
          <button className="discover-card" onClick={() => { window.location.hash = 'activities'; window.scrollTo(0, 0); }}><span className="discover-icon orange"><Activity size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Aktiviteler' : 'Activities'}</strong><small>{language === 'tr' ? 'Koşu, buluşma ve diğer etkinlikleri keşfet.' : 'Discover runs, meetups and other activities.'}</small></span><ArrowRight size={18}/></button>
          <article className="discover-card discover-planned"><span className="discover-icon"><UsersRound size={20}/></span><span className="discover-card-copy"><strong>{language === 'tr' ? 'Gruplar' : 'Groups'}</strong><small>{language === 'tr' ? 'Ortak ilgi alanlarında devamlı topluluklara katıl.' : 'Join ongoing communities around shared interests.'}</small></span><span className="coming-soon">{language === 'tr' ? 'Planlandı' : 'Planned'}</span></article>
        </div>
        <p className="discover-note">{language === 'tr' ? 'Gruplar, topluluk güvenliği ve moderasyon akışları tamamlandıktan sonra açılacak.' : 'Groups will open after community safety and moderation flows are complete.'}</p>
      </section> : <>
      <section className="welcome"><div><div className="eyebrow">{new Intl.DateTimeFormat(language, { weekday: 'long', month: 'long', day: 'numeric' }).format(new Date()).toLocaleUpperCase(language)}</div><h1>{t.welcome}</h1><p>{t.subtitle}</p></div><div className="pace-note"><span className="sun-orb"><Sparkles size={17} /></span><span><strong>{t.pace}</strong><small>{t.noPressure}</small></span></div></section>
      <section className="brand-hero" aria-label={language === 'tr' ? 'Partner yaklaşımı' : 'The Partner approach'}>
        <div className="brand-hero-copy"><span className="hero-kicker">{language === 'tr' ? 'BİRLİKTE DAHA FAZLASI' : 'MORE, TOGETHER'}</span><h2>{language === 'tr' ? 'Tek başına yapmak zorunda değilsin.' : 'You don’t have to do it alone.'}</h2><p>{language === 'tr' ? 'Hedefinde ilerle. İstersen sana eşlik edecek insanları bul.' : 'Make progress on your goals. Find people to join you when you want.'}</p><button className="primary hero-action" onClick={() => { window.location.hash = 'goals'; setShowForm(true); }}><Plus size={16} />{language === 'tr' ? 'Bir hedef belirle' : 'Set a goal'}<ArrowRight size={15} /></button></div>
        <div className="hero-rings"><img className="hero-together-art" src="/partner-together-hero.webp" alt={language === 'tr' ? 'Mavi ve turuncu figürler birbirine kenetleniyor' : 'Blue and orange figures connecting together'} /></div>
      </section>
      <section className="overview-grid" aria-label={language === 'tr' ? 'Alan özeti' : 'Your space at a glance'}>
        <article className="overview-card"><span className="overview-icon blue"><Goal size={18}/></span><div><small>{language === 'tr' ? 'Aktif hedeflerin' : 'Active goals'}</small><strong>{goals.length}</strong></div><a href="#goals" aria-label={language === 'tr' ? 'Hedeflere git' : 'Go to goals'}><ArrowRight size={17}/></a></article>
        <article className="overview-card"><span className="overview-icon orange"><BookOpen size={18}/></span><div><small>{language === 'tr' ? 'Birlikte odaklan' : 'Focus together'}</small><strong>{language === 'tr' ? 'Bir oda bul' : 'Find a room'}</strong></div><button onClick={() => void openFocusRooms()} aria-label={language === 'tr' ? 'Odak odalarını aç' : 'Open focus rooms'}><ArrowRight size={17}/></button></article>
        <a className="overview-card" href="#activities"><span className="overview-icon blue"><Activity size={18}/></span><div><small>{language === 'tr' ? 'Birlikte planla' : 'Plan together'}</small><strong>{language === 'tr' ? 'Aktiviteleri keşfet' : 'Discover activities'}</strong></div><ArrowRight size={17}/></a>
      </section>
      {message && <div className="notice" role={isErrorMessage ? 'alert' : 'status'}>{message}<button type="button" aria-label={t.dismiss} onClick={() => setMessage('')}><X size={16} /></button></div>}

      {account && !challengeOpen && !focusOpen && !connectOpen && !goalsOpen && <ReminderBanner language={language} getToken={csrfToken} refreshKey={accountSettings} onGoals={() => { window.location.hash = "goals"; }} />}
      {account && !challengeOpen && !focusOpen && !connectOpen && !goalsOpen && <GoalDashboard language={language} refreshKey={`${goals.length}:${dashboardRevision}`} onOpenGoal={id => void loadGoal(id)} />}
      <section className="goals-workspace" id="goals"><section className="section-heading"><div><span className="eyebrow">{t.direction}</span>{goalsOpen ? <h1>{t.goalTitle} <span className="count">{goals.length}</span></h1> : <h2>{t.goalTitle} <span className="count">{goals.length}</span></h2>}</div><button className="primary" onClick={() => { if (!goalsOpen) window.location.hash = "goals"; setShowForm(true); }}><Plus size={17} /> {t.newGoal}</button></section>
      {goalsOpen && <div className="goals-toolbar"><label>{language === "tr" ? "Hedeflerde ara" : "Search goals"}<input type="search" value={goalSearch} onChange={event => setGoalSearch(event.target.value)} placeholder={language === "tr" ? "Başlık veya açıklama" : "Title or description"} /></label><span role="status">{visibleGoals.length} {language === "tr" ? "hedef" : "goals"}</span></div>}
      {goalsOpen && showForm && <form className="goal-create-form" onSubmit={createGoal}>
        <div className="goal-create-heading">
          <span className="goal-icon"><Goal size={20}/></span>
          <div><h2>{language === 'tr' ? 'Yeni hedef oluştur' : 'Create a goal'}</h2>
            <p>{language === 'tr' ? 'Önce hedefini yaz. Diğer ayrıntıları istediğin zaman ekleyebilirsin.' : 'Start with your goal. You can add details whenever you like.'}</p></div>
        </div>
        <div className="goal-create-fields">
          <label htmlFor="goal-title">{t.goalQuestion}
            <input id="goal-title" autoFocus maxLength={160} placeholder={t.placeholder} value={title} onChange={event => setTitle(event.target.value)} required />
          </label>
          <GoalCategoryField language={language} getToken={csrfToken} />
          <details className="goal-create-options">
            <summary>{language === 'tr' ? 'Açıklama ve hedef tarihi ekle' : 'Add a description and target date'}</summary>
            <div className="goal-create-options-grid">
              <label>{language === 'tr' ? 'Açıklama (isteğe bağlı)' : 'Description (optional)'}
                <textarea name="description" maxLength={2000} rows={3} /></label>
              <label>{language === 'tr' ? 'Hedef tarihi (isteğe bağlı)' : 'Target date (optional)'}
                <input type="date" name="targetDate" /></label>
            </div>
          </details>
        </div>
        {createGoalError && <p className="goal-create-error" role="alert">{createGoalError}</p>}
        <div className="goal-create-footer">
          <small>{language === 'tr' ? 'Hedefin varsayılan olarak gizlidir.' : 'Your goal is private by default.'}</small>
          <div><button type="button" className="text-button" disabled={goalBusy} onClick={() => { setShowForm(false); setCreateGoalError(''); }}>{language === 'tr' ? 'Vazgeç' : 'Cancel'}</button>
            <button className="primary" type="submit" disabled={goalBusy}>{t.addGoal}</button></div>
        </div>
      </form>}
      {loading ? <div className="loading-card">{t.loading}</div> : goals.length === 0 ? <div className="empty-state"><div className="empty-art"><div className="paper"><Check size={28} /></div><span className="spark spark-one">✳</span><span className="spark spark-two">✦</span></div><h3>{t.emptyTitle}</h3><p>{t.emptyBody}</p><button className="text-link" onClick={() => { if (!goalsOpen) window.location.hash = "goals"; setShowForm(true); }}>{t.firstGoal} <ArrowRight size={16} /></button></div> : <div className="goal-grid">{visibleGoals.map(goal => <article className="goal-card" key={goal.id}><div className="goal-card-top"><span className="goal-icon"><Goal size={18} /></span><span className="private-label">{t.private}</span></div><h3>{goal.title}</h3>{goal.description && <p>{goal.description}</p>}<div className="goal-meta"><span><CalendarDays size={14} />{goal.targetDate ? new Date(goal.targetDate).toLocaleDateString(language) : t.noDeadline}</span><button className="text-link" onClick={() => void loadGoal(goal.id)}>{t.viewGoal} <ArrowRight size={14} /></button></div></article>)}</div>}
      {goalsOpen && goals.length > 0 && visibleGoals.length === 0 && <div className="empty-state"><h3>{language === "tr" ? "Eşleşen hedef yok" : "No matching goals"}</h3><button className="text-link" onClick={() => setGoalSearch("")}>{language === "tr" ? "Aramayı temizle" : "Clear search"}</button></div>}{!goalsOpen && goals.length > 3 && <a className="text-link goals-view-all" href="#goals">{language === "tr" ? "Tüm hedefleri gör" : "View all goals"} <ArrowRight size={16}/></a>}</section>
      {goalsOpen && account && <GoalCategorySuggestions language={language} getToken={csrfToken} />}
      {challengeOpen && account && <ChallengePanel language={language} userId={account.userId} goals={goals.map(({ id, title }) => ({ id, title }))} getCsrfToken={csrfToken} onClose={() => { setChallengeOpen(false); window.location.hash = 'home'; }} />}
      <section className="focus-section" id="focus">{focusOpen ? <><div className="section-heading"><div><span className="eyebrow">{ft.discover}</span><h2>{ft.title}</h2></div><button className="primary" onClick={() => setFocusFormOpen(value => !value)}><Plus size={17} /> {ft.create}</button></div><p className="focus-intro">{ft.intro}</p>{focusFormOpen && <form className="goal-form focus-form" onSubmit={createFocusRoom}><label>{ft.roomTitle}<input name="roomTitle" maxLength={80} required placeholder={ft.roomTitle} /></label><label>{ft.purpose}<input name="purpose" maxLength={280} required placeholder={ft.purpose} /></label><div className="form-row"><label>{ft.language}<select name="language" defaultValue={language}><option value="en">English</option><option value="tr">Türkçe</option></select></label><label>{ft.capacity}<select name="capacity" defaultValue="4">{[2,3,4,5,6,8,10,12,16,20].map(value => <option key={value} value={value}>{value}</option>)}</select></label><button className="primary" disabled={focusBusy}>{ft.createSubmit}</button></div></form>}{focusBusy && focusRooms.length === 0 ? <div className="loading-card">{t.loading}</div> : focusRooms.length === 0 ? <div className="empty-state focus-empty"><h3>{ft.empty}</h3></div> : <div className="goal-grid">{focusRooms.map(room => <article className="goal-card focus-room-card" key={room.id}><div className="goal-card-top"><span className="goal-icon"><BookOpen size={18} /></span><span className="private-label">{room.createdByMe ? ft.owner : room.language.toUpperCase()}</span></div><h3>{room.title}</h3><p>{room.purpose}</p><div className="room-seats">{room.participantCount} / {room.capacity} {ft.members}</div><div className="goal-meta">{room.joinedByMe ? <button className="text-link" disabled={focusBusy} onClick={() => void leaveFocusRoom(room.id)}>{ft.leave}</button> : <button className="primary" disabled={focusBusy || room.participantCount >= room.capacity} onClick={() => void joinFocusRoom(room.id)}>{ft.join}</button>}{room.createdByMe && <button className="text-link archive-action" disabled={focusBusy} onClick={() => void closeFocusRoom(room.id)}>{ft.close}</button>}</div></article>)}</div>}{joinedRoomId && account && <FocusRoomChat roomId={joinedRoomId} userId={account.userId} language={language} getCsrfToken={csrfToken} isRoomOwner={focusRooms.find(x => x.id === joinedRoomId)?.createdByMe ?? false} receiveFocusEmotes={receiveFocusEmotes} onReceiveFocusEmotesChange={value => { setReceiveFocusEmotes(value); void savePreferences(language, theme, value); }} onParticipantRemoved={handleParticipantRemoved} />}</> : <article className="quiet-card muted focus-promo"><span className="card-kicker">{t.next}</span><h3>{ft.title}</h3><p>{ft.intro}</p><button className="text-link" onClick={() => void openFocusRooms()}>{ft.discover} <ArrowRight size={14} /></button></article>}</section>
      {connectOpen && account && <ConnectPanel userId={account.userId} language={language} getCsrfToken={csrfToken} />}
      <section className="lower-grid"><article className="quiet-card"><span className="card-kicker">{t.reminder}</span><h3>{t.consistency}</h3><p>{t.rest}</p><button className="text-link">{t.intention} <ArrowRight size={14} /></button></article><article className="quiet-card muted"><span className="card-kicker">{t.next}</span><h3>{t.focusTogether}</h3><p>{t.roomPreview}</p><span className="coming-soon">{t.later}</span></article></section>
      <footer>{t.privacy} <span>·</span> {t.steady} <span>·</span> <a href="#privacy">Privacy / Gizlilik</a></footer>
      {focusOpen && joinedRoomId && showFocusFeedback && <FocusValueFeedback language={language} getToken={csrfToken} onClose={() => setShowFocusFeedback(false)} />}
      {focusOpen && joinedRoomId && focusTimer && <section className="focus-timer-panel" aria-label={tt.focused}><div><span className="eyebrow">{tt.focused}</span><FocusTimerDisplay timer={focusTimer} activeLabel={tt.active} pausedLabel={tt.paused} completedLabel={tt.completed} /></div><div className="timer-actions">{!focusTimer.isRunning && !focusTimer.isPaused && <button className="primary" disabled={focusBusy} onClick={() => void applyFocusTimerAction('start')}>{focusTimer.isCompleted ? tt.again : tt.start}</button>}{focusTimer.isRunning && <button className="text-button" disabled={focusBusy} onClick={() => void applyFocusTimerAction('pause')}>{tt.pause}</button>}{focusTimer.isPaused && <button className="primary" disabled={focusBusy} onClick={() => void applyFocusTimerAction('resume')}>{tt.resume}</button>}{(focusTimer.isRunning || focusTimer.isPaused) && <button className="text-button" disabled={focusBusy} onClick={() => void applyFocusTimerAction('complete')}>{tt.complete}</button>}</div></section>}
      </>}
    </main>
    {authMode && <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) { setAuthMode(null); setAuthError(''); } }}><section ref={authDialogRef} className="auth-dialog" role="dialog" aria-modal="true" aria-labelledby="auth-title"><button className="dialog-close" type="button" aria-label={t.close} onClick={() => { setAuthMode(null); setAuthError(''); }}><X size={19} /></button><span className="eyebrow">PARTNER</span><h2 id="auth-title">{authMode === 'login' ? t.loginTitle : t.registerTitle}</h2><p>{authMode === 'login' ? t.loginHint : t.registerHint}</p><form onSubmit={submitAuth}><label htmlFor="auth-email">{t.email}</label><input id="auth-email" type="email" autoComplete="email" value={email} onChange={event => setEmail(event.target.value)} required /><label htmlFor="auth-password">{t.password}</label><input id="auth-password" type="password" autoComplete={authMode === 'login' ? 'current-password' : 'new-password'} minLength={10} value={password} onChange={event => setPassword(event.target.value)} required />{authMode === 'register' && <small className="password-hint">{t.passwordRules}</small>}{authError && <div className="auth-error" role="alert">{authError}</div>}{(authError === t.confirmEmail || authError === t.authFailed) && <button className="text-link auth-switch" type="button" disabled={authBusy} onClick={() => void resendConfirmation()}>{authEmailCopy[language].resend}</button>}<button className="primary auth-submit" disabled={authBusy} type="submit">{authBusy ? t.loading : authMode === 'login' ? t.loginSubmit : t.registerSubmit}</button></form>{authMode === 'login' && <button className="text-link auth-switch" type="button" onClick={() => { setAuthMode(null); setRecoveryOpen(true); }}>{rt.forgot}</button>}<button className="text-link auth-switch" onClick={() => { setAuthMode(authMode === 'login' ? 'register' : 'login'); setAuthError(''); }}>{authMode === 'login' ? t.switchRegister : t.switchLogin}</button><small className="auth-footnote">Your goals are private unless you choose to share them.</small></section></div>}
      {accountSettings && account && <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) setAccountSettings(false); }}><section ref={privacyDialogRef} className="goal-dialog privacy-dialog" role="dialog" aria-modal="true" aria-labelledby="privacy-title"><button className="dialog-close" aria-label={t.close} onClick={() => setAccountSettings(false)}><X size={19} /></button><span className="eyebrow">{pt.title}</span><h2 id="privacy-title">{pt.title}</h2><p className="goal-detail-description">{account.email}</p><ReminderSettings language={language} getToken={csrfToken} /><ProductAnalyticsSettings language={language} getToken={csrfToken} /><div className="detail-section"><button className="primary" disabled={privacyBusy} onClick={() => void exportAccountData()}>{pt.export}</button></div><div className="detail-section"><h3>{pt.deleteTitle}</h3><p className="detail-muted">{pt.deleteDescription}</p><form className="detail-form" onSubmit={deleteAccount}><label>{pt.confirmEmail}<input type="email" autoComplete="off" value={deleteEmail} onChange={event => setDeleteEmail(event.target.value)} required /></label><label>{pt.currentPassword}<input type="password" autoComplete="current-password" value={deletePassword} onChange={event => setDeletePassword(event.target.value)} required /></label><button className="danger-button" disabled={privacyBusy}>{privacyBusy ? pt.deleting : pt.deleteButton}</button></form></div><div className="detail-actions"><button className="text-button" onClick={() => setAccountSettings(false)}>{pt.back}</button></div></section></div>}
    {goalDetails && <div className="dialog-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) setGoalDetails(null); }}><section ref={goalDialogRef} className="goal-dialog" role="dialog" aria-modal="true" aria-labelledby="goal-dialog-title"><button className="dialog-close" aria-label={t.close} onClick={() => setGoalDetails(null)}><X size={19} /></button><span className="eyebrow">{gt.details}</span><h2 id="goal-dialog-title">{goalDetails.goal.title}</h2>{editingGoal ? <form className="detail-form" onSubmit={saveGoal}><label>{gt.details}<input name="title" defaultValue={goalDetails.goal.title} maxLength={160} required /></label><label>{gt.description}<textarea name="description" defaultValue={goalDetails.goal.description ?? ''} maxLength={2000} /></label><label>{gt.targetDate}<input name="targetDate" type="date" defaultValue={goalDetails.goal.targetDate ?? ''} /></label><GoalCategoryField language={language} getToken={csrfToken} initialCategory={goalDetails.goal.categoryId} /><div className="detail-actions"><button className="primary" disabled={goalBusy}>{gt.save}</button><button type="button" className="text-button" onClick={() => setEditingGoal(false)}>{gt.cancel}</button></div></form> : <><p className="goal-detail-description">{goalDetails.goal.description || t.noDeadline}{goalDetails.goal.targetDate ? ` · ${new Date(goalDetails.goal.targetDate).toLocaleDateString(language)}` : ''}</p><div className="detail-actions"><button className="text-link" onClick={() => setEditingGoal(true)}>{gt.edit}</button><button className="text-link archive-action" disabled={goalBusy} onClick={() => void archiveGoal()}>{gt.archive}</button></div><GoalStreak key={`streak-${goalDetails.goal.id}`} goalId={goalDetails.goal.id} language={language} getToken={csrfToken} /><GoalTasks key={goalDetails.goal.id} goalId={goalDetails.goal.id} language={language} getToken={csrfToken} onChanged={() => setDashboardRevision(value => value + 1)} /><div className="detail-section"><h3>{gt.addMetric}</h3>{goalDetails.metrics.map(metric => <div className="metric-row" key={metric.id}><span>{gt[metric.type.toLowerCase() as keyof typeof gt] || metric.type}</span><strong>{metricSummary(metric, gt)}</strong></div>)}{goalDetails.metrics.length === 0 && <p className="detail-muted">{gt.noMetrics}</p>}<form className="compact-form" onSubmit={addMetric}><select aria-label={gt.metricType} value={metricType} onChange={event => { const type = event.target.value; setMetricType(type); setMetricTarget(''); setMetricUnit((language === 'tr' ? {Duration:'dakika',Count:'adet',Distance:'km',Level:'seviye',Milestone:'kilometre taşı',Frequency:'kez'} : {Duration:'minutes',Count:'items',Distance:'km',Level:'level',Milestone:'milestone',Frequency:'times'})[type] ?? ''); }}>{['Duration','Count','Distance','Level','Milestone','Frequency'].map(type => <option key={type} value={type}>{gt[type.toLowerCase() as keyof typeof gt]}</option>)}</select><input aria-label={gt.metricUnit} value={metricUnit} readOnly={metricType === "Milestone"} onChange={event => setMetricUnit(event.target.value)} maxLength={32} required placeholder={gt.metricUnit} />{metricType !== "Milestone" && <input aria-label={metricType === "Level" ? gt.targetLevel : gt.targetValue} type="number" min={metricType === "Level" ? "1" : "0.01"} step={metricType === "Level" ? "1" : "0.01"} value={metricTarget} onChange={event => setMetricTarget(event.target.value)} placeholder={metricType === "Level" ? gt.targetLevel : gt.targetValue} />}{metricType === "Level" && <small>{gt.levelHelp}</small>}<button className="primary" disabled={goalBusy}>{gt.addMetric}</button></form></div>{goalDetails.metrics.length > 0 && <div className="detail-section"><h3>{gt.record}</h3><form className="compact-form" onSubmit={recordProgress}><select aria-label={gt.metricType} value={progressMetric} onChange={event => setProgressMetric(event.target.value)}>{goalDetails.metrics.map(metric => <option key={metric.id} value={metric.id}>{metric.type} · {metric.unit}</option>)}</select>{milestoneCompleted ? <small role="status">{gt.milestoneReached}</small> : <>{selectedProgressMetric?.type.toLowerCase() === 'milestone' ? <small>{gt.milestoneHelp}</small> : <><label>{selectedProgressMetric?.type.toLowerCase() === 'level' ? gt.currentLevel : gt.value}<input aria-label={selectedProgressMetric?.type.toLowerCase() === 'level' ? gt.currentLevel : gt.value} type="number" min={selectedProgressMetric?.type.toLowerCase() === 'level' ? '1' : '0.01'} step={selectedProgressMetric?.type.toLowerCase() === 'level' ? '1' : '0.01'} value={progressValue} onChange={event => setProgressValue(event.target.value)} required placeholder={selectedProgressMetric?.type.toLowerCase() === 'level' ? gt.currentLevel : gt.value} /></label>{selectedProgressMetric?.type.toLowerCase() === 'level' && <small>{gt.levelHelp}</small>}</>}<input aria-label={gt.note} value={progressNote} onChange={event => setProgressNote(event.target.value)} maxLength={500} placeholder={gt.note} /><button className="primary" disabled={goalBusy}>{gt.record}</button></>}</form></div>}<div className="detail-section"><h3>{gt.history}</h3>{goalDetails.progress.length ? goalDetails.progress.map(entry => <div className="progress-row" key={entry.id}><span>{new Date(entry.occurredAt).toLocaleString(language)}</span><strong>{progressSummary(entry, goalDetails.metrics.find(metric => metric.id === entry.metricId), gt)}</strong>{entry.note && <small>{entry.note}</small>}</div>) : <p className="detail-muted">{gt.noProgress}</p>}</div></>}</section></div>}
  </div>;
}
