import type { GameRoom } from '../../types';
import Avatar from '../ui/Avatar';

interface Props { room: GameRoom; mySlot: 1 | 2 | null }

export default function ScoreBoard({ room, mySlot }: Props) {
  const players = [room.player1, room.player2];
  return <section className="scoreboard" aria-label="Hər iki oyunçunun hesabı" aria-live="polite">
    {players.map((player, index) => {
      const slot = (index + 1) as 1 | 2;
      const name = player?.name ?? `Oyunçu ${slot}`;
      const score = player?.score ?? 0;
      return <article key={slot} className={`score-card score-card--${slot}${mySlot === slot ? ' is-me' : ''}`}>
        <header className="score-card-player">
          <Avatar name={name} size="sm" tone={slot === 1 ? 'blue' : 'amber'} online={player?.connected} />
          <span className="score-card-identity"><small>{mySlot === slot ? 'SƏN' : 'RƏQİB'}</small><strong>{player?.name ?? 'Rəqib gözlənilir'}</strong></span>
        </header>
        <div className="score-card-points"><strong>{score}</strong><span>/ {room.pointsToWin} xal</span></div>
        <progress className="score-card-progress" max={room.pointsToWin} value={Math.min(score, room.pointsToWin)} aria-label={`${name}: ${score} / ${room.pointsToWin} xal`} />
      </article>;
    })}
  </section>;
}
