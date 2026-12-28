import { useEffect, useState } from 'react';
import { Trophy } from 'lucide-react';
import type { Language } from './i18n';

type Achievement = { challengeId: string; title: string; targetValue: number; metricUnit: string; awardedAt: string };
type Page = { items: Achievement[]; hasMore: boolean };

export default function ChallengeAchievements({ language }: { language: Language }) {
  const tr = language === 'tr';
  const [items, setItems] = useState<Achievement[]>([]);
  const [more, setMore] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const [offset, setOffset] = useState(0);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setLoading(true); setError(false);
    fetch('/api/v1/challenges/achievements?offset=' + offset, { credentials: 'include', signal: controller.signal })
      .then(response => { if (!response.ok) throw new Error(); return response.json() as Promise<Page>; })
      .then(page => {
        setItems(previous => offset === 0 ? page.items : [...previous, ...page.items.filter(item => !previous.some(x => x.challengeId === item.challengeId))]);
        setMore(page.hasMore);
      })
      .catch(() => { if (!controller.signal.aborted) setError(true); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [offset, attempt]);
  return <section className="achievement-section" aria-label={tr ? 'Özel başarıların' : 'Your private achievements'}>
    <h3>{tr ? 'Özel başarıların' : 'Your private achievements'}</h3>
    <p>{tr ? 'Beyan ettiğin ilerleme hedefe ulaştığında başarı burada görünür. Yalnızca sen görebilirsin.' : 'Achievements appear when your self-reported progress reaches the target. Only you can see this list.'}</p>
    {error && <p role="alert">{tr ? 'Başarılar yüklenemedi.' : 'Could not load achievements.'} <button className="text-button" onClick={() => setAttempt(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button></p>}
    {!loading && !error && !items.length && <div className="empty-state"><Trophy size={24}/><h3>{tr ? 'Henüz başarı yok' : 'No achievements yet'}</h3><p>{tr ? 'Bir meydan okumada hedefe ulaştığında burada göreceksin.' : 'Reach a challenge target to see it here.'}</p></div>}
    <div className="challenge-list">{items.map(item => <article className="challenge-card achievement-card" key={item.challengeId}>
      <Trophy size={22}/><div><h3>{item.title}</h3><p>{item.targetValue.toLocaleString(language)} {item.metricUnit}</p>
        <time dateTime={item.awardedAt}>{new Date(item.awardedAt).toLocaleDateString(language)}</time></div>
    </article>)}</div>
    {loading && <p role="status">{tr ? 'Yükleniyor…' : 'Loading…'}</p>}
    {more && !error && <button className="text-button" disabled={loading} onClick={() => setOffset(items.length)}>{tr ? 'Daha fazla yükle' : 'Load more'}</button>}
  </section>;
}
