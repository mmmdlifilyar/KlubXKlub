interface Props { seconds: number; label?: string; urgent?: boolean }

export default function Timer({ seconds, label = 'Qalan vaxt', urgent = false }: Props) {
  return <div className={`timer ${urgent ? 'timer--urgent' : ''}`} aria-live="polite" aria-atomic="true">
    <span>{label}</span><strong>{seconds}<small>s</small></strong>
  </div>;
}
