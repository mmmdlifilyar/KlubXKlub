import { useState, type FormEvent, type KeyboardEvent } from 'react';
import type { AcceptedAnswer, Club, GameRoom, PlayerSearchResult, GamePlayer } from '../types';
import Button from '../components/ui/Button';
import Card from '../components/ui/Card';
import Badge from '../components/ui/Badge';
import Timer from '../components/ui/Timer';
import { EmptyState, Skeleton, Toast } from '../components/ui/Feedback';
import { InputField } from '../components/ui/FormField';
import Modal from '../components/ui/Modal';
import ScoreBoard from '../components/game/ScoreBoard';
import ClubCard from '../components/game/ClubCard';
import PlayerChip from '../components/game/PlayerChip';
import Avatar from '../components/ui/Avatar';
import EntityImage from '../components/ui/EntityImage';

interface Props {
  room: GameRoom;
  mySlot: 1 | 2 | null;
  myPlayer: GamePlayer | null | undefined;
  linkState: 'disconnected' | 'connecting' | 'connected';
  remainingSeconds: number | null;
  clubDetails: Record<number, Club>;
  clubName: (id: number | null | undefined) => string;
  clubQuery: string;
  onClubQueryChange: (value: string) => void;
  clubs: Club[];
  clubLoading: boolean;
  playerQuery: string;
  onPlayerQueryChange: (value: string) => void;
  playerResults: PlayerSearchResult[];
  playerLoading: boolean;
  selectedPlayer: PlayerSearchResult | null;
  onSelectPlayer: (player: PlayerSearchResult) => void;
  onClearPlayer: () => void;
  answers: AcceptedAnswer[];
  error: string;
  notice: string;
  busy: boolean;
  showConcedeConfirm: boolean;
  onShowConcedeConfirm: (value: boolean) => void;
  onDismissError: () => void;
  onDismissNotice: () => void;
  onSelectClub: (club: Club) => void;
  onSubmitAnswer: (event: FormEvent) => void;
  onConcede: () => void;
  onLeave: () => void;
  onCopyCode: () => void;
}

export default function GamePage(props: Props) {
  const [activeSuggestion, setActiveSuggestion] = useState(0);
  const [suggestionsDismissed, setSuggestionsDismissed] = useState(false);
  const { room } = props;
  const selectedCount = Number(Boolean(room.player1.clubId)) + Number(Boolean(room.player2?.clubId));
  const isWaitingForOpponent = room.status === 'Waiting' && !room.player2;
  const isChoosingClubs = room.status === 'Waiting' && Boolean(room.player2);
  const clubA = room.player1.clubId ? props.clubDetails[room.player1.clubId] : undefined;
  const clubB = room.player2?.clubId ? props.clubDetails[room.player2.clubId] : undefined;

  return (
    <div className="page-container game-page">
      <header className="game-topbar">
        <div className="game-heading">
          <Button variant="ghost" size="sm" onClick={props.onLeave}>← Əsas səhifə</Button>
          <div className="game-title-row"><h1>{room.status === 'Playing' ? 'Oyun meydanı' : room.status === 'Ended' ? 'Oyun tamamlandı' : isChoosingClubs ? 'Klub seçimi' : 'Otaq gözləyir'}</h1><Badge tone={room.status === 'Playing' ? 'success' : room.status === 'Ended' ? 'neutral' : 'info'}>{room.status === 'Playing' ? 'Canlı oyun' : room.status === 'Ended' ? 'Başa çatdı' : 'Hazırlıq'}</Badge></div>
          <p>{room.status === 'Playing' ? room.gameMode === 'GuessPlayer'
            ? `Raund ${room.roundNumber ?? 1}/3 · Açılan klub karyerasından futbolçunu təxmin et.`
            : `Raund ${room.roundNumber ?? 1} · Hər iki klubda oynamış futbolçunu tap.`
            : isChoosingClubs ? 'İkiniz də fərqli klub seçin. Hər seçim eyni anda görünür.' : 'Dostunu otaq kodu ilə dəvət et.'}</p>
        </div>
        <div className="game-topbar-tools">
          {room.player2 && room.status !== 'Ended' && <Button variant="danger" size="sm" onClick={() => props.onShowConcedeConfirm(true)}>Təslim ol</Button>}
          <button className="room-code-card" onClick={props.onCopyCode} aria-label={`Otaq kodunu köçür: ${room.code}`}><small>OTAQ KODU</small><strong>{room.code}</strong><span>Köçür</span></button>
        </div>
      </header>

      {props.notice && <Toast tone={room.status === 'Ended' ? 'success' : 'info'} onClose={props.onDismissNotice}>{props.notice}</Toast>}
      {props.error && <Toast tone="error" onClose={props.onDismissError}>{props.error}</Toast>}
      {room.player2 && room.roundNumber !== null && room.status !== 'Ended' && <ScoreBoard room={room} mySlot={props.mySlot} />}

      {isWaitingForOpponent && <section className="waiting-room-layout">
        <Card className="waiting-room-card" padding="lg">
          <div className="waiting-room-intro"><Badge tone="warning">Dostunu gözləyirik</Badge><h2>Otaq hazırdır</h2><p>{room.gameMode === 'GuessPlayer' ? 'Kodu dostunla paylaş. O qoşulan kimi ilk futbolçunun klub ipucları açılacaq.' : 'Kodu dostunla paylaş. O qoşulan kimi hər ikiniz klub seçəcəksiniz.'}</p></div>
          <button className="room-code-large" onClick={props.onCopyCode} aria-label={`Otaq kodunu köçür: ${room.code}`}><span>Otaq kodu</span><strong>{room.code}</strong><small>Köçürmək üçün kliklə</small></button>
          <div className="player-slots"><PlayerChip player={room.player1} slot={1} selectedClub={room.gameMode === 'GuessPlayer' ? 'Oyunçu hazırdır' : 'Klub seçimi başlayacaq'} isMe={props.mySlot === 1} /><PlayerChip player={null} slot={2} selectedClub="Dostun qoşulan kimi burada görünəcək" isMe={false} /></div>
          <div className="settings-summary"><span><small>{room.gameMode === 'GuessPlayer' ? 'Raund sayı' : 'Hədəf xal'}</small><strong>{room.gameMode === 'GuessPlayer' ? '3 raund' : room.pointsToWin}</strong></span><span><small>{room.gameMode === 'GuessPlayer' ? 'Cavab vaxtı' : 'Klub seçimi'}</small><strong>{room.gameMode === 'GuessPlayer' ? `${room.answerSeconds} san.` : `${room.clubSelectionSeconds} san.`}</strong></span><span><small>Rejim</small><strong>{room.gameMode === 'Random5' ? 'Təsadüfi 5 klub' : room.gameMode === 'GuessPlayer' ? 'Futbolçunu tap' : 'Klassik'}</strong></span><span><small>Liqa</small><strong>{room.leagueName ?? room.leagueMode}</strong></span></div>
        </Card>
        <Card className="waiting-side-card" padding="lg">
          <div className="waiting-indicator"><span /><span /><span /></div><h2>Rəqib gözlənilir</h2><p>{room.gameMode === 'GuessPlayer' ? 'Rəqib qoşulanda futbolçunu tapma raundu dərhal başlayacaq.' : 'Rəqib qoşulandan sonra klub seçimi üçün vaxt başlayır.'}</p>
          <Button variant="secondary" onClick={props.onCopyCode}>Otaq kodunu paylaş <span aria-hidden="true">↗</span></Button>
          <div className="connection-note"><i className={`connection-dot connection-dot--${props.linkState}`} />{props.linkState === 'connected' ? 'Canlı bağlantı aktivdir' : props.linkState === 'connecting' ? 'Bağlantı qurulur' : 'Bağlantı kəsilib'}</div>
        </Card>
      </section>}

      {isChoosingClubs && <section className="round-layout">
        <div className="round-status-row"><div><span className="eyebrow">RAUND {room.roundNumber ?? 1} · SEÇİM</span><h2>İki fərqli klub seçin</h2><p>Hər iki klubda oynamış futbolçunu sonra birinci tapan xal qazanacaq.</p></div><div className="selection-clock">{props.remainingSeconds !== null && <Timer seconds={props.remainingSeconds} urgent={props.remainingSeconds <= 5} />}<span>{selectedCount}/2 klub seçilib</span></div></div>
        <div className="club-pair-grid">
          <ClubCard tone="blue" club={room.player1.clubId ? props.clubDetails[room.player1.clubId] : undefined} selected={Boolean(room.player1.clubId)} caption={props.mySlot === 1 ? 'Sənin seçimin' : room.player1.name} />
          <span className="pair-separator" aria-hidden="true">×</span>
          <ClubCard tone="amber" club={room.player2?.clubId ? props.clubDetails[room.player2.clubId] : undefined} selected={Boolean(room.player2?.clubId)} caption={props.mySlot === 2 ? 'Sənin seçimin' : room.player2?.name ?? 'Rəqib'} />
        </div>
        <Card className="club-selection-panel" padding="md">
          <div className="selection-panel-heading"><div><h3>Klub seç</h3><p>Axtarışa klubun adını daxil et.</p></div><Badge tone="info">Cəhd {room.clubSelectionAttempt}/2</Badge></div>
          {room.gameMode === 'Random5' ? <div className="club-results random-club-options" aria-label="Təsadüfi klub seçimləri">{room.randomClubOptions?.map(club => {
            const otherId = props.mySlot === 1 ? room.player2?.clubId : room.player1.clubId;
            const chosen = props.myPlayer?.clubId === club.id;
            const repeated = props.myPlayer?.lastClubId === club.id && !chosen;
            return <ClubCard key={club.id} tone={props.mySlot === 2 ? 'amber' : 'blue'} club={club} selected={chosen} disabled={props.busy || otherId === club.id || repeated} caption={otherId === club.id ? 'Rəqib seçdi' : repeated ? 'Keçən raundda seçilib' : undefined} onClick={() => props.onSelectClub(club)} />;
          })}</div> : <>
          <div className="search-control"><span className="search-control-icon" aria-hidden="true">⌕</span><input aria-label="Klub axtarışı" value={props.clubQuery} onChange={event => props.onClubQueryChange(event.target.value)} placeholder="Məsələn, Barcelona" /></div>
          {props.clubLoading ? <div className="club-skeletons" aria-label="Klublar yüklənir"><Skeleton /><Skeleton /><Skeleton /></div> : props.clubs.length ? <div className="club-results">{props.clubs.map(club => {
            const otherId = props.mySlot === 1 ? room.player2?.clubId : room.player1.clubId;
            const chosen = props.myPlayer?.clubId === club.id;
            const repeated = props.myPlayer?.lastClubId === club.id && !chosen;
            return <ClubCard key={club.id} tone={props.mySlot === 2 ? 'amber' : 'blue'} club={club} selected={chosen} disabled={props.busy || otherId === club.id || repeated} caption={repeated ? 'Keçən raundda seçilib' : undefined} onClick={() => props.onSelectClub(club)} />;
          })}</div> : <EmptyState title={props.clubQuery.trim().length < 2 ? 'Klub axtarışına başla' : 'Klub tapılmadı'} description={props.clubQuery.trim().length < 2 ? 'Nəticələri görmək üçün ən azı iki hərf yaz.' : 'Başqa klub adı ilə yenidən axtar.'} icon="⌕" />}</>}
          {props.myPlayer?.clubId && <div className="your-selection"><span>Hazırkı seçimin</span><strong>{props.clubName(props.myPlayer.clubId)}</strong><span>İstəsən başqa klub seçə bilərsən.</span></div>}
        </Card>
        {props.answers.length > 0 && <RoundRecap answers={props.answers} />}
      </section>}

      {room.status === 'Playing' && room.gameMode === 'GuessPlayer' && <section className="live-game-layout guess-room-layout">
        <header className="live-game-header">
          <div><span className="eyebrow">TƏSADÜFİ FUTBOLÇU · RAUND {room.roundNumber ?? 1}/3</span><h2>Klublarından futbolçunu tap</h2></div>
          {props.remainingSeconds !== null && <Timer seconds={props.remainingSeconds} label="Raund vaxtı" urgent={props.remainingSeconds <= 5} />}
        </header>
        <div className="guess-room-grid">
          <Card className="answer-stage" padding="lg">
            {room.revealedPlayerName && <PlayerReveal name={room.revealedPlayerName} photoUrl={room.revealedPlayerPhotoUrl} attribution={room.revealedPlayerPhotoAttribution} sourceUrl={room.revealedPlayerPhotoSourceUrl} />}
            <div className="guess-clue-heading"><strong>Sistemin seçdiyi futbolçunun klubları</strong><span>{room.revealedClubs?.length ?? 0} klub · düzgün cavab {Math.max(1, 6 - (room.revealedClubs?.length ?? 0))} xal</span></div>
            <ol className="guess-career-list">{(room.revealedClubs ?? []).map((club,index) => <li key={`${club.id}-${index}`}><span>{index + 1}</span><ClubCard tone={index % 2 ? 'amber' : 'blue'} club={club} selected caption={club.country ?? 'Klub'} /></li>)}</ol>
            <form className="solo-answer-form" onSubmit={props.onSubmitAnswer}>
              <InputField id="player-answer" name="player-answer" label="Futbolçunun adı" value={props.playerQuery} onChange={event => props.onPlayerQueryChange(event.target.value)} placeholder="Cavabını yaz…" autoComplete="off" maxLength={80} disabled={props.busy || (props.myPlayer?.guessCooldownUntilUtc ? Date.parse(props.myPlayer.guessCooldownUntilUtc) > Date.now() : false)} />
              <Button type="submit" size="lg" loading={props.busy} disabled={props.playerQuery.trim().length < 2}>Cavabı göndər</Button>
              <small className="field-hint">Səhv cavab xal azaltmır. Bir saniyə sonra yenidən cəhd edə bilərsən. Klublar hər {room.revealSeconds} saniyədən bir açılır.</small>
            </form>
          </Card>
        </div>
      </section>}

      {room.status === 'Playing' && room.gameMode !== 'GuessPlayer' && <section className="live-game-layout">
        <header className="live-game-header">
          <div><span className="eyebrow">CANLI RAUND</span><h2>Raund {room.roundNumber ?? 1}</h2></div>
          {props.remainingSeconds !== null && <Timer seconds={props.remainingSeconds} urgent={props.remainingSeconds <= 5} />}
        </header>
        <div className="live-game-grid">
          <Card className="answer-stage" padding="lg">
            <div className="answer-stage-heading"><div><Badge tone="info">İkiniz də axtarırsınız</Badge><h3>Bu iki klubda oynamış futbolçu kimdir?</h3></div></div>
            <div className="matchup-clubs"><ClubCard tone="blue" club={clubA} selected={Boolean(clubA)} caption={room.player1.name} /><span className="matchup-vs">×</span><ClubCard tone="amber" club={clubB} selected={Boolean(clubB)} caption={room.player2?.name ?? 'Rəqib'} /></div>
            <form className="answer-form" onSubmit={props.onSubmitAnswer}>
              <InputField id="player-answer" name="player-answer" label="Futbolçu adı" value={props.playerQuery} onChange={event => { setActiveSuggestion(0); setSuggestionsDismissed(false); props.onPlayerQueryChange(event.target.value); }} onKeyDown={(event: KeyboardEvent<HTMLInputElement>) => {
                if (event.key === 'ArrowDown' && props.playerResults.length) { event.preventDefault(); setSuggestionsDismissed(false); setActiveSuggestion(index => Math.min(index + 1, props.playerResults.length - 1)); }
                else if (event.key === 'ArrowUp' && props.playerResults.length) { event.preventDefault(); setActiveSuggestion(index => Math.max(index - 1, 0)); }
                else if (event.key === 'Enter' && !props.selectedPlayer && props.playerResults.length) { event.preventDefault(); props.onSelectPlayer(props.playerResults[activeSuggestion] ?? props.playerResults[0]); }
                else if (event.key === 'Escape') { setSuggestionsDismissed(true); }
              }} placeholder="Məsələn, Lionel Messi" autoComplete="off" maxLength={80} disabled={!props.room || props.busy} aria-autocomplete="list" aria-controls="player-answer-suggestions" aria-expanded={props.playerResults.length > 0 && !props.selectedPlayer && !suggestionsDismissed} />
              {props.playerLoading && <div className="suggestion-skeleton"><Skeleton /><Skeleton /></div>}
              {props.playerResults.length > 0 && !props.selectedPlayer && !suggestionsDismissed && <div className="player-suggestions" id="player-answer-suggestions" role="listbox" aria-label="Futbolçu nəticələri">{props.playerResults.map((player,index) => <button type="button" role="option" aria-selected={index===activeSuggestion} key={player.id} onMouseEnter={()=>setActiveSuggestion(index)} onClick={() => props.onSelectPlayer(player)}><Avatar name={player.name} size="sm"/><span><strong>{highlight(player.name, props.playerQuery)}</strong><small>{player.clubNames?.join(' · ') || player.nationality || 'Futbolçu'}</small></span><b>Seç</b></button>)}</div>}
              {props.playerQuery.trim().length >= 2 && !props.playerLoading && !props.selectedPlayer && props.playerResults.length === 0 && <div className="search-empty">Uyğun futbolçu tapılmadı. Başqa yazılış və ya soyadla axtar.</div>}
              {props.selectedPlayer && <div className="selected-player"><Avatar name={props.selectedPlayer.name} size="sm"/><span><strong>{props.selectedPlayer.name}</strong><small>Cavab kimi seçildi</small></span><Button type="button" variant="ghost" size="sm" onClick={props.onClearPlayer}>Dəyiş</Button></div>}
              <Button type="submit" size="lg" loading={props.busy} disabled={props.playerQuery.trim().length < 2}>Cavabı göndər <span aria-hidden="true">↗</span></Button>
              <p className="answer-help">Düzgün cavabı ilk göndərən raundun xalını qazanır. Futbolçu adı oyunda təkrar istifadə edilə bilməz.</p>
            </form>
          </Card>
          <Card className="round-history" padding="md">
            <details>
              <summary><span><span className="eyebrow">OYUN AXINI</span><strong>Tapılan futbolçular</strong></span><Badge>{String(props.answers.length).padStart(2, '0')}</Badge></summary>
              {props.answers.length ? <ol>{[...props.answers].reverse().map((answer, index) => <li key={`${answer.playerId}-${index}`}><span>{String(props.answers.length - index).padStart(2, '0')}</span><div><strong>{answer.playerName}</strong><small>{answer.submittedBy}</small></div><b>+1</b></li>)}</ol> : <EmptyState title="Hələ cavab yoxdur" description="İlk düzgün cavab burada görünəcək." icon="⚽" />}
            </details>
          </Card>
        </div>
      </section>}

      {room.status === 'Ended' && <section className="final-screen">
        <Card padding="lg" className="final-card">
          <span className="final-trophy" aria-hidden="true">🏆</span><Badge tone={room.winner === null ? 'warning' : 'success'}>{room.winner === null ? 'Heç-heçə' : 'Oyun başa çatdı'}</Badge>
          <h2>{props.notice || (room.winner === null ? 'Oyun heç-heçə bitdi' : `${room.winner === 1 ? room.player1.name : room.player2?.name} qalib gəldi!`)}</h2>
          {room.gameMode === 'GuessPlayer' && room.revealedPlayerName && <PlayerReveal name={room.revealedPlayerName} photoUrl={room.revealedPlayerPhotoUrl} attribution={room.revealedPlayerPhotoAttribution} sourceUrl={room.revealedPlayerPhotoSourceUrl} />}
          <p>{room.gameMode === 'GuessPlayer'
            ? room.winner === props.mySlot ? 'Əla oyun! Qələbə sənin oldu.' : room.winner === null ? 'Üç raunddan sonra xallar bərabər qaldı.' : 'Yaxşı oyun idi. Növbəti dəfə qalib gələ bilərsən.'
            : room.winner === props.mySlot ? 'Əla oyun! Qələbə sənin oldu.' : room.winner === null ? 'Bu klublar arasında istifadə olunmamış ortaq futbolçu qalmadı.' : 'Yaxşı oyun idi. Növbəti dəfə qalib gələ bilərsən.'}</p>
          <ScoreBoard room={room} mySlot={props.mySlot} />
          <RoundRecap answers={props.answers} />
          <div className="final-actions"><Button size="lg" onClick={props.onLeave}>Yeni oyun qur</Button><Button variant="secondary" size="lg" onClick={props.onLeave}>Əsas səhifə</Button></div>
        </Card>
      </section>}

      {props.showConcedeConfirm && <Modal titleId="concede-title" onClose={() => props.onShowConcedeConfirm(false)} className="confirm-modal">
        <span className="eyebrow">OYUNU DAYANDIR</span><h2 id="concede-title">Təslim olmaq istəyirsən?</h2><p>Bu seçim oyunu dərhal bitirəcək və rəqibin qalib elan olunacaq.</p>
        <div className="modal-actions"><Button variant="secondary" onClick={() => props.onShowConcedeConfirm(false)}>Davam et</Button><Button variant="danger" loading={props.busy} onClick={props.onConcede}>Təslim ol</Button></div>
      </Modal>}
    </div>
  );
}

function RoundRecap({ answers }: { answers: AcceptedAnswer[] }) {
  return <section className="round-recap"><header><span className="eyebrow">RAUNDLARIN XÜLASƏSİ</span><strong>{answers.length} cavab</strong></header>{answers.length ? <ol>{[...answers].reverse().map((answer, index) => <li key={`${answer.playerId}-recap-${index}`}><span>+{answer.pointsGained ?? 1}</span><strong>{answer.playerName}</strong><small>{answer.submittedBy}</small></li>)}</ol> : <p>Hələ tamamlanmış raund yoxdur.</p>}</section>;
}

function PlayerReveal({ name, photoUrl, attribution, sourceUrl }: { name: string; photoUrl?: string | null; attribution?: string | null; sourceUrl?: string | null }) {
  return <div className="guess-player-reveal" role="status">
    <EntityImage src={photoUrl} alt={`${name} futbolçusunun şəkli`} name={name} className="guess-player-image" loading="eager" />
    <div><small>FUTBOLÇU AÇILDI</small><strong>{name}</strong>{attribution && <small>{attribution}</small>}{sourceUrl && <a href={sourceUrl} target="_blank" rel="noreferrer">Şəkil mənbəyi və lisenziyası</a>}</div>
  </div>;
}

function highlight(name: string, query: string) {
  const index = name.toLocaleLowerCase('az').indexOf(query.trim().toLocaleLowerCase('az'));
  if (index < 0 || !query.trim()) return name;
  return <>{name.slice(0,index)}<mark>{name.slice(index,index+query.trim().length)}</mark>{name.slice(index+query.trim().length)}</>;
}
