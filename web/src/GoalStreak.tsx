import { useEffect, useState, type FormEvent } from 'react';
import type { Language } from './i18n';

type Plan = { enabled: boolean; days: number[]; weeklyFlex: boolean; startsOn: string | null; current: number };
const weekdays = [1, 2, 3, 4, 5, 6, 0];

export default function GoalStreak({ goalId, language, getToken }: {
  goalId: string; language: Language; getToken: () => Promise<string>;
}) {
  const tr = language === 'tr';
  const [plan, setPlan] = useState<Plan | null>(null);
  const [enabled, setEnabled] = useState(false);
  const [days, setDays] = useState<number[]>([1, 2, 3, 4, 5]);
  const [flex, setFlex] = useState(true);
  const [error, setError] = useState(false);
  const [busy, setBusy] = useState(false);
  const [retry, setRetry] = useState(0);
  const [saved, setSaved] = useState(false);
  const url = `/api/v1/goals/${goalId}/streak`;
  function apply(data: Plan) {
    setPlan(data); setEnabled(data.enabled); setDays(data.days); setFlex(data.weeklyFlex);
  }
  useEffect(() => {
    let active = true;
    fetch(url, { credentials: 'include' }).then(async response => {
      if (!response.ok) throw new Error();
      const data = await response.json() as Plan;
      if (active) { apply(data); setError(false); }
    }).catch(() => { if (active) setError(true); });
    return () => { active = false; };
  }, [url, retry]);
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!days.length) return;
    setBusy(true); setError(false); setSaved(false);
    try {
      const token = await getToken();
      const response = await fetch(url, { method: 'PUT', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ enabled, days, weeklyFlex: flex }) });
      if (!response.ok) throw new Error();
      apply(await response.json()); setSaved(true);
    } catch { setError(true); }
    finally { setBusy(false); }
  }
  const formatter = new Intl.DateTimeFormat(language, { weekday: 'short', timeZone: 'UTC' });
  return <section className="detail-section streak-section">
    <h3>{tr ? 'Esnek seri' : 'Flexible streak'}</h3>
    {!plan && !error && <p role="status">{tr ? 'Yükleniyor…' : 'Loading…'}</p>}
    {error && <p role="alert">{tr ? 'Seri ayarları yüklenemedi veya kaydedilemedi.' : 'Could not load or save streak settings.'}
      {!plan && <button className="text-link" onClick={() => setRetry(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button>}</p>}
    {plan && <>
      <p className="detail-muted">{tr ? `Mevcut seri: ${plan.current} planlı gün` : `Current streak: ${plan.current} planned days`}</p>
      <form className="streak-form" onSubmit={save}>
        <label className="streak-check"><input type="checkbox" checked={enabled} onChange={e => { setEnabled(e.target.checked); setSaved(false); }} />{tr ? 'Seriyi etkinleştir' : 'Enable streak'}</label>
        {enabled && <>
          <fieldset><legend>{tr ? 'Planlı günler' : 'Planned days'}</legend><div className="streak-days">{weekdays.map(day =>
            <label key={day}><input type="checkbox" checked={days.includes(day)} onChange={e => {
              setDays(current => e.target.checked ? [...current, day] : current.filter(x => x !== day)); setSaved(false);
            }} />{formatter.format(new Date(Date.UTC(2024, 0, 7 + day)))}</label>)}</div></fieldset>
          <label className="streak-check"><input type="checkbox" checked={flex} onChange={e => { setFlex(e.target.checked); setSaved(false); }} />{tr ? 'Haftada bir kaçırılan günü telafi et' : 'Allow one missed day per week'}</label>
          <p className="detail-muted">{tr ? 'Tamamlanan görevler ve ilerleme kayıtları sayılır. Ayar değişirse seri bugünden yeniden hesaplanır.' : 'Completed tasks and progress entries count. Changing settings restarts the calculation from today.'}</p>
        </>}
        <button className="primary" disabled={busy || !days.length}>{tr ? 'Seri ayarlarını kaydet' : 'Save streak settings'}</button>
        {saved && <span role="status">{tr ? 'Kaydedildi.' : 'Saved.'}</span>}
      </form>
    </>}
  </section>;
}
