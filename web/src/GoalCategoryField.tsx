import { useEffect, useState } from 'react';
import type { Language } from './i18n';

type Category = { id: string; parentId: string | null; tr: string; en: string };

export default function GoalCategoryField({ language, getToken, initialCategory }: {
  language: Language; getToken: () => Promise<string>; initialCategory?: string | null;
}) {
  const tr = language === 'tr';
  const [categories, setCategories] = useState<Category[]>([]);
  const [category, setCategory] = useState(initialCategory ?? '');
  const [loadFailed, setLoadFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const [suggesting, setSuggesting] = useState(false);
  const [label, setLabel] = useState('');
  const [parent, setParent] = useState('');
  const [feedback, setFeedback] = useState<'saved' | 'failed' | null>(null);
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    let active = true;
    fetch('/api/v1/goals/categories', { credentials: 'include' }).then(async response => {
      if (!response.ok) throw new Error();
      const data = await response.json() as Category[];
      if (active) { setCategories(data); setLoadFailed(false); }
    }).catch(() => { if (active) setLoadFailed(true); });
    return () => { active = false; };
  }, [attempt]);

  async function suggest() {
    if (!label.trim()) return;
    setBusy(true); setFeedback(null);
    try {
      const token = await getToken();
      const response = await fetch('/api/v1/goals/category-suggestions', {
        method: 'POST', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ label: label.trim(), parentId: parent || null })
      });
      if (!response.ok) throw new Error();
      setFeedback('saved'); setLabel(''); setSuggesting(false);
      window.dispatchEvent(new Event('goal-category-suggestion-saved'));
    } catch { setFeedback('failed'); }
    finally { setBusy(false); }
  }
  return <div className="goal-category-field">
    <label>{tr ? 'Kategori (isteğe bağlı)' : 'Category (optional)'}
      <select name="categoryId" value={category} onChange={event => setCategory(event.target.value)}>
        <option value="">{tr ? 'Kategori seçme' : 'No category'}</option>
        {initialCategory && !categories.some(x => x.id === initialCategory) && <option value={initialCategory}>{initialCategory}</option>}
        {categories.filter(x => !x.parentId).map(root => <optgroup key={root.id} label={root[language]}>
          <option value={root.id}>{root[language]}</option>
          {categories.filter(x => x.parentId === root.id).map(child => <option key={child.id} value={child.id}>{child[language]}</option>)}
        </optgroup>)}
      </select>
    </label>
    {loadFailed && <span role="status">{tr ? 'Kategoriler yüklenemedi.' : 'Categories could not be loaded.'} <button type="button" className="text-link" onClick={() => setAttempt(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button></span>}
    <button type="button" className="text-link" aria-expanded={suggesting} onClick={() => { setSuggesting(x => !x); setFeedback(null); }}>{tr ? 'Kategori öner' : 'Suggest a category'}</button>
    {suggesting && <div className="category-suggestion">
      <label>{tr ? 'Kategori adı' : 'Category name'}<input value={label} onChange={e => setLabel(e.target.value)} maxLength={80} /></label>
      <label>{tr ? 'Üst kategori' : 'Parent category'}<select value={parent} onChange={e => setParent(e.target.value)}>
        <option value="">{tr ? 'Ana kategori öner' : 'Suggest a root category'}</option>
        {categories.filter(x => !x.parentId).map(x => <option key={x.id} value={x.id}>{x[language]}</option>)}
      </select></label>
      <button type="button" className="primary" disabled={busy || !label.trim()} onClick={() => void suggest()}>{tr ? 'Öneriyi gönder' : 'Submit suggestion'}</button>
    </div>}
    {feedback && <span role="status">{feedback === 'saved'
      ? <>{tr ? 'Önerin kaydedildi.' : 'Your suggestion was saved.'} <a href="#goals">{tr ? 'Hedefler → Kategori önerilerim' : 'Goals → My category suggestions'}</a></>
      : (tr ? 'Öneri gönderilemedi.' : 'Could not submit the suggestion.')}</span>}
  </div>;
}
