import { useCallback, useEffect, useState } from 'react';
import type { Language } from './i18n';

type Suggestion = {
  id: string; label: string; parentId: string | null; createdAt: string;
  status: 'pending' | 'approved' | 'rejected' | 'withdrawn';
  reviewedAt?: string | null;
  publishedCategory?: { id: string; tr: string; en: string } | null;
  reviewNote?: string | null;
};
type Page = { items: Suggestion[]; hasMore: boolean };

export default function GoalCategorySuggestions({ language, getToken }: {
  language: Language; getToken: () => Promise<string>;
}) {
  const tr = language === 'tr';
  const [open, setOpen] = useState(false);
  const [items, setItems] = useState<Suggestion[]>([]);
  const [hasMore, setHasMore] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState(false);
  const [confirmId, setConfirmId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async (offset: number) => {
    setLoading(true); setError(false);
    try {
      const response = await fetch('/api/v1/goals/category-suggestions?offset=' + offset, { credentials: 'include' });
      if (!response.ok) throw new Error();
      const page = await response.json() as Page;
      setItems(current => offset === 0 ? page.items : [...current, ...page.items.filter(x => !current.some(y => y.id === x.id))]);
      setHasMore(page.hasMore);
    } catch { setError(true); }
    finally { setLoading(false); }
  }, []);

  useEffect(() => {
    const saved = () => { setOpen(true); void load(0); };
    window.addEventListener('goal-category-suggestion-saved', saved);
    return () => window.removeEventListener('goal-category-suggestion-saved', saved);
  }, [load]);

  async function withdraw(id: string) {
    setBusy(true); setError(false);
    try {
      const token = await getToken();
      const response = await fetch(`/api/v1/goals/category-suggestions/${id}/withdraw`, {
        method: 'POST', credentials: 'include', headers: { 'X-CSRF-TOKEN': token }
      });
      if (!response.ok) throw new Error();
      const updated = await response.json() as Suggestion;
      setItems(current => current.map(item => item.id === id ? updated : item));
      setConfirmId(null);
    } catch { setError(true); }
    finally { setBusy(false); }
  }

  const statusNames = tr
    ? { pending: 'Beklemede', approved: 'Onaylandı', rejected: 'Reddedildi', withdrawn: 'Geri çekildi' }
    : { pending: 'Pending', approved: 'Approved', rejected: 'Rejected', withdrawn: 'Withdrawn' };

  return <section className="category-history">
    <button type="button" className="match-settings-button" aria-expanded={open} onClick={() => {
      setOpen(!open);
      if (!open) void load(0);
    }}>{tr ? 'Kategori önerilerim' : 'My category suggestions'}</button>
    {open && <div className="category-history-content">
      <p>{tr ? 'Önerilerinin durumunu burada takip edebilirsin.' : 'Track the status of your suggestions here.'}</p>
      {loading && <p role="status">{tr ? 'Yükleniyor…' : 'Loading…'}</p>}
      {error && <p role="alert">{tr ? 'İşlem tamamlanamadı.' : 'Could not complete the request.'} <button type="button" className="text-button" onClick={() => void load(0)}>{tr ? 'Yenile' : 'Refresh'}</button></p>}
      {!loading && !error && !items.length && <p>{tr ? 'Henüz kategori önerin yok.' : 'You have no category suggestions yet.'}</p>}
      <ul>{items.map(item => <li key={item.id}>
        <div><strong>{item.label}</strong><small>{new Date(item.createdAt).toLocaleDateString(language)}</small>
          {item.publishedCategory && <small>{tr ? 'Yayımlanan kategori' : 'Published category'} · {item.publishedCategory[tr ? 'tr' : 'en']}</small>}
          {item.reviewNote && <small>{tr ? 'İnceleme notu' : 'Review note'} · {item.reviewNote}</small>}
        </div>
        <span className="category-status">{statusNames[item.status]}</span>
        {item.status === 'pending' && (confirmId === item.id
          ? <div className="category-actions"><button type="button" className="text-button" disabled={busy} onClick={() => void withdraw(item.id)}>{tr ? 'Geri çekmeyi onayla' : 'Confirm withdrawal'}</button><button type="button" className="text-button" onClick={() => setConfirmId(null)}>{tr ? 'Vazgeç' : 'Cancel'}</button></div>
          : <button type="button" className="text-button" disabled={busy} onClick={() => setConfirmId(item.id)}>{tr ? 'Geri çek' : 'Withdraw'}</button>)}
      </li>)}</ul>
      {hasMore && <button type="button" className="text-button" disabled={loading} onClick={() => void load(items.length)}>{tr ? 'Daha fazlasını göster' : 'Load more'}</button>}
    </div>}
  </section>;
}
