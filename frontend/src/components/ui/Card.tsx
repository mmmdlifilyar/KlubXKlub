import type { HTMLAttributes, ReactNode } from 'react';

interface Props extends HTMLAttributes<HTMLElement> {
  as?: 'section' | 'article' | 'div';
  children: ReactNode;
  padding?: 'sm' | 'md' | 'lg';
}

export default function Card({ as: Tag = 'section', children, padding = 'md', className = '', ...props }: Props) {
  return <Tag {...props} className={`surface-card surface-card--${padding} ${className}`.trim()}>{children}</Tag>;
}
