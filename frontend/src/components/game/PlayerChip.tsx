import Avatar from '../ui/Avatar';
import Badge from '../ui/Badge';
import type { GamePlayer } from '../../types';

interface Props { player: GamePlayer | null; slot: 1 | 2; selectedClub: string; isMe: boolean; compact?: boolean }

export default function PlayerChip({ player, slot, selectedClub, isMe, compact = false }: Props) {
  return <div className={`player-chip ${slot === 1 ? 'player-chip--blue' : 'player-chip--amber'} ${compact ? 'player-chip--compact' : ''}`}>
    <div className="player-chip-main"><Avatar name={player?.name ?? `Oyunçu ${slot}`} size={compact ? 'sm' : 'md'} tone={slot === 1 ? 'blue' : 'amber'} online={player?.connected} />
      <span className="player-chip-info"><small>{isMe ? 'Sən' : `Oyunçu ${slot}`}</small><strong>{player?.name ?? 'Rəqib gözlənilir'}</strong><em>{selectedClub}</em></span></div>
    <div className="player-chip-score"><strong>{player?.score ?? 0}</strong><span>xal</span></div>
    {player && <Badge tone={player.connected ? 'success' : 'neutral'}>{player.connected ? 'Onlayn' : 'Ayrılıb'}</Badge>}
  </div>;
}
