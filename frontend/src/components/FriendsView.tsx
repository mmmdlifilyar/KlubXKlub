import { useEffect, useState } from 'react';
import {
  acceptFriendRequest, cancelFriendRequest, getFriendOverview, rejectFriendRequest,
  removeFriend, searchUsers, sendFriendRequest, type FriendOverview, type FriendUser,
} from '../services/friends';
import type { AuthUser } from '../services/auth';
import { getHistory, type HeadToHead } from '../services/history';

interface Props { user: AuthUser; onInviteFriend: (friendId: string) => Promise<void>; onViewHistory: (friendId: string) => void }
type FriendsTab = 'friends' | 'requests';

export default function FriendsView({ user, onInviteFriend, onViewHistory }: Props) {
  const [tab, setTab] = useState<FriendsTab>('friends');
  const [overview, setOverview] = useState<FriendOverview | null>(null);
  const [search, setSearch] = useState('');
  const [results, setResults] = useState<FriendUser[]>([]);
  const [loading, setLoading] = useState(true);
  const [searchLoading, setSearchLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [headToHead, setHeadToHead] = useState<HeadToHead[]>([]);

  useEffect(() => {
    let active = true;
    setLoading(true);
    void Promise.allSettled([getFriendOverview(), getHistory(1)]).then(([friendsResult, historyResult]) => {
      if (!active) return;
      if (friendsResult.status === 'fulfilled') setOverview(friendsResult.value);
      else setError(readable(friendsResult.reason));
      if (historyResult.status === 'fulfilled') setHeadToHead(historyResult.value.headToHead);
    }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [user.id]);

  useEffect(() => {
    const query = search.trim();
    if (query.length < 2) { setResults([]); setSearchLoading(false); return; }
    let active = true;
    setSearchLoading(true);
    const timer = window.setTimeout(() => {
      void searchUsers(query).then(items => { if (active) setResults(items); })
        .catch(reason => { if (active) setError(readable(reason)); })
        .finally(() => { if (active) setSearchLoading(false); });
    }, 250);
    return () => { active = false; window.clearTimeout(timer); };
  }, [search]);

  function readable(reason: unknown) { return reason instanceof Error ? reason.message : 'Sorğu zamanı xəta baş verdi.'; }

  async function refresh() {
    const [friends, history] = await Promise.allSettled([getFriendOverview(), getHistory(1)]);
    if (friends.status === 'fulfilled') { setOverview(friends.value); setError(''); }
    else setError(readable(friends.reason));
    if (history.status === 'fulfilled') setHeadToHead(history.value.headToHead);
  }

  async function perform(action: () => Promise<unknown>, message: string) {
    setBusy(true);
    setError('');
    setNotice('');
    try { await action(); await refresh(); setNotice(message); }
    catch (reason) { setError(readable(reason)); }
    finally { setBusy(false); }
  }

  const requestCount = (overview?.incoming.length ?? 0) + (overview?.outgoing.length ?? 0);

  return (
    <section className="friends-page">
      <header className="friends-hero">
        <div><span className="step-label">OYUN CƏMİYYƏTİ</span><h1>Dostlarınla oyna.</h1><p>Dostlarını tap, dəvət göndər və oyunu birlikdə başladın.</p></div>
        <div className="friends-stat"><span>DOSTLAR</span><strong>{overview?.friends.length ?? '—'}</strong><small>oyun yoldaşı</small></div>
      </header>
      {error && <div className="inline-error" role="alert">{error}<button onClick={() => void refresh()}>Yenidən yoxla</button></div>}
      {notice && <div className="account-success" role="status">{notice}<button aria-label="Bildirişi bağla" onClick={() => setNotice('')}>×</button></div>}

      <div className="friends-workspace">
        <aside className="friend-finder">
          <span className="step-label">İCMA AXTARIŞI</span><h2>Yeni dost tap</h2>
          <label className="account-search"><span aria-hidden="true">⌕</span><input aria-label="Ad və ya e-poçtla dost axtar" value={search} onChange={event => setSearch(event.target.value)} placeholder="Ad və ya e-poçt yaz…" /></label>
          <p className="finder-hint">Axtarışda görünən oyunçuya sorğu göndər.</p>
          {search.trim().length < 2 ? <div className="finder-empty"><span aria-hidden="true">⌕</span><p>Axtarış üçün ən azı 2 hərf yaz.</p></div> : searchLoading ? <div className="finder-empty" role="status">Axtarılır…</div> : results.length ? <div className="friend-list">{results.map(item => <div className="friend-row" key={item.id}><span className="account-avatar small">{item.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><strong>{item.displayName}</strong><button className="small-primary" disabled={busy} onClick={() => void perform(() => sendFriendRequest(item.id), 'Dostluq sorğusu göndərildi.')}>Sorğu göndər</button></div>)}</div> : <div className="finder-empty"><span aria-hidden="true">⌕</span><p>Uyğun istifadəçi tapılmadı.</p></div>}
          <div className="finder-footnote"><span aria-hidden="true">✦</span> Dostuna dəvət birbaşa oyun otağı yaradır.</div>
        </aside>

        <section className="friends-content" aria-label="Dostlar və sorğular">
          <div className="friends-tabs" role="tablist" aria-label="Dostluq bölmələri">
            <button role="tab" aria-selected={tab === 'friends'} className={tab === 'friends' ? 'active' : ''} onClick={() => setTab('friends')}>Dostlar <b>{overview?.friends.length ?? 0}</b></button>
            <button role="tab" aria-selected={tab === 'requests'} className={tab === 'requests' ? 'active' : ''} onClick={() => setTab('requests')}>Sorğular <b>{requestCount}</b></button>
          </div>
          {tab === 'friends' ? <section className="friends-panel" role="tabpanel" aria-label="Dostlar siyahısı">
            <header><div><span className="step-label">OYUN YOLDAŞLARI</span><h2>Dostlar siyahısı</h2></div><span className="friends-count">{overview?.friends.length ?? 0}</span></header>
            {loading ? <div className="friends-loading" role="status"><i/><i/><i/> Dostlar yüklənir…</div> : overview?.friends.length ? <div className="friends-list">{overview.friends.map(friend => { const score = headToHead.find(item => item.friendUserId === friend.id); return <article className="friend-item" key={friend.id}><span className="account-avatar">{friend.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><span className="friend-identity"><strong>{friend.displayName}</strong><small>{score ? `Sən ${score.wins} – ${score.losses} dost · ${score.games} oyun` : 'Hələ birlikdə oyun yoxdur'}</small></span><button className="small-primary invite-friend-button" disabled={busy} onClick={() => void perform(() => onInviteFriend(friend.id), 'Oyun otağı yaradıldı və dəvət dostuna göndərildi.')}>Dəvət et <span aria-hidden="true">↗</span></button><button className="text-history" onClick={() => onViewHistory(friend.id)}>Tarixçə</button><button className="text-danger" aria-label={`${friend.displayName} dostluqdan çıxar`} disabled={busy} onClick={() => void perform(() => removeFriend(friend.id), 'Dost siyahıdan çıxarıldı.')}>Çıxar</button></article>; })}</div> : <div className="friends-empty"><span aria-hidden="true">♧</span><h3>İlk oyun yoldaşını əlavə et</h3><p>Soldakı axtarışdan dostunu tapıb sorğu göndər. Dostluq qəbul ediləndə burada görünəcək.</p></div>}
          </section> : <section className="friends-panel" role="tabpanel" aria-label="Dostluq sorğuları">
            <header><div><span className="step-label">SORĞULARIN İDARƏSİ</span><h2>Dostluq sorğuları</h2></div><span className="friends-count">{requestCount}</span></header>
            {loading ? <div className="friends-loading" role="status"><i/><i/><i/> Sorğular yüklənir…</div> : <div className="request-groups">
              <section><h3>Gələn sorğular <b>{overview?.incoming.length ?? 0}</b></h3>{overview?.incoming.length ? <div className="friend-list">{overview.incoming.map(request => <div className="friend-row" key={request.id}><span className="account-avatar small">{request.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><strong>{request.displayName}</strong><button className="small-primary" disabled={busy} onClick={() => void perform(() => acceptFriendRequest(request.id), 'Dostluq qəbul edildi.')}>Qəbul et</button><button className="text-danger" disabled={busy} onClick={() => void perform(() => rejectFriendRequest(request.id), 'Sorğu rədd edildi.')}>Rədd et</button></div>)}</div> : <p className="request-empty">Yeni gələn sorğu yoxdur.</p>}</section>
              <section><h3>Göndərilən sorğular <b>{overview?.outgoing.length ?? 0}</b></h3>{overview?.outgoing.length ? <div className="friend-list">{overview.outgoing.map(request => <div className="friend-row" key={request.id}><span className="account-avatar small">{request.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><strong>{request.displayName}</strong><button className="text-danger" disabled={busy} onClick={() => void perform(() => cancelFriendRequest(request.id), 'Sorğu ləğv edildi.')}>Ləğv et</button></div>)}</div> : <p className="request-empty">Gözləyən göndərilmiş sorğu yoxdur.</p>}</section>
            </div>}
          </section>}
        </section>
      </div>
    </section>
  );
}
