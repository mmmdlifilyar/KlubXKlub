import { useEffect, useState, type FormEvent } from 'react';
import type { LobbyMode } from '../types/ui';
import Button from '../components/ui/Button';
import Card from '../components/ui/Card';
import { InputField, SelectField } from '../components/ui/FormField';
import Tabs from '../components/ui/Tabs';
import StepCard from '../components/game/StepCard';
import { getGameRegistry, type GameGroupOption } from '../services/api';
import type { League } from '../types';

interface Props {
  mode: LobbyMode; onModeChange: (mode: LobbyMode) => void; displayName: string; onDisplayNameChange: (value: string) => void;
  roomCode: string; onRoomCodeChange: (value: string) => void; pointsToWin: number; onPointsToWinChange: (value: number) => void;
  clubSelectionSeconds: number; onClubSelectionSecondsChange: (value: number) => void; answerSeconds: number; onAnswerSecondsChange: (value: number) => void;
  revealSeconds: number; onRevealSecondsChange: (value: number) => void;
  gameMode: 'Classic' | 'Random5' | 'Survival' | 'GuessPlayer'; onGameModeChange: (value: Props['gameMode']) => void;
  guessSinglePlayer: boolean; onGuessSinglePlayerChange: (value: boolean) => void;
  leagueMode: 'Global' | 'TopFive' | 'TopClubs' | 'Custom'; onLeagueModeChange: (value: 'Global' | 'TopFive' | 'TopClubs' | 'Custom') => void;
  leagueId: string; onLeagueIdChange: (value: string) => void; leagues: League[]; busy: boolean; error: string; onSubmit: (event: FormEvent) => void;
}

const scoreOptions = [3, 5].map(value => ({ value, label: `${value} xal` }));
const clubTimeOptions = [30, 45, 60, 90, 120].map(value => ({ value, label: `${value} saniyə` }));
const answerTimeOptions = [10, 15, 20, 30, 45, 60].map(value => ({ value, label: `${value} saniyə` }));
const revealTimeOptions = [5, 10, 15, 20].map(value => ({ value, label: `Hər ${value} saniyədən bir` }));

export default function HomePage(props: Props) {
  const [groups, setGroups] = useState<GameGroupOption[]>([]);
  const [registryError, setRegistryError] = useState('');
  const [groupId, setGroupId] = useState('shared-player');
  const [step, setStep] = useState(1);
  const [leagueSearch, setLeagueSearch] = useState('');
  async function loadRegistry() {
    try { setGroups(await getGameRegistry()); setRegistryError(''); }
    catch { setRegistryError('Oyun rejimləri yüklənmədi. API-ni yenidən başladıb bir daha yoxlayın.'); }
  }
  useEffect(() => { void loadRegistry(); }, []);
  useEffect(() => { setLeagueSearch(props.leagues.find(x => x.id === props.leagueId)?.name ?? ''); }, [props.leagueId, props.leagues]);

  const group = groups.find(x => x.id === groupId);
  const modeDefinition = group?.modes.find(x => x.id === (props.gameMode === 'GuessPlayer' && props.guessSinglePlayer ? 'GuessPlayerSolo' : props.gameMode));
  const solo = props.gameMode === 'Survival' || (props.gameMode === 'GuessPlayer' && props.guessSinglePlayer);
  const creating = solo || props.mode === 'create';
  const isGuess = props.gameMode === 'GuessPlayer';
  const topFiveIds = new Set(['GB1', 'ES1', 'IT1', 'L1', 'FR1']);
  const randomFiveAvailable = props.leagueMode === 'Global' || (props.leagueMode === 'TopFive'
    ? props.leagues.filter(x => topFiveIds.has(x.id)).reduce((n, x) => n + x.seniorClubCount, 0) >= 5
    : props.leagueMode === 'TopClubs'
      ? props.leagues.reduce((n, x) => n + x.topClubCount, 0) >= 5
      : (props.leagues.find(x => x.id === props.leagueId)?.seniorClubCount ?? 0) >= 5);

  function selectGroup(value: GameGroupOption) {
    setGroupId(value.id); setStep(2); setErrorClear();
    const first = value.modes[0];
    if (first.id === 'GuessPlayerSolo') { props.onGameModeChange('GuessPlayer'); props.onGuessSinglePlayerChange(true); }
    else if (first.id === 'GuessPlayer') { props.onGameModeChange('GuessPlayer'); props.onGuessSinglePlayerChange(false); }
    else props.onGameModeChange(first.id as Props['gameMode']);
  }
  function selectMode(id: string) {
    if (id === 'GuessPlayerSolo') { props.onGameModeChange('GuessPlayer'); props.onGuessSinglePlayerChange(true); }
    else if (id === 'GuessPlayer') { props.onGameModeChange('GuessPlayer'); props.onGuessSinglePlayerChange(false); }
    else { props.onGameModeChange(id as Props['gameMode']); props.onGuessSinglePlayerChange(false); }
    props.onModeChange('create'); setStep(3); setErrorClear();
  }
  function setErrorClear() { /* Selection state is owned by the parent; the next submit refreshes any stale error. */ }
  const leagueOptions = [{ value: 'Global', label: 'Bütün klublar' }, { value: 'TopFive', label: 'Top 5 liqa' }, { value: 'TopClubs', label: 'Top klublar' }, { value: 'Custom', label: 'Bir liqa seç' }];

  return <div className="page-container home-page">
    <div className="home-grid">
      <div className="home-intro-column">
        <section className="hero-panel"><div className="hero-eyebrow"><i/> CANLI FUTBOL DUELİ</div><h1>Futbol biliyini <span>sına.</span></h1><p>Sevdiyin oyun rejimini seç, dostunla yarış və futbol biliyini göstər.</p><div className="hero-match"><span className="team-pill team-pill--blue">ARS</span><b>×</b><span className="team-pill team-pill--amber">RMA</span><span className="hero-match-caption">Bir otaq · İki oyunçu · Canlı yarış</span></div><div className="hero-decoration" aria-hidden="true"><span/><span/><span/></div></section>
        <section className="steps-section"><div className="steps-heading"><span className="eyebrow">NECƏ İŞLƏYİR</span><h2>Oyuna hazırlaş</h2></div><div className="steps-list"><StepCard number="01" title="Oyunu seç" description="Ortaq futbolçu və ya futbolçu təxmin etmə rejimi."/><StepCard number="02" title="Rejimi qur" description="Tək oyna və ya dostunla otaq aç."/><StepCard number="03" title="Yarışa başla" description="Cavabları tap, xal topla və qalib gəl."/></div></section>
      </div>
      <Card className="lobby-card game-setup" padding="lg">
        <div className="lobby-card-heading"><div><span className="eyebrow">OYUNA BAŞLA</span><h2>{step === 1 ? 'Oyun seç' : step === 2 ? 'Rejimi seç' : creating ? 'Oyunu qur' : 'Otağa qoşul'}</h2><p>{step === 1 ? 'Əvvəlcə oynamaq istədiyin oyunu seç.' : group?.description}</p></div><span className="ball-mark" aria-hidden="true">⚽</span></div>
        {registryError && <div className="inline-error" role="alert">{registryError} <button type="button" className="registry-retry" onClick={()=>void loadRegistry()}>Yenidən yoxla</button></div>}
        {step === 1 && <div className="game-group-list" aria-label="Oyunlar">{groups.map(item => <button type="button" className={`game-group-card ${groupId === item.id ? 'selected' : ''}`} key={item.id} onClick={() => selectGroup(item)}><span className="game-group-icon">{item.id === 'guess-player' ? '◉' : '⚽'}</span><span><strong>{item.title}</strong><small>{item.description}</small><small>{item.modes.length} rejim mövcuddur</small></span><b aria-hidden="true">→</b></button>)}</div>}
        {step === 2 && <><button className="setup-back" type="button" onClick={() => setStep(1)}>← Oyunlara qayıt</button><div className="game-mode-list">{group?.modes.map(item => { const selected = item.id === (isGuess && props.guessSinglePlayer ? 'GuessPlayerSolo' : props.gameMode); return <button type="button" key={item.id} className={`game-mode-option ${selected ? 'selected' : ''}`} onClick={() => selectMode(item.id)}><span><strong>{item.title}</strong><small>{item.description}</small></span><span className="mode-support">{item.supportsSolo ? 'Tək oyunçu' : 'İki oyunçu'}</span></button>; })}</div></>}
        {step === 3 && <><button className="setup-back" type="button" onClick={() => setStep(2)}>← Rejimlərə qayıt</button><div className="setup-summary"><span>{group?.title}</span><b>{modeDefinition?.title ?? 'Rejim seçilməyib'}</b></div>
          {modeDefinition?.supportsMultiplayer && <Tabs label="Oyun otağı əməliyyatı" value={props.mode} tabs={[{value:'create',label:'Otaq yarat'},{value:'join',label:'Otağa qoşul'}]} onChange={props.onModeChange}/>}
          <form className="lobby-form" onSubmit={props.onSubmit}>
            <InputField id="nickname" name="nickname" label="Oyunçu adı" value={props.displayName} onChange={e=>props.onDisplayNameChange(e.target.value)} placeholder="Məsələn, Elvin" autoComplete="nickname" maxLength={24} required/>
            {!creating ? <InputField id="room-code" name="room-code" label="Otaq kodu" value={props.roomCode} onChange={e=>props.onRoomCodeChange(e.target.value.toUpperCase().replace(/[^A-Z0-9]/g,''))} placeholder="A7K2QW" inputClassName="room-code-field" autoCapitalize="characters" autoComplete="off" spellCheck={false} maxLength={6} required/> : <>
              {props.gameMode === 'Survival' && <div className="mode-intro-note">İki ortaq klub seçilir. Səhv cavaba qədər xal topla.</div>}
                {isGuess && <div className="mode-intro-note">Sistem təsadüfi futbolçu seçir və karyera klublarını ardıcıl açır. Daha tez tapsan, daha çox xal qazanarsan.</div>}
                {isGuess && <SelectField id="reveal-time" name="reveal-time" label="Klubların açılma intervalı" value={props.revealSeconds} onChange={e=>props.onRevealSecondsChange(Number(e.target.value))} options={revealTimeOptions}/>}
              {(props.gameMode === 'Classic' || props.gameMode === 'Random5' || isGuess) && <>
                {!isGuess && <div className="form-row"><SelectField id="points" name="points" label="Qələbə xalı" value={props.pointsToWin} onChange={e=>props.onPointsToWinChange(Number(e.target.value))} options={scoreOptions}/><SelectField id="club-time" name="club-time" label="Klub seçimi vaxtı" value={props.clubSelectionSeconds} onChange={e=>props.onClubSelectionSecondsChange(Number(e.target.value))} options={clubTimeOptions}/></div>}
                {(isGuess || !solo) && <SelectField id="answer-time" name="answer-time" label={isGuess ? 'Raundun maksimum vaxtı' : 'Cavab vaxtı'} value={props.answerSeconds} onChange={e=>props.onAnswerSecondsChange(Number(e.target.value))} options={isGuess ? [30,60,90,120,180,300].map(v=>({value:v,label:`${v} saniyə`})) : answerTimeOptions}/>}
              </>}
              {modeDefinition?.settings.includes('league') && <SelectField id="league-mode" name="league-mode" label="Liqa seçimi" value={props.leagueMode} onChange={e=>props.onLeagueModeChange(e.target.value as Props['leagueMode'])} options={leagueOptions}/>}
              {props.leagueMode === 'Custom' && modeDefinition?.settings.includes('league') && <div className="form-field"><label className="form-label" htmlFor="league-search">Liqa</label><input className="form-control" id="league-search" name="league-search" list="league-options" value={leagueSearch} onChange={e=>{const value=e.target.value;setLeagueSearch(value);const match=props.leagues.find(x=>x.name.toLocaleLowerCase('az')===value.toLocaleLowerCase('az')||x.id.toLocaleLowerCase('az')===value.toLocaleLowerCase('az'));props.onLeagueIdChange(match?.id??'');}} placeholder="Liqa axtar…" autoComplete="off" required/><datalist id="league-options">{props.leagues.map(x=><option key={x.id} value={x.name}>{x.country} · {x.seniorClubCount} əsas klub</option>)}</datalist></div>}
              {props.gameMode === 'Random5' && !randomFiveAvailable && <small className="field-hint">Bu seçimdə 5 əsas klub tapılmaya bilər.</small>}
            </>}
            {props.error && <div className="inline-error" role="alert">{props.error}</div>}
            <Button type="submit" size="lg" loading={props.busy} disabled={!!registryError || !modeDefinition}>{props.busy ? (creating ? 'Hazırlanır…' : 'Qoşulur…') : creating ? (solo ? 'Oyuna başla' : 'Otaq yarat') : 'Oyuna qoşul'}<span aria-hidden="true">↗</span></Button>
          </form>
        </>}
      </Card>
    </div>
  </div>;
}
