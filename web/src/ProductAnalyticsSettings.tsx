import { useEffect, useState } from 'react';
import type { Language } from './i18n';

export default function ProductAnalyticsSettings({ language, getToken }: {
  language: Language; getToken: () => Promise<string>;
}) {
  const tr = language === 'tr';
  const [enabled, setEnabled] = useState<boolean | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<'saved' | 'failed' | null>(null);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let active = true;
    fetch('/api/v1/me/product-analytics', { credentials: 'include' })
      .then(async response => { if (!response.ok) throw new Error(); return response.json() as Promise<{ enabled: boolean }>; })
      .then(data => { if (active) { setEnabled(data.enabled); setMessage(null); } })
      .catch(() => { if (active) setMessage('failed'); });
    return () => { active = false; };
  }, [attempt]);
  async function save() {
    if (enabled === null) return;
    setBusy(true); setMessage(null);
    try {
      const token = await getToken();
      const response = await fetch('/api/v1/me/product-analytics', { method: 'PUT', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ enabled, locale: language }) });
      if (!response.ok) throw new Error();
      setMessage('saved');
    } catch { setMessage('failed'); }
    finally { setBusy(false); }
  }
  return <section className="detail-section reminder-settings">
    <h3>{tr ? 'Ürün ölçümü' : 'Product analytics'}</h3>
    <p className="detail-muted">{tr ? 'İzin verirsen hedef, oda, bağlantı ve meydan okuma işlemleri ile isteğe bağlı odak geri bildirimin günlük toplamlar olarak sayılır. Metinler ve kullanıcı kimliği olay kaydına eklenmez.' : 'If you opt in, goal, room, connection and challenge actions and optional focus feedback are counted in daily totals. Event records contain no text or user ID.'}</p>
    {enabled !== null && <div className="reminder-form">
      <label className="streak-check"><input type="checkbox" checked={enabled} onChange={e => { setEnabled(e.target.checked); setMessage(null); }}/>
        {tr ? 'Ürün ölçümüne izin ver' : 'Allow product analytics'}</label>
      <button className="primary" disabled={busy} onClick={() => void save()}>{tr ? 'Tercihi kaydet' : 'Save preference'}</button>
    </div>}
    {message && <p role="status">{message === 'saved' ? (tr ? 'Kaydedildi.' : 'Saved.') : (tr ? 'İşlem tamamlanamadı.' : 'Could not complete the request.')}</p>}
    {enabled === null && message === 'failed' && <button className="text-link" onClick={() => setAttempt(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button>}
  </section>;
}
