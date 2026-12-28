import { useEffect, useState } from 'react';
import type { Language } from './i18n';

type Value = 'helpful' | 'neutral' | 'notHelpful';

export default function FocusValueFeedback({ language, getToken, onClose }: {
  language: Language; getToken: () => Promise<string>; onClose: () => void;
}) {
  const tr = language === 'tr';
  const [allowed, setAllowed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    let active = true;
    fetch('/api/v1/me/product-analytics', { credentials: 'include' })
      .then(r => r.ok ? r.json() as Promise<{ enabled: boolean }> : null)
      .then(data => { if (active) setAllowed(data?.enabled === true); })
      .catch(() => undefined);
    return () => { active = false; };
  }, []);
  async function submit(value: Value) {
    setBusy(true); setFailed(false);
    try {
      const token = await getToken();
      const response = await fetch('/api/v1/me/focus-value-feedback', {
        method: 'POST', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ value })
      });
      if (!response.ok) throw new Error();
      onClose();
    } catch { setFailed(true); }
    finally { setBusy(false); }
  }
  if (!allowed) return null;
  return <section className="detail-section focus-value-feedback" aria-label={tr ? 'Oturum geri bildirimi' : 'Session feedback'}>
    <strong>{tr ? 'Bu oturum senin için faydalı mıydı?' : 'Was this session helpful to you?'}</strong>
    <p className="detail-muted">{tr ? 'İsteğe bağlı. Yanıtın ürün ölçümüne toplu olarak eklenir.' : 'Optional. Your answer is included in aggregate product metrics.'}</p>
    <div className="detail-actions">
      {([['helpful', tr ? 'Faydalı' : 'Helpful'], ['neutral', tr ? 'Kararsızım' : 'Neutral'], ['notHelpful', tr ? 'Faydalı değildi' : 'Not helpful']] as const)
        .map(([value, label]) => <button key={value} type="button" className="text-button" disabled={busy} onClick={() => void submit(value)}>{label}</button>)}
      <button type="button" className="text-button" disabled={busy} onClick={onClose}>{tr ? 'Atla' : 'Skip'}</button>
    </div>
    {failed && <p role="alert">{tr ? 'Yanıt kaydedilemedi. Tekrar deneyebilirsin.' : 'Could not save your answer. You can retry.'}</p>}
  </section>;
}
