import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import type { HubConnection } from '@microsoft/signalr';
import { createGameConnection } from './services/gameHub';
import { getClub, getClubs, getLeagues, searchPlayers } from './services/api';
import AccountView from './components/AccountView';
import FriendsView from './components/FriendsView';
import ProfileView from './components/ProfileView';
import HistoryView from './components/HistoryView';
import HomePage from './pages/HomePage';
import GamePage from './pages/GamePage';
import SoloGamePage from './pages/SoloGamePage';
import RulesPage from './pages/RulesPage';
import Modal from './components/ui/Modal';
import Button from './components/ui/Button';
import { getAuthProviders, getCurrentUser, signOut, type AuthUser } from './services/auth';
import type { AcceptedAnswer, Club, GameEnded, GameInvite, GameRoom, League, PlayerSearchResult, SoloGuessState, SurvivalState } from './types';
import type { LobbyMode } from './types/ui';

type LinkState = 'disconnected' | 'connecting' | 'connected';
type AppPage = 'game' | 'friends' | 'history' | 'account' | 'auth';

const validationMessages: Record<string, string> = {
  ClubsMustBeDifferent: 'İki fərqli klub seçilməlidir.',
  ClubNotFound: 'Klub tapılmadı.',
  PlayerNotFound: 'Futbolçu tapılmadı.',
  PlayerDidNotPlayForBothClubs: 'Bu futbolçu hər iki klubda oynamayıb.',
  PlayerAlreadyUsed: 'Bu futbolçunun adı əvvəl çəkilib.',
  AmbiguousAnswer: 'Bu soyadla bir neçə uyğun futbolçu var. Tam adını yazın.',
};

function readableError(error: unknown) {
  const rawMessage = error instanceof Error ? error.message : '';
  const message = rawMessage.replace(/^.*HubException: /i, '');
  if (/method does not exist|could not be found on the server|failed to invoke/i.test(message))
    return 'Serverin versiyası köhnədir. API-ni dayandırıb FootballTrivia.Api layihəsini yenidən başladın.';
  if (/due to an error on the server/i.test(message))
    return 'Server sorğunu tamamlaya bilmədi. API pəncərəsindəki xətaya baxın və serveri yenidən başladın.';
  if (message.includes('same club in consecutive rounds')) return 'Keçən raundda seçdiyin klubu bu raundda seçə bilməzsən.';
  if (message.includes('Room is full')) return 'Bu otaq doludur və ya oyun başlayıb.';
  if (message.includes('Room was not found')) return 'Otaq kodu tapılmadı. Kodu yoxlayıb yenidən sınayın.';
  if (message.includes('Players must select different clubs')) return 'Rəqibinizdən fərqli klub seçin.';
  if (message.includes('Club was not found')) return 'Klub tapılmadı.';
  if (message.includes('Club selection time expired')) return 'Klub seçimi üçün vaxt bitdi.';
  if (message.includes('Failed to fetch') || message.includes('fetch failed'))
    return 'API-yə qoşulmaq mümkün olmadı. Backend-in işlədiyini yoxlayın.';
  if (/pointsToWin must be 3 or 5/i.test(message)) return 'Qələbə xalı 3 və ya 5 seçilməlidir.';
  if (/clubSelectionSeconds must be/i.test(message)) return 'Klub seçimi vaxtı icazə verilən aralıqda olmalıdır.';
  if (/answerSeconds must be/i.test(message)) return 'Cavab vaxtı icazə verilən aralıqda olmalıdır.';
  if (/revealSeconds must be/i.test(message)) return 'Klub açılma intervalı icazə verilən aralıqda olmalıdır.';
  if (/Both players must join/i.test(message)) return 'Klub seçmək üçün əvvəlcə rəqibin otağa qoşulmasını gözləyin.';
  if (/game is not accepting answers/i.test(message)) return 'Bu raund hazırda cavab qəbul etmir.';
  if (/You have not joined a room/i.test(message)) return 'Otaq bağlantısı tapılmadı. Yenidən qoşulun.';
  return validationMessages[message] ?? (message || 'Xəta baş verdi.');
}

function App() {
  const connectionRef = useRef<HubConnection | null>(null);
  const invitePresenceRef = useRef<HubConnection | null>(null);
  const profileMenuRef = useRef<HTMLDivElement>(null);
  const [mode, setMode] = useState<LobbyMode>('create');
  const [displayName, setDisplayName] = useState('');
  const [roomCodeInput, setRoomCodeInput] = useState('');
  const [pointsToWin, setPointsToWin] = useState(3);
  const [clubSelectionSeconds, setClubSelectionSeconds] = useState(60);
  const [answerSeconds, setAnswerSeconds] = useState(20);
  const [revealSeconds, setRevealSeconds] = useState(10);
  const [gameMode, setGameMode] = useState<'Classic' | 'Random5' | 'Survival' | 'GuessPlayer'>('Classic');
  const [guessSinglePlayer, setGuessSinglePlayer] = useState(false);
  const [soloGame, setSoloGame] = useState<'Survival' | 'GuessPlayer' | null>(null);
  const [survival, setSurvival] = useState<SurvivalState | null>(null);
  const [soloGuess, setSoloGuess] = useState<SoloGuessState | null>(null);
  const [leagueMode, setLeagueMode] = useState<'Global' | 'TopFive' | 'TopClubs' | 'Custom'>('Global');
  const [leagueId, setLeagueId] = useState('');
  const [leagues, setLeagues] = useState<League[]>([]);
  const [room, setRoom] = useState<GameRoom | null>(null);
  const [mySlot, setMySlot] = useState<1 | 2 | null>(null);
  const [linkState, setLinkState] = useState<LinkState>('disconnected');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [clubQuery, setClubQuery] = useState('');
  const [clubs, setClubs] = useState<Club[]>([]);
  const [clubLoading, setClubLoading] = useState(false);
  const [clubDetails, setClubDetails] = useState<Record<number, Club>>({});
  const [playerQuery, setPlayerQuery] = useState('');
  const [playerResults, setPlayerResults] = useState<PlayerSearchResult[]>([]);
  const [playerLoading, setPlayerLoading] = useState(false);
  const [selectedPlayer, setSelectedPlayer] = useState<PlayerSearchResult | null>(null);
  const [answers, setAnswers] = useState<AcceptedAnswer[]>([]);
  const [clockNow, setClockNow] = useState(Date.now());
  const [showConcedeConfirm, setShowConcedeConfirm] = useState(false);
  const [accountUser, setAccountUser] = useState<AuthUser | null>(null);
  const [page, setPage] = useState<AppPage>('game');
  const [authReturnPage, setAuthReturnPage] = useState<'friends' | 'history' | 'account'>('friends');
  const [historyFriendId, setHistoryFriendId] = useState('');
  const [authLoading, setAuthLoading] = useState(true);
  const [googleEnabled, setGoogleEnabled] = useState(false);
  const [authError, setAuthError] = useState('');
  const [profileOpen, setProfileOpen] = useState(false);
  const [showRules, setShowRules] = useState(false);
  const [incomingInvite, setIncomingInvite] = useState<GameInvite | null>(null);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const result = params.get('auth');
    const authErrorCode = params.get('authError');
    if (result === 'success') {
      setPage('friends');
      setAuthReturnPage('friends');
      setNotice('Hesaba uğurla daxil oldunuz.');
    }
    if (authErrorCode) {
      setPage('auth');
      setAuthError(authErrorCode === 'google_unverified'
        ? 'Google hesabının e-poçt ünvanı təsdiqlənməyib.'
        : 'Google girişi tamamlanmadı. Yenidən cəhd edin.');
    }
    if (result || authErrorCode) window.history.replaceState({}, '', window.location.pathname);
    void Promise.all([
      getCurrentUser().then(setAccountUser).catch(() => setAccountUser(null)),
      getAuthProviders().then(result => setGoogleEnabled(result.googleEnabled)).catch(() => setGoogleEnabled(false)),
    ]).finally(() => setAuthLoading(false));
  }, []);

  useEffect(() => { void getLeagues().then(setLeagues).catch(() => setLeagues([])); }, []);

  useEffect(() => {
    if (!accountUser) return;
    let disposed = false;
    let retryTimer = 0;
    let retryCount = 0;
    const presence = createGameConnection(true);
    invitePresenceRef.current = presence;
    presence.on('GameInviteReceived', (invite: GameInvite) => {
      if (!disposed) {
        setIncomingInvite(current => current?.roomCode === invite.roomCode ? current : invite);
        setProfileOpen(false);
      }
    });
    const scheduleReconnect = () => {
      if (disposed || retryTimer) return;
      retryCount++;
      const delay = Math.min(30_000, 1_000 * 2 ** Math.min(retryCount, 5));
      retryTimer = window.setTimeout(() => {
        retryTimer = 0;
        void connectPresence();
      }, delay);
    };
    const connectPresence = async () => {
      if (disposed) return;
      try {
        await presence.start();
        retryCount = 0;
      } catch {
        scheduleReconnect();
      }
    };
    presence.onclose(() => scheduleReconnect());
    void connectPresence();
    return () => {
      disposed = true;
      window.clearTimeout(retryTimer);
      if (invitePresenceRef.current === presence) invitePresenceRef.current = null;
      void presence.stop();
    };
  }, [accountUser?.id]);

  useEffect(() => {
    if (!profileOpen) return;
    const closeOnOutsideClick = (event: PointerEvent) => {
      if (!profileMenuRef.current?.contains(event.target as Node)) setProfileOpen(false);
    };
    document.addEventListener('pointerdown', closeOnOutsideClick);
    return () => document.removeEventListener('pointerdown', closeOnOutsideClick);
  }, [profileOpen]);

  useEffect(() => {
    if (accountUser && !displayName.trim()) setDisplayName(accountUser.displayName);
  }, [accountUser, displayName]);

  const myPlayer = useMemo(() => mySlot === 1 ? room?.player1 : mySlot === 2 ? room?.player2 : null, [mySlot, room]);
  const canAnswer = room?.status === 'Playing';
  const remainingSeconds = room?.deadlineUtc
    ? Math.max(0, Math.ceil((Date.parse(room.deadlineUtc) - clockNow) / 1000))
    : null;

  useEffect(() => () => { void connectionRef.current?.stop(); }, []);

  useEffect(() => {
    if (!room?.deadlineUtc) return;
    setClockNow(Date.now());
    const interval = window.setInterval(() => setClockNow(Date.now()), 250);
    return () => window.clearInterval(interval);
  }, [room?.deadlineUtc]);

  useEffect(() => {
    if (!room) return;
    const ids = [room.player1.clubId, room.player2?.clubId].filter((id): id is number => id !== null && id !== undefined);
    const missing = [...new Set(ids)].filter(id => !clubDetails[id]);
    if (missing.length === 0) return;
    void Promise.all(missing.map(id => getClub(id).catch(() => null))).then(found => {
      setClubDetails(current => {
        const next = { ...current };
        found.forEach(club => { if (club) next[club.id] = club; });
        return next;
      });
    });
  }, [room, clubDetails]);

  useEffect(() => {
    if (room?.status !== 'Waiting' || !room.player2) return;
    let active = true;
    const controller = new AbortController();
    setClubLoading(true);
    const timer = window.setTimeout(() => {
      void getClubs(clubQuery, room.leagueIds ?? [], controller.signal, room.leagueMode === 'TopClubs').then(items => { if (active) setClubs(items); })
        .catch(reason => { if (active && reason?.name !== 'AbortError') setError(readableError(reason)); })
        .finally(() => { if (active) setClubLoading(false); });
    }, clubQuery.trim().length >= 2 ? 180 : 0);
    return () => { active = false; controller.abort(); window.clearTimeout(timer); };
  }, [room?.status, room?.player2, room?.leagueIds?.join(','), clubQuery]);

  useEffect(() => {
    const query = playerQuery.trim();
    if (query.length < 2 || room?.status !== 'Playing' || room.gameMode === 'GuessPlayer') {
      setPlayerResults([]);
      setPlayerLoading(false);
      return;
    }
    let active = true;
    let timedOut = false;
    const controller = new AbortController();
    setPlayerLoading(true);
    const timer = window.setTimeout(() => {
      const timeout = window.setTimeout(() => { timedOut = true; controller.abort(); }, 8_000);
      void searchPlayers(query, controller.signal).then(items => { if (active) setPlayerResults(items); })
        .catch(reason => {
          if (!active) return;
          if (timedOut) {
            setPlayerResults([]);
            setError('Futbolçu axtarışı çox çəkdi. API və PostgreSQL bağlantısını yoxlayıb yenidən yazın.');
          } else if (reason?.name !== 'AbortError') {
            setPlayerResults([]);
            setError(readableError(reason));
          }
        })
        .finally(() => { window.clearTimeout(timeout); if (active) setPlayerLoading(false); });
    }, 180);
    return () => { active = false; controller.abort(); window.clearTimeout(timer); };
  }, [playerQuery, room?.status]);

  function attachEvents(connection: HubConnection) {
    connection.on('RoomUpdated', (snapshot: GameRoom) => setRoom(snapshot));
    connection.on('GameStarted', (snapshot: GameRoom) => {
      setRoom(snapshot);
      setNotice(snapshot.gameMode === 'GuessPlayer'
        ? 'Futbolçunu tap raundu başladı. Klublar açıldıqca cavab verin.'
        : 'Klublar seçildi. İkiniz də eyni anda futbolçu axtarın; ilk düzgün cavab xal qazandırır.');
      setError('');
    });
    connection.on('ClubPairRejected', () => {
      setNotice('Bu klublarda istifadə olunmamış ortaq futbolçu tapılmadı. Başqa klublar seçin.');
    });
    connection.on('ClubSelectionTimedOut', (attemptsRemaining: number) => {
      setNotice(`Klub seçimi vaxtı bitdi. Daha ${attemptsRemaining} cəhd qalır.`);
    });
    connection.on('RoundTimedOut', (roundNumber: number) => {
      setNotice(`${roundNumber}-ci raundun vaxtı bitdi, xal verilmədi.`);
      setSelectedPlayer(null);
      setPlayerQuery('');
      setPlayerResults([]);
    });
    connection.on('GuessRoundTimedOut', (result: { playerName: string; roundNumber: number }) =>
      setNotice(`Vaxt bitdi. Futbolçu ${result.playerName} idi. Növbəti raund başlayır.`));
    connection.on('AnswerAccepted', (answer: AcceptedAnswer) => {
      setAnswers(current => [...current, answer]);
      setNotice(`${answer.submittedBy} ${answer.playerName} cavabı ilə ${answer.pointsGained ?? 1} xal qazandı. Növbəti raund başlayır.`);
      setRoom(current => {
        if (!current) return current;
        const key = answer.playerSlot === 1 ? 'player1' : 'player2';
        const player = current[key];
        return player ? { ...current, [key]: { ...player, score: answer.score } } : current;
      });
      setSelectedPlayer(null);
      setPlayerQuery('');
      setError('');
    });
    connection.on('AnswerRejected', (result: { reason: string }) => {
      setError(validationMessages[result.reason] ?? 'Cavab qəbul edilmədi.');
      setSelectedPlayer(null);
      setPlayerQuery('');
    });
    connection.on('SurvivalUpdated', (snapshot: SurvivalState) => { setSoloGame('Survival'); setSurvival(snapshot); setError(''); });
    connection.on('GuessPlayerUpdated', (snapshot: SoloGuessState) => { setSoloGame('GuessPlayer'); setSoloGuess(snapshot); });
    connection.on('GuessAnswerRejected', () => setError('Səhvdir, yenidən cəhd et. Bir saniyə sonra göndərə bilərsən.'));
    connection.on('GuessSoloRoundWon', (result: { playerName: string; playerPhotoUrl?: string | null; pointsGained: number; totalScore: number }) =>
      setNotice(`${result.playerName} tapıldı: +${result.pointsGained} xal. Ümumi xal: ${result.totalScore}.`));
    connection.on('GuessSoloRoundTimedOut', (result: { playerName: string }) =>
      setNotice(`Vaxt bitdi. Futbolçu ${result.playerName} idi. Növbəti raund başlayır.`));
    connection.on('GuessRoundWon', (result: { playerName: string; pointsGained: number }) =>
      setNotice(`${result.playerName} düzgün cavab verdi və ${result.pointsGained} xal qazandı.`));
    connection.on('GameEnded', (result: GameEnded) => {
      setRoom(result.room);
      setNotice(result.reason === 'OpponentDisconnected'
        ? 'Rəqib oyundan ayrıldı.'
        : result.reason === 'Conceded'
          ? `Oyun təslimiyyətlə bitdi. Qalib: ${result.winnerName}.`
        : result.reason === 'GuessPlayerRoundsCompleted'
          ? result.winner === null ? 'Üç raund tamamlandı. Oyun heç-heçə bitdi.' : `Üç raund tamamlandı. Qalib: ${result.winnerName}.`
        : result.winner === null
          ? 'Heç-heçə! Bu klublar arasında cavab verilə bilən futbolçu qalmadı.'
          : `${result.winnerName} oyunu qazandı!`);
    });
    connection.on('RoomClosed', (reason: string) => {
      setError(reason === 'ClubSelectionTimedOut'
        ? 'Klub seçimi iki dəfə vaxtında tamamlanmadı. Otaq bağlandı.'
        : 'Otaq sahibi oyundan ayrıldı. Yeni otaq yaradın.');
      void connectionRef.current?.stop();
      connectionRef.current = null;
      setRoom(null);
      setMySlot(null);
      setLinkState('disconnected');
    });
    connection.onclose(() => setLinkState('disconnected'));
  }

  async function connectToHub() {
    const connection = createGameConnection();
    attachEvents(connection);
    connectionRef.current = connection;
    setLinkState('connecting');
    await connection.start();
    setLinkState('connected');
    return connection;
  }

  async function handleCreate(event: FormEvent) {
    event.preventDefault();
    if (!displayName.trim()) return setError('Adınızı yazın.');
    setBusy(true); setError(''); setNotice('');
    try {
      const connection = await connectToHub();
      if (gameMode === 'Survival') {
        await connection.invoke<SurvivalState>('StartSurvival', displayName.trim(), leagueMode, leagueId || null);
        setRoom(null); setMySlot(null); setAnswers([]); setPage('game');
        return;
      }
      if (gameMode === 'GuessPlayer' && guessSinglePlayer) {
        await connection.invoke<SoloGuessState>('StartGuessPlayerSolo', displayName.trim(), revealSeconds, answerSeconds, leagueMode, leagueId || null);
        setRoom(null); setMySlot(null); setAnswers([]); setPage('game');
        return;
      }
      const code = await connection.invoke<string>(
        'CreateRoom', displayName.trim(), pointsToWin, clubSelectionSeconds, answerSeconds, gameMode, leagueMode, leagueId || null, revealSeconds);
      setMySlot(1);
      setNotice('Otaq hazırdır. Kodu dostunuzla paylaşın.');
      setRoom(await connection.invoke<GameRoom>('GetRoomState', code));
    } catch (reason) {
      setError(readableError(reason));
      setLinkState('disconnected');
      await connectionRef.current?.stop();
      connectionRef.current = null;
    } finally { setBusy(false); }
  }

  async function handleJoin(event: FormEvent) {
    event.preventDefault();
    if (!displayName.trim()) return setError('Adınızı yazın.');
    if (roomCodeInput.trim().length !== 6) return setError('Otaq kodu 6 simvoldan ibarət olmalıdır.');
    setBusy(true); setError(''); setNotice('');
    try {
      const connection = await connectToHub();
      const snapshot = await connection.invoke<GameRoom>('JoinRoom', roomCodeInput.trim().toUpperCase(), displayName.trim());
      setMySlot(2);
      setRoom(snapshot);
      setNotice(snapshot.gameMode === 'GuessPlayer'
        ? 'Otağa qoşuldunuz. Futbolçunu tap raundu başladı.'
        : 'Otağa qoşuldunuz. İndi hər ikiniz klub seçin.');
    } catch (reason) {
      setError(readableError(reason));
      setLinkState('disconnected');
      await connectionRef.current?.stop();
      connectionRef.current = null;
    } finally { setBusy(false); }
  }

  async function sendPlayInvite(friendId: string) {
    if (!accountUser) throw new Error('Dostuna oyun dəvəti göndərmək üçün hesaba daxil ol.');
    const playerName = (displayName.trim() || accountUser.displayName).slice(0, 24);
    setBusy(true);
    try {
      const connection = await connectToHub();
      const code = await connection.invoke<string>(
        'CreateRoom', playerName, pointsToWin, clubSelectionSeconds, answerSeconds,
        gameMode === 'Survival' ? 'Classic' : gameMode, leagueMode, leagueId || null, revealSeconds);
      await connection.invoke('InviteFriend', friendId, code);
      setMySlot(1);
      setAnswers([]);
      setRoom(await connection.invoke<GameRoom>('GetRoomState', code));
      setPage('game');
      setNotice('Dəvət göndərildi. Dostun tətbiqdə aktivdirsə, ekranında qoşulma bildirişi görəcək.');
    } catch (reason) {
      setLinkState('disconnected');
      await connectionRef.current?.stop();
      connectionRef.current = null;
      throw reason;
    } finally { setBusy(false); }
  }

  async function acceptPlayInvite() {
    if (!incomingInvite) return;
    setBusy(true);
    setError('');
    try {
      const connection = await connectToHub();
      const playerName = (displayName.trim() || accountUser?.displayName || 'Oyunçu').slice(0, 24);
      const snapshot = await connection.invoke<GameRoom>('JoinRoom', incomingInvite.roomCode, playerName);
      setMySlot(2);
      setAnswers([]);
      setRoom(snapshot);
      setPage('game');
      setIncomingInvite(null);
      setNotice(snapshot.gameMode === 'GuessPlayer'
        ? `${snapshot.player1.name} ilə futbolçunu tap oyunu başladı.`
        : `${snapshot.player1.name} ilə oyun başladı. Hər ikiniz klub seçin.`);
    } catch (reason) {
      setError(readableError(reason));
      setIncomingInvite(null);
      await connectionRef.current?.stop();
      connectionRef.current = null;
      setLinkState('disconnected');
    } finally { setBusy(false); }
  }

  async function chooseClub(club: Club) {
    const connection = connectionRef.current;
    if (!connection || !room) return;
    setBusy(true); setError('');
    try {
      const snapshot = await connection.invoke<GameRoom>('SelectClub', club.id);
      setRoom(snapshot);
      setClubDetails(current => ({ ...current, [club.id]: club }));
      const pairWasRejected = !snapshot.player1.clubId && !snapshot.player2?.clubId &&
        Boolean(room.player1.clubId || room.player2?.clubId);
      if (!pairWasRejected) setNotice(snapshot.status === 'Playing'
        ? 'Klublar seçildi. Futbolçunu birinci tapan xal qazanır.'
        : `${club.name} seçildi. Rəqibinizin seçimini gözləyin.`);
    } catch (reason) { setError(readableError(reason)); }
    finally { setBusy(false); }
  }

  async function submitAnswer(event: FormEvent) {
    event.preventDefault();
    if (playerQuery.trim().length < 2 || !connectionRef.current || !canAnswer || !room || room.roundNumber == null) return;
    setBusy(true); setError('');
    try { await connectionRef.current.invoke('SubmitAnswer', selectedPlayer?.name ?? playerQuery.trim(), room.roundNumber); }
    catch (reason) { setError(readableError(reason)); }
    finally { setBusy(false); }
  }

  async function submitSoloAnswer(event: FormEvent) {
    event.preventDefault();
    const answer = String(new FormData(event.currentTarget as HTMLFormElement).get('solo-answer') ?? '').trim();
    if (answer.length < 2 || !connectionRef.current) return;
    setBusy(true); setError('');
    try {
      if (soloGame === 'Survival' && survival)
        await connectionRef.current.invoke('SubmitSurvivalAnswer', answer, survival.roundNumber);
      else if (soloGame === 'GuessPlayer' && soloGuess)
        await connectionRef.current.invoke('SubmitGuessPlayerSoloAnswer', answer, soloGuess.roundNumber);
    } catch (reason) { setError(readableError(reason)); }
    finally { setBusy(false); }
  }

  async function concedeGame() {
    if (!connectionRef.current) return;
    setBusy(true);
    setError('');
    try {
      await connectionRef.current.invoke('Concede');
      setShowConcedeConfirm(false);
    } catch (reason) { setError(readableError(reason)); }
    finally { setBusy(false); }
  }

  async function leaveRoom() {
    await connectionRef.current?.stop();
    connectionRef.current = null;
    setRoom(null); setMySlot(null); setAnswers([]); setNotice(''); setError(''); setSoloGame(null); setSurvival(null); setSoloGuess(null);
    setPlayerQuery('');
    setShowConcedeConfirm(false);
    setLinkState('disconnected'); setClubQuery(''); setPlayerQuery(''); setSelectedPlayer(null);
  }

  async function copyCode() {
    if (!room) return;
    try { await navigator.clipboard.writeText(room.code); setNotice('Otaq kodu köçürüldü.'); }
    catch { setNotice(`Otaq kodu: ${room.code}`); }
  }

  async function handleSignOut() {
    setBusy(true);
    try {
      await signOut();
      setAccountUser(null);
      setPage('game');
      setProfileOpen(false);
      setNotice('Hesabdan çıxış edildi.');
    } catch (reason) {
      setError(readableError(reason));
      setProfileOpen(false);
    } finally {
      setBusy(false);
    }
  }

  const clubName = (id: number | null | undefined) => id ? clubDetails[id]?.name ?? 'Klub yüklənir…' : 'Klub seçilməyib';

  return (
    <div className="app-shell">
      <header className="site-header">
        <div className="header-inner">
          <button className="brand" onClick={() => { if (room) void leaveRoom(); else setPage('game'); setProfileOpen(false); }} aria-label="Əsas səhifə">
            <span className="brand-mark" aria-hidden="true"><b>K</b><i>×</i><b>K</b></span>
            <span className="brand-name">KLUB X KLUB<small>FUTBOL VİKTORİNASI</small></span>
          </button>
          {!room && <>
            <nav className="main-nav" aria-label="Əsas naviqasiya">
              <button className={page === 'game' ? 'active' : ''} aria-current={page === 'game' ? 'page' : undefined} onClick={() => { setPage('game'); setProfileOpen(false); }}>Oyun</button>
              <button className={page === 'friends' || page === 'auth' ? 'active' : ''} aria-current={page === 'friends' ? 'page' : undefined} onClick={() => { setPage(accountUser ? 'friends' : 'auth'); setAuthReturnPage('friends'); setAuthError(''); setProfileOpen(false); }}>Dostlar</button>
              <button className={page === 'history' ? 'active' : ''} aria-current={page === 'history' ? 'page' : undefined} onClick={() => { if (accountUser) setPage('history'); else { setAuthReturnPage('history'); setPage('auth'); } setProfileOpen(false); }}>Tarixçə</button>
              <button onClick={() => { setShowRules(true); setProfileOpen(false); }}>Qaydalar</button>
            </nav>
            <nav className="mobile-tabs" aria-label="Mobil naviqasiya">
              <button className={page === 'game' ? 'active' : ''} onClick={() => setPage('game')}>Oyun</button>
              <button className={page === 'friends' || page === 'auth' ? 'active' : ''} onClick={() => { setPage(accountUser ? 'friends' : 'auth'); setAuthReturnPage('friends'); }}>Dostlar</button>
              <button className={page === 'history' ? 'active' : ''} onClick={() => { if (accountUser) setPage('history'); else { setAuthReturnPage('history'); setPage('auth'); } }}>Tarixçə</button>
              <button onClick={() => setShowRules(true)}>Qaydalar</button>
            </nav>
          </>}
          <div className="topbar-right">
            {room && <span className={`connection-pill ${linkState}`} role="status"><i />{linkState === 'connected' ? 'Canlı bağlantı' : linkState === 'connecting' ? 'Bağlantı qurulur' : 'Bağlantı kəsildi'}</span>}
            <div className="profile-menu-wrap" ref={profileMenuRef}>
              <button className="avatar profile-toggle" aria-label="Profil menyusu" aria-expanded={profileOpen} aria-haspopup="menu" onClick={() => setProfileOpen(value => !value)}>
                {(accountUser?.displayName ?? displayName).trim().charAt(0).toLocaleUpperCase('az') || 'O'}
              </button>
              {profileOpen && <div className="profile-menu" role="menu">
                {accountUser ? <><div className="profile-menu-user"><span className="account-avatar">{accountUser.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><span><strong>{accountUser.displayName}</strong><small>{accountUser.email}</small></span></div><button role="menuitem" onClick={() => { setPage('account'); setProfileOpen(false); }}>Hesabım <span>→</span></button><button className="profile-menu-signout" role="menuitem" disabled={busy} onClick={() => void handleSignOut()}>Çıxış et</button></> : <><p>{authLoading ? 'Hesab yoxlanılır…' : 'Hesab məlumatların və dostların üçün daxil ol.'}</p><button role="menuitem" onClick={() => { setAuthReturnPage('account'); setPage('auth'); setAuthError(''); setProfileOpen(false); }}>Daxil ol / Qeydiyyat <span>→</span></button></>}
              </div>}
            </div>
          </div>
        </div>
      </header>

      {showRules && <RulesPage onClose={() => setShowRules(false)} />}
      {incomingInvite && <Modal titleId="invite-title" onClose={() => setIncomingInvite(null)} className="invite-modal">
        <span className="invite-ball" aria-hidden="true">⚽</span><span className="eyebrow">OYUN DƏVƏTİ</span><h2 id="invite-title">{incomingInvite.fromDisplayName} səni oyuna çağırır</h2><p>Otaq kodu <strong>{incomingInvite.roomCode}</strong>. Bir düymə ilə qoşul və klub seçiminə başla.</p>
        <div className="modal-actions"><Button variant="secondary" disabled={busy} onClick={() => setIncomingInvite(null)}>İndi yox</Button><Button loading={busy} onClick={() => void acceptPlayInvite()}>Qoşul və oyuna başla</Button></div>
      </Modal>}

      <main className="main-wrap">
        {page === 'auth' && !accountUser ? <AccountView googleEnabled={googleEnabled} initialError={authError}
          onSignedIn={user => { setAccountUser(user); setDisplayName(user.displayName); setAuthError(''); setPage(authReturnPage); setNotice('Hesaba uğurla daxil oldunuz.'); }}
          onBack={() => { setPage('game'); setAuthError(''); }} /> : page === 'account' && accountUser ? <ProfileView user={accountUser} onSignOut={() => void handleSignOut()} onBack={() => setPage('game')} /> : page === 'friends' && accountUser ? <FriendsView user={accountUser} onInviteFriend={sendPlayInvite} onViewHistory={friendId => { setHistoryFriendId(friendId); setPage('history'); }} /> : page === 'history' && accountUser ? <HistoryView friendId={historyFriendId || undefined} onClearFriend={() => setHistoryFriendId('')} onViewFriend={setHistoryFriendId} /> : !room && !soloGame ? <HomePage
            mode={mode} onModeChange={value => { setMode(value); setError(''); }}
            displayName={displayName} onDisplayNameChange={setDisplayName}
            roomCode={roomCodeInput} onRoomCodeChange={setRoomCodeInput}
            pointsToWin={pointsToWin} onPointsToWinChange={setPointsToWin}
            clubSelectionSeconds={clubSelectionSeconds} onClubSelectionSecondsChange={setClubSelectionSeconds}
            answerSeconds={answerSeconds} onAnswerSecondsChange={setAnswerSeconds}
            revealSeconds={revealSeconds} onRevealSecondsChange={setRevealSeconds}
            gameMode={gameMode} onGameModeChange={setGameMode}
            leagueMode={leagueMode} onLeagueModeChange={setLeagueMode}
            leagueId={leagueId} onLeagueIdChange={setLeagueId} leagues={leagues}
            busy={busy} error={error} guessSinglePlayer={guessSinglePlayer} onGuessSinglePlayerChange={setGuessSinglePlayer}
            onSubmit={mode === 'create' || gameMode === 'Survival' || (gameMode === 'GuessPlayer' && guessSinglePlayer) ? handleCreate : handleJoin} /> : soloGame ? <SoloGamePage
              mode={soloGame} revealSeconds={revealSeconds} survival={survival} guess={soloGuess} error={error} busy={busy}
              onAnswer={submitSoloAnswer} onClearError={() => setError('')} onLeave={() => void leaveRoom()} /> : <GamePage
              room={room!} mySlot={mySlot} myPlayer={myPlayer} linkState={linkState} remainingSeconds={remainingSeconds}
              clubDetails={clubDetails} clubName={clubName} clubQuery={clubQuery} onClubQueryChange={setClubQuery}
              clubs={clubs} clubLoading={clubLoading} playerQuery={playerQuery}
              onPlayerQueryChange={value => { setPlayerQuery(value); setSelectedPlayer(null); setError(''); }}
              playerResults={playerResults} playerLoading={playerLoading} selectedPlayer={selectedPlayer}
              onSelectPlayer={player => { setSelectedPlayer(player); setPlayerQuery(player.name); setPlayerResults([]); }}
              onClearPlayer={() => { setSelectedPlayer(null); setPlayerQuery(''); }} answers={answers} error={error} notice={notice}
              busy={busy} showConcedeConfirm={showConcedeConfirm} onShowConcedeConfirm={setShowConcedeConfirm}
              onDismissError={() => setError('')} onDismissNotice={() => setNotice('')}
              onSelectClub={club => void chooseClub(club)} onSubmitAnswer={submitAnswer}
              onConcede={() => void concedeGame()} onLeave={() => void leaveRoom()} onCopyCode={() => void copyCode()} />}
        </main>
      <footer className="site-footer page-container"><span>© KLUB X KLUB</span><span>FUTBOLU TANı, QƏLƏBƏNİ QAZAN</span><span>2 OYUNÇU · CANLI OYUN</span></footer>
    </div>
  );
}

export default App;

