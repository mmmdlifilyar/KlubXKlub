import { useEffect, useState } from 'react';
import Card from './ui/Card';
import Button from './ui/Button';
import { EmptyState, Skeleton } from './ui/Feedback';
import Modal from './ui/Modal';
import { getHistory, getMatchDetail, type HistoryPage, type MatchDetail } from '../services/history';
import { getLeagues } from '../services/api';
import type { League } from '../types';
import './HistoryView.css';

export default function HistoryView({ friendId, onClearFriend, onViewFriend }: { friendId?: string; onClearFriend: () => void; onViewFriend: (id: string) => void }) {
  const [data, setData] = useState<HistoryPage | null>(null);
  const [matchItems, setMatchItems] = useState<HistoryPage['items']>([]);
  const [detail, setDetail] = useState<MatchDetail | null>(null);
  const [page, setPage] = useState(1);
  const [reloadKey, setReloadKey] = useState(0);
  const [mode, setMode] = useState('');
  const [leagueId, setLeagueId] = useState('');
  const [leagues, setLeagues] = useState<League[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  useEffect(() => {
    void getLeagues().then(setLeagues).catch(() => setLeagues([]));
  }, []);
  useEffect(() => {
    let active = true;
    setLoading(true);
    void getHistory(page, { friendUserId: friendId, mode, leagueId }).then(value => { if (active) { setData(value); setMatchItems(current => page === 1 ? value.items : [...current, ...value.items]); } })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'Tarixçə yüklənmədi.'); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [page, friendId, mode, leagueId, reloadKey]);
  const stats = data?.stats;
  return <section className="history-page page-container">
    <header className="history-heading"><div><span className="step-label">OYUNLARIN QEYDİ</span><h1>Tarixçə</h1><p>Matçlarına bax, nəticələri müqayisə et və irəliləyişini izlə.</p></div>{friendId && <Button variant="secondary" onClick={()=>{setPage(1);setMatchItems([]);onClearFriend()}}>Bütün oyunlar</Button>}</header>
    {error && <div className="inline-error" role="alert">{error}<button onClick={() => setReloadKey(x => x + 1)}>Yenidən yoxla</button></div>}
    <div className="history-stats">{loading ? Array.from({length:7},(_,i)=><Skeleton key={i}/>) : <>
      <Stat label="Oyun" value={stats?.totalGames ?? 0}/><Stat label="Qələbə" value={stats?.wins ?? 0}/><Stat label="Məğlubiyyət" value={stats?.losses ?? 0}/><Stat label="Heç-heçə" value={stats?.draws ?? 0}/><Stat label="Qələbə faizi" value={`${stats?.winRate ?? 0}%`}/><Stat label="Cari seriya" value={stats?.currentStreak ?? 0}/><Stat label="Ən yaxşı seriya" value={stats?.bestStreak ?? 0}/>
    </>}</div>
    {!friendId && <Card className="history-headtohead" padding="md"><header><div><span className="step-label">DOSTLAR ARASINDA</span><h2>Üz-üzə nəticələr</h2></div></header>{loading ? <Skeleton/> : data?.headToHead.length ? <div className="history-h2h-list">{data.headToHead.map(row=><button key={row.friendUserId} onClick={() => {setPage(1);setMatchItems([]);onViewFriend(row.friendUserId)}}><span><strong>{row.friendName}</strong><small>{row.games} oyun</small></span><b>{row.wins} <i>–</i> {row.losses}</b><span className="history-dots">{row.lastFiveResults.map((result,i)=><i key={i} className={result > 0 ? 'win' : result < 0 ? 'loss' : 'draw'} />)}</span></button>)}</div> : <EmptyState title="Hələ üz-üzə oyun yoxdur" description="Dostunu oyuna dəvət et. Birlikdəki nəticələr burada görünəcək." icon="⚽"/>}</Card>}
    <Card className="history-matches" padding="md"><header><div><span className="step-label">MATÇLAR</span><h2>{friendId ? 'Dostla oyunlar' : 'Son oyunlar'}</h2></div><span>{data?.totalCount ?? 0} matç</span></header>
      <div className="history-filters"><label>Dost<select value={friendId ?? ''} onChange={event=>{setPage(1);setMatchItems([]);onViewFriend(event.target.value)}}><option value="">Hamısı</option>{data?.headToHead.map(item=><option key={item.friendUserId} value={item.friendUserId}>{item.friendName}</option>)}</select></label><label>Rejim<select value={mode} onChange={event=>{setPage(1);setMatchItems([]);setMode(event.target.value)}}><option value="">Hamısı</option><option value="Classic">Klub cütü</option><option value="Random5">Təsadüfi 5 klub</option><option value="Survival">Sağ qalma</option><option value="GuessPlayer">Futbolçunu tap</option></select></label><label>Liqa<select value={leagueId} onChange={event=>{setPage(1);setMatchItems([]);setLeagueId(event.target.value)}}><option value="">Hamısı</option>{leagues.map(item=><option key={item.id} value={item.id}>{item.name}</option>)}</select></label></div>
      {loading && page === 1 ? <div className="history-loading"><Skeleton/><Skeleton/><Skeleton/></div> : matchItems.length ? <><div className="history-match-list">{matchItems.map(item=><button key={item.id} onClick={()=>void getMatchDetail(item.id).then(setDetail).catch(()=>setError('Matçın xülasəsi yüklənmədi.'))}><span className={`history-result result-${item.result}`}>{item.result > 0 ? 'Q' : item.result < 0 ? 'M' : 'H'}</span><span className="history-match-main"><strong>{item.opponentName}</strong><small>{new Date(item.createdAt).toLocaleDateString('az-AZ',{day:'2-digit',month:'short'})}, {new Date(item.createdAt).toLocaleTimeString('az-AZ',{hour:'2-digit',minute:'2-digit'})} · {modeTitle(item.mode)}</small></span><b>{item.myScore} – {item.opponentScore}</b><span aria-hidden="true">›</span></button>)}</div>{loading ? <p className="history-loading-more">Yüklənir…</p> : matchItems.length < (data?.totalCount ?? 0) && <Button className="history-more" variant="secondary" onClick={()=>setPage(x=>x+1)}>Daha çox</Button>}</> : <EmptyState title="Oyun tarixçəsi boşdur" description="Dostunla oyunu bitirdikdən sonra nəticən burada görünəcək." icon="⚽"/>}</Card>
    {detail && <Modal titleId="history-detail-title" onClose={()=>setDetail(null)} className="history-detail"><button className="history-detail-close" onClick={()=>setDetail(null)} aria-label="Bağla">×</button><span className="step-label">MATÇ XÜLASƏSİ</span><h2 id="history-detail-title">{detail.player1Name} {detail.player1Score} – {detail.player2Score} {detail.player2Name}</h2><p>{new Date(detail.createdAt).toLocaleString('az-AZ')} · {modeTitle(detail.mode)}</p><ol>{detail.rounds.map((round,index)=><li key={`${round.roundNumber}-${index}`}><strong>Raund {round.roundNumber}</strong><span className="history-round-clubs">{round.club1Name ?? 'Klub'} × {round.club2Name ?? 'Klub'}</span><span>{round.correctPlayerName ? `${round.correctPlayerName} · ${round.answeredBy} · ${round.timeTakenSeconds} san.` : 'Vaxt bitdi · xal verilmədi'}</span></li>)}</ol><Button onClick={()=>setDetail(null)}>Bağla</Button></Modal>}
  </section>;
}

function modeTitle(mode: string) { return ({ Classic: 'Klub cütü', Random5: 'Təsadüfi 5', Survival: 'Sağ qalma', GuessPlayer: 'Futbolçunu tap' } as Record<string,string>)[mode] ?? mode; }
function Stat({label,value}:{label:string;value:string|number}) { return <Card padding="sm" className="history-stat"><small>{label}</small><strong>{value}</strong></Card>; }
