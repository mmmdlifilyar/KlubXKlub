interface Tab<T extends string> { value: T; label: string }

interface Props<T extends string> {
  label: string;
  value: T;
  tabs: readonly Tab<T>[];
  onChange: (value: T) => void;
}

export default function Tabs<T extends string>({ label, value, tabs, onChange }: Props<T>) {
  return (
    <div className="segmented-tabs" role="tablist" aria-label={label}>
      {tabs.map(tab => (
        <button key={tab.value} type="button" role="tab" aria-selected={value === tab.value}
          className={value === tab.value ? 'is-active' : ''} onClick={() => onChange(tab.value)}>
          {tab.label}
        </button>
      ))}
    </div>
  );
}
