import { useEffect, useState } from 'react';
import { ArrowRight, Clock, ListChecks } from 'lucide-react';
import type { Language } from './i18n';

type Dashboard = {
  activeGoalCount: number;
  nextStep: { goalId: string; goalTitle: string; taskId: string; taskTitle: string } | null;
  recentProgress: { goalId: string; goalTitle: string; value: number; unit: string; occurredAt: string }[];
};

export default function GoalDashboard({ language, refreshKey, onOpenGoal }: {
  language: Language; refreshKey: string; onOpenGoal: (id: string) => void;
}) {
  const tr = language === 'tr';
  const [data, setData] = useState<Dashboard | null>(null);
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setFailed(false);
    setData(null);
    fetch('/api/v1/goals/dashboard', { credentials: 'include', signal: controller.signal })
      .then(async response => {
        if (!response.ok) throw new Error();
        return response.json() as Promise<Dashboard>;
      })
      .then(setData)
      .catch(() => { if (!controller.signal.aborted) setFailed(true); });
    return () => controller.abort();
  }, [refreshKey, attempt]);
  return <section className="goal-dashboard" aria-label={tr ? 'Hedef özeti' : 'Goal summary'}>
    {failed ? <p role="alert">{tr ? 'Hedef özeti yüklenemedi.' : 'Could not load your goal summary.'} <button className="text-link" onClick={() => setAttempt(x => x + 1)}>{tr ? 'Tekrar dene' : 'Retry'}</button></p> :
      !data ? <p role="status">{tr ? 'Hedef özeti yükleniyor…' : 'Loading goal summary…'}</p> :
      <>
        <article className="dashboard-panel">
          <span className="dashboard-label"><ListChecks size={17} /> {tr ? 'Sıradaki adım' : 'Next step'}</span>
          {data.nextStep ? <><h3>{data.nextStep.taskTitle}</h3><p>{data.nextStep.goalTitle}</p>
            <button className="text-link" onClick={() => onOpenGoal(data.nextStep!.goalId)}>{tr ? 'Hedefi aç' : 'Open goal'} <ArrowRight size={15} /></button></> :
            <><h3>{tr ? 'Bekleyen adım yok' : 'No pending steps'}</h3><p>{tr ? 'Bir hedefin ayrıntılarından yeni bir adım ekleyebilirsin.' : 'Add a step from any goal’s details.'}</p></>}
        </article>
        <article className="dashboard-panel">
          <span className="dashboard-label"><Clock size={17} /> {tr ? 'Son ilerlemeler' : 'Recent progress'}</span>
          {data.recentProgress.length ? <ul className="dashboard-progress">{data.recentProgress.map((entry, index) =>
            <li key={`${entry.goalId}-${entry.occurredAt}-${index}`}>
              <button className="text-link" onClick={() => onOpenGoal(entry.goalId)}>{entry.goalTitle}</button>
              <span>+{entry.value.toLocaleString(language)} {entry.unit}</span>
              <time dateTime={entry.occurredAt}>{new Date(entry.occurredAt).toLocaleDateString(language)}</time>
            </li>)}</ul> : <p>{tr ? 'Henüz ilerleme kaydı yok.' : 'No progress logged yet.'}</p>}
        </article>
      </>}
  </section>;
}
