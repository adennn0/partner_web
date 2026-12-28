import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Check, Plus } from 'lucide-react';
import type { Language } from './i18n';

type Task = { id: string; title: string; completedAt: string | null };

export default function GoalTasks({ goalId, language, getToken, onChanged }: {
  goalId: string; language: Language; getToken: () => Promise<string>; onChanged: () => void;
}) {
  const tr = language === 'tr';
  const [tasks, setTasks] = useState<Task[]>([]);
  const [title, setTitle] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(false);
  const [loading, setLoading] = useState(true);
  const url = `/api/v1/goals/${goalId}/tasks`;
  const load = useCallback(async () => {
    setLoading(true);
    try {
      const response = await fetch(`/api/v1/goals/${goalId}/tasks`, { credentials: 'include' });
      if (!response.ok) throw new Error();
      setTasks(await response.json());
      setError(false);
    } catch { setError(true); }
    finally { setLoading(false); }
  }, [goalId]);
  useEffect(() => { void load(); }, [load]);
  async function mutate(path: string, body?: object) {
    setBusy(true);
    try {
      const token = await getToken();
      const response = await fetch(path, { method: 'POST', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: body ? JSON.stringify(body) : undefined });
      if (!response.ok) throw new Error();
      if (body) setTitle('');
      await load();
      onChanged();
    } catch { setError(true); }
    finally { setBusy(false); }
  }
  function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (title.trim()) void mutate(url, { title: title.trim() });
  }
  return <section className="detail-section goal-tasks">
    <h3>{tr ? 'Sonraki adımlar' : 'Next steps'}</h3>
    <p className="detail-muted">{tr ? 'Hedefini küçük, tamamlanabilir adımlara böl.' : 'Break your goal into small, actionable steps.'}</p>
    {loading ? <p role="status">{tr ? 'Yükleniyor…' : 'Loading…'}</p> :
      tasks.length ? <ul className="goal-task-list">{tasks.map(task =>
        <li key={task.id}><span className={task.completedAt ? 'task-complete' : ''}>{task.title}</span>
          {task.completedAt ? <span className="detail-muted"><Check size={16} /> {tr ? 'Tamamlandı' : 'Completed'}</span> :
            <button type="button" className="text-link" disabled={busy} onClick={() => void mutate(`${url}/${task.id}/complete`)}><Check size={16} /> {tr ? 'Tamamla' : 'Complete'}</button>}
        </li>)}</ul> : <p className="detail-muted">{tr ? 'Henüz adım eklenmedi.' : 'No steps yet.'}</p>}
    {error && <p role="alert">{tr ? 'Adımlar yüklenemedi veya kaydedilemedi.' : 'Could not load or save steps.'} <button type="button" className="text-link" onClick={() => void load()}>{tr ? 'Yeniden dene' : 'Retry'}</button></p>}
    <form className="goal-task-form" onSubmit={add}>
      <label>{tr ? 'Yeni adım' : 'New step'}<input value={title} onChange={event => setTitle(event.target.value)} maxLength={160} required /></label>
      <button className="primary" disabled={busy || !title.trim()}><Plus size={16} /> {tr ? 'Ekle' : 'Add'}</button>
    </form>
  </section>;
}
