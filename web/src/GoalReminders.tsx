import { useEffect, useState, type FormEvent } from 'react';
import { Bell } from 'lucide-react';
import type { Language } from './i18n';

type Reminder = {
  enabled: boolean; intervalDays: number; reminderTime: string; quietStart: string;
  quietEnd: string; timezone: string; due: boolean;
};
type Props = { language: Language; getToken: () => Promise<string> };

export function ReminderSettings({ language, getToken }: Props) {
  const tr = language === 'tr';
  const [value, setValue] = useState<Reminder | null>(null);
  const [error, setError] = useState(false);
  const [saved, setSaved] = useState(false);
  const [busy, setBusy] = useState(false);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let active = true;
    const zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
    fetch(`/api/v1/me/goal-reminders?timezone=${encodeURIComponent(zone)}`, { credentials: 'include' })
      .then(async response => { if (!response.ok) throw new Error(); return response.json() as Promise<Reminder>; })
      .then(data => { if (active) { setValue(data); setError(false); } })
      .catch(() => { if (active) setError(true); });
    return () => { active = false; };
  }, [attempt]);
  function change(patch: Partial<Reminder>) {
    setValue(current => current ? { ...current, ...patch } : current); setSaved(false); setError(false);
  }
  async function save(event: FormEvent) {
    event.preventDefault();
    if (!value) return;
    setBusy(true); setError(false); setSaved(false);
    try {
      const token = await getToken();
      const response = await fetch('/api/v1/me/goal-reminders', { method: 'PUT', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({
          ...value, reminderTime: value.reminderTime.slice(0, 5) + ':00',
          quietStart: value.quietStart.slice(0, 5) + ':00', quietEnd: value.quietEnd.slice(0, 5) + ':00'
        }) });
      if (!response.ok) throw new Error();
      setValue(await response.json()); setSaved(true);
    } catch { setError(true); }
    finally { setBusy(false); }
  }
  return <section className="detail-section reminder-settings">
    <h3><Bell size={16}/> {tr ? 'Hedef hatırlatmaları' : 'Goal reminders'}</h3>
    <p className="detail-muted">{tr ? 'Uygulama içinde isteğe bağlı hatırlatma al.' : 'Opt in to reminders inside Partner.'}</p>
    {!value && !error && <p role="status">{tr ? 'Yükleniyor…' : 'Loading…'}</p>}
    {error && <p role="alert">{tr ? 'Ayarlar yüklenemedi veya kaydedilemedi. Hatırlatma saati sessiz saatlerin dışında olmalı.' : 'Could not load or save settings. Choose a reminder time outside quiet hours.'}
      {!value && <button className="text-link" onClick={() => setAttempt(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button>}</p>}
    {value && <form className="reminder-form" onSubmit={save}>
      <label className="streak-check"><input type="checkbox" checked={value.enabled} onChange={e => change({ enabled: e.target.checked })}/>{tr ? 'Hatırlatmaları aç' : 'Enable reminders'}</label>
      {value.enabled && <>
        <label>{tr ? 'Sıklık' : 'Frequency'}<select value={value.intervalDays} onChange={e => change({ intervalDays: Number(e.target.value) })}>
          <option value={1}>{tr ? 'Günlük' : 'Daily'}</option><option value={7}>{tr ? 'Haftalık' : 'Weekly'}</option>
        </select></label>
        <label>{tr ? 'Hatırlatma saati' : 'Reminder time'}<input type="time" required value={value.reminderTime.slice(0, 5)} onChange={e => change({ reminderTime: e.target.value })}/></label>
        <div className="reminder-hours">
          <label>{tr ? 'Sessiz saat başlangıcı' : 'Quiet hours start'}<input type="time" required value={value.quietStart.slice(0, 5)} onChange={e => change({ quietStart: e.target.value })}/></label>
          <label>{tr ? 'Sessiz saat bitişi' : 'Quiet hours end'}<input type="time" required value={value.quietEnd.slice(0, 5)} onChange={e => change({ quietEnd: e.target.value })}/></label>
        </div>
        <label>{tr ? 'Saat dilimi' : 'Timezone'}<input required value={value.timezone} onChange={e => change({ timezone: e.target.value })}/></label>
        <small className="detail-muted">{tr ? 'Hatırlatma saati sessiz saatlerin dışında olmalı. Hatırlatmalar Genel Bakış’ta görünür.' : 'Choose a time outside quiet hours. Reminders appear in Overview.'}</small>
      </>}
      <button className="primary" disabled={busy}>{tr ? 'Hatırlatmaları kaydet' : 'Save reminders'}</button>
      {saved && <span role="status">{tr ? 'Kaydedildi.' : 'Saved.'}</span>}
    </form>}
  </section>;
}

export function ReminderBanner({ language, getToken, refreshKey, onGoals }: Props & { refreshKey: boolean; onGoals: () => void }) {
  const [due, setDue] = useState(false);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    let active = true;
    const refresh = () => {
      if (document.hidden) return;
      fetch('/api/v1/me/goal-reminders', { credentials: 'include' }).then(async response => {
        if (response.ok && active) setDue(Boolean((await response.json() as Reminder).due));
      }).catch(() => undefined);
    };
    refresh();
    const timer = window.setInterval(refresh, 60_000);
    document.addEventListener('visibilitychange', refresh);
    return () => { active = false; window.clearInterval(timer); document.removeEventListener('visibilitychange', refresh); };
  }, [refreshKey]);
  async function dismiss() {
    try {
      const token = await getToken();
      const response = await fetch('/api/v1/me/goal-reminders/dismiss', {
        method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token }
      });
      if (!response.ok) throw new Error();
      setDue(Boolean((await response.json() as Reminder).due)); setFailed(false);
    } catch { setFailed(true); }
  }
  if (!due) return null;
  return <aside className="goal-reminder-banner" aria-label={language === 'tr' ? 'Hedef hatırlatması' : 'Goal reminder'}>
    <Bell size={19}/><div><strong>{language === 'tr' ? 'Hedeflerine göz atma zamanı' : 'Time to check your goals'}</strong>
      <p>{language === 'tr' ? 'İstersen sıradaki adımına göz at.' : 'Take a look at your next step when you’re ready.'}</p>
      {failed && <small role="alert">{language === 'tr' ? 'Kapatılamadı. Tekrar dene.' : 'Could not dismiss. Try again.'}</small>}</div>
    <button className="text-link" onClick={onGoals}>{language === 'tr' ? 'Hedefler' : 'Goals'}</button>
    <button className="text-button" onClick={() => void dismiss()}>{language === 'tr' ? 'Kapat' : 'Dismiss'}</button>
  </aside>;
}
