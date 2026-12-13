interface Props { name: string; size?: 'sm' | 'md' | 'lg'; tone?: 'neutral' | 'blue' | 'amber'; online?: boolean }

export default function Avatar({ name, size = 'md', tone = 'neutral', online }: Props) {
  return (
    <span className={`avatar avatar--${size} avatar--${tone}`} aria-label={name}>
      {name.trim().charAt(0).toLocaleUpperCase('az') || '?'}
      {online && <i className="avatar-online" aria-label="Onlayn" />}
    </span>
  );
}
