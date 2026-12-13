import type { Club } from '../../types';
import EntityImage from '../ui/EntityImage';

interface Props { club?: Club; tone: 'blue' | 'amber'; selected?: boolean; disabled?: boolean; onClick?: () => void; caption?: string }

export default function ClubCard({ club, tone, selected = false, disabled = false, onClick, caption }: Props) {
  const content = <>
    <span className="club-card-logo">{club ? <EntityImage src={club.logoUrl} alt={`${club.name} loqosu`} name={club.name} className="club-card-logo-image" title={[club.logoAttribution, club.logoSourceUrl].filter(Boolean).join(' · ')} /> : '＋'}</span>
    <span className="club-card-copy"><small>{caption ?? (selected ? 'Seçilmiş klub' : 'Klub seçimi')}</small><strong>{club?.name ?? 'Klub seç'}</strong>{(club?.leagueName || club?.country) && <em>{club.leagueName || club.country}</em>}{club?.logoAttribution && <small className="club-card-attribution" title={club.logoSourceUrl ?? undefined}>{club.logoAttribution}</small>}</span>
    {selected && <span className="club-card-check" aria-label="Seçilib">✓</span>}
  </>;
  return onClick
    ? <button type="button" className={`club-card club-card--${tone} ${selected ? 'is-selected' : ''}`} disabled={disabled} onClick={onClick}>{content}</button>
    : <div className={`club-card club-card--${tone} ${selected ? 'is-selected' : ''}`}>{content}</div>;
}
