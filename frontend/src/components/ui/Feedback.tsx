import type { ReactNode } from 'react';

export function Toast({ children, tone = 'info', onClose }: { children: ReactNode; tone?: 'info' | 'success' | 'error'; onClose?: () => void }) {
  return <div className={`toast toast--${tone}`} role={tone === 'error' ? 'alert' : 'status'} aria-live="polite"><span>{children}</span>{onClose && <button type="button" aria-label="Bildirişi bağla" onClick={onClose}>×</button>}</div>;
}

export function EmptyState({ title, description, icon = '•', action }: { title: string; description?: string; icon?: string; action?: ReactNode }) {
  return <div className="empty-state"><span className="empty-state-icon" aria-hidden="true">{icon}</span><strong>{title}</strong>{description && <p>{description}</p>}{action}</div>;
}

export function Skeleton({ className = '' }: { className?: string }) {
  return <span className={`skeleton ${className}`.trim()} aria-hidden="true" />;
}

export function ProgressBar({ value, max, label }: { value: number; max: number; label: string }) {
  return <progress className="progress-native" aria-label={label} max={max} value={Math.min(max, Math.max(0, value))} />;
}

export function Tooltip({ label, children }: { label: string; children: ReactNode }) {
  return <span className="tooltip" title={label} aria-label={label}>{children}</span>;
}
