import type { HTMLAttributes, ReactNode } from 'react';

interface Props extends HTMLAttributes<HTMLSpanElement> {
  tone?: 'neutral' | 'success' | 'warning' | 'danger' | 'info';
  children: ReactNode;
}

export default function Badge({ tone = 'neutral', className = '', children, ...props }: Props) {
  return <span {...props} className={`badge badge--${tone} ${className}`.trim()}>{children}</span>;
}
