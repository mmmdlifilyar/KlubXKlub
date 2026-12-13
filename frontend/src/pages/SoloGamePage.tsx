import { useEffect, useState, type FormEvent } from 'react';
import type { Club, SoloGuessState, SurvivalState } from '../types';
import Button from '../components/ui/Button';
import Card from '../components/ui/Card';
import Timer from '../components/ui/Timer';
import { InputField } from '../components/ui/FormField';
import { EmptyState } from '../components/ui/Feedback';
import { apiBaseUrl } from '../services/api';
import EntityImage from '../components/ui/EntityImage';

interface Leader { rank: number; displayName: string; score: number; achievedAt: string }
interface Props {
  mode: 'Survival' | 'GuessPlayer';
  revealSeconds: number;
  survival: SurvivalState | null;
  guess: SoloGuessState | null;
  error: string;
  busy: boolean;
  onAnswer: (event: FormEvent) => void;
  onClearError: () => void;
  onLeave: () => void;
}

export default function SoloGamePage(props: Props) {
  const [answer, setAnswer] = useState('');
  const [seconds, setSeconds] = useState(0);
  const [leaders, setLeaders] = useState<Leader[]>([]);
  const state = props.mode === 'Survival' ? props.survival : props.guess;
  const deadline = props.guess?.deadlineUtc;

  useEffect(() => {
    if (props.mode !== 'Survival') return;
    let active = true;
    void fetch(`${apiBaseUrl}/games/leaderboard`).then(response => response.ok ? response.json() as Promise<Leader[]> : [])
      .then(rows => { if (active) setLeaders(rows); }).catch(() => { if (active) setLeaders([]); });
    return () => { active = false; };
  }, [props.mode, props.survival?.status]);

  useEffect(() => {
    if (!deadline || state?.status !== 'Playing') { setSeconds(0); return; }
    const update = () => setSeconds(Math.max(0, Math.ceil((new Date(deadline).getTime() - Date.now()) / 1000)));
    update();
    const timer = window.setInterval(update, 250);
    return () => window.clearInterval(timer);
  }, [deadline, state?.status]);

  useEffect(() => { setAnswer(''); }, [state?.roundNumber, state?.status]);

  function submit(event: FormEvent) {
    event.preventDefault();
    if (answer.trim().length < 2 || props.busy || state?.status !== 'Playing') return;
    props.onAnswer(event);
    setAnswer('');
  }

  return <div className={`page-container solo-game-page solo-game-page--${props.mode}`}>
    <header className="solo-game-header">
      <div><span className="eyebrow">TƏK OYUNÇU · {props.mode === 'Survival' ? 'SAĞ QALMA' : 'FUTBOLÇUNU TAP'}</span>
        <h1>{props.mode === 'Survival' ? 'Neçə raund davam gətirəcəksən?' : 'Futbolçunu tanı'}</h1>
        <p>{props.mode === 'Survival' ? 'Hər düzgün cavab bir xal qazandırır. Səhv cavab oyunu bitirir.' : 'Sistem təsadüfi futbolçu seçir və karyera klublarını tədricən açır. Tez tapsan daha çox xal qazanarsan.'}</p>
      </div>
      <Button variant="secondary" onClick={props.onLeave}>Oyundan çıx</Button>
    </header>

    {!state ? <Card padding="lg"><EmptyState title="Oyun vəziyyəti yüklənir" description="Serverlə bağlantı qurulur…" /></Card> : <div className="solo-game-grid">
      <Card padding="lg" className="solo-play-card">
        <div className="solo-score-row"><div><small>{props.mode === 'Survival' ? 'RAUND' : `RAUND ${state.roundNumber}/${props.guess?.totalRounds ?? 10}`}</small><strong>{props.mode === 'Survival' ? state.roundNumber : state.score}</strong><span>{props.mode === 'Survival' ? 'ardıcıl raund' : 'ümumi xal'}</span></div>
          {deadline && state.status === 'Playing' && <Timer seconds={seconds} label="Raund vaxtı" urgent={seconds <= 10} />}
          {props.mode === 'Survival' && <div className="solo-best-score"><small>XAL</small><strong>{state.score}</strong></div>}
        </div>

        {props.mode === 'Survival' && props.survival && <div className="survival-pair">
          <ClubTile club={props.survival.clubA} /><span aria-hidden="true">×</span><ClubTile club={props.survival.clubB} />
        </div>}

        {props.mode === 'GuessPlayer' && <>
          <div className="guess-clue-heading"><strong>Bu futbolçunun oynadığı klublar</strong><span>{props.guess?.revealedClubs.length ?? 0} klub · düzgün cavab {Math.max(1, 6 - (props.guess?.revealedClubs.length ?? 0))} xal</span></div>
          <small className="field-hint">Yeni klub hər {props.revealSeconds} saniyədən bir açılır.</small>
          <ol className="guess-career-list">{props.guess?.revealedClubs.map((club, index) => <li key={`${club.id}-${index}`}><span>{index + 1}</span><ClubTile club={club} /></li>)}</ol>
          {props.guess?.lastRoundPlayerName && <PlayerReveal name={props.guess.lastRoundPlayerName} photoUrl={props.guess.lastRoundPlayerPhotoUrl} attribution={props.guess.lastRoundPlayerPhotoAttribution} sourceUrl={props.guess.lastRoundPlayerPhotoSourceUrl} />}
        </>}

        {props.error && <div className="inline-error" role="alert">{props.error}</div>}
        {state.status === 'Playing' ? <form className="solo-answer-form" onSubmit={submit}>
          <InputField id="solo-answer" name="solo-answer" label="Futbolçunun adı" value={answer} onChange={event => { setAnswer(event.target.value); props.onClearError(); }} placeholder="Məsələn, Lionel Messi" autoComplete="off" maxLength={80} required />
          <Button type="submit" size="lg" loading={props.busy} disabled={answer.trim().length < 2}>Cavabı yoxla</Button>
          {props.guess?.cooldownUntilUtc && new Date(props.guess.cooldownUntilUtc).getTime() > Date.now() && <small className="field-hint">Bir saniyə sonra yenidən cəhd edə bilərsən.</small>}
        </form> : <div className={`solo-result solo-result--${state.status === 'Ended' ? 'ended' : 'ready'}`} role="status">
          <strong>{props.mode === 'Survival'
            ? state.result === 'WrongAnswer' ? 'Oyun bitdi' : 'Bütün klub cütləri tamamlandı'
            : 'Oyun başa çatdı'}</strong>
          {state.correctPlayerName && <PlayerReveal name={state.correctPlayerName} photoUrl={props.guess?.correctPlayerPhotoUrl} attribution={props.guess?.correctPlayerPhotoAttribution} sourceUrl={props.guess?.correctPlayerPhotoSourceUrl} />}
          <span>Yekun xal: {state.score}</span>
          <Button onClick={props.onLeave}>Əsas səhifəyə qayıt</Button>
        </div>}
      </Card>

      {props.mode === 'Survival' && <Card padding="md" className="survival-leaderboard">
        <div className="leaderboard-heading"><div><span className="eyebrow">ƏN YAXŞI NƏTİCƏLƏR</span><h2>Sağ qalma cədvəli</h2></div><span>TOP 20</span></div>
        {leaders.length ? <ol>{leaders.map(item => <li key={`${item.rank}-${item.displayName}`}><b>{String(item.rank).padStart(2, '0')}</b><span>{item.displayName}</span><strong>{item.score}</strong></li>)}</ol> : <EmptyState title="Hələ nəticə yoxdur" description="Daxil olmuş oyunçuların ən yaxşı xalları burada görünəcək." icon="♛" />}
      </Card>}
    </div>}
  </div>;
}

function ClubTile({ club }: { club: Club }) {
  return <div className="solo-club-tile"><EntityImage src={club.logoUrl} alt={`${club.name} loqosu`} name={club.name} className="solo-club-image" title={[club.logoAttribution, club.logoSourceUrl].filter(Boolean).join(' · ')}/><strong>{club.name}</strong><small>{club.country}</small>{club.logoAttribution && <small title={club.logoSourceUrl ?? undefined}>{club.logoAttribution}</small>}</div>;
}

function PlayerReveal({ name, photoUrl, attribution, sourceUrl }: { name: string; photoUrl?: string | null; attribution?: string | null; sourceUrl?: string | null }) {
  return <div className="guess-player-reveal" role="status">
    <EntityImage src={photoUrl} alt={`${name} futbolçusunun şəkli`} name={name} className="guess-player-image" loading="eager" />
    <div><small>FUTBOLÇU AÇILDI</small><strong>{name}</strong>{attribution && <small>{attribution}</small>}{sourceUrl && <a href={sourceUrl} target="_blank" rel="noreferrer">Şəkil mənbəyi və lisenziyası</a>}</div>
  </div>;
}
