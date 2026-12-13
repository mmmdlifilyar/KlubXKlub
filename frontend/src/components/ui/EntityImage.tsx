import { useState } from 'react';
import { apiBaseUrl } from '../../services/api';

interface Props { src?: string | null; alt: string; name: string; className: string; loading?: 'eager' | 'lazy'; title?: string }

export default function EntityImage({ src, alt, name, className, loading = 'lazy', title }: Props) {
  const [failed, setFailed] = useState(false);
  const imageUrl = src?.startsWith('/') ? `${apiBaseUrl}${src}` : src;
  if (!imageUrl || failed) return <span className={`${className} entity-image-fallback`} aria-hidden="true">
    {name.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toLocaleUpperCase('az') || '⚽'}
  </span>;
  return <img className={className} src={imageUrl} alt={alt} title={title} loading={loading} decoding="async" onError={() => setFailed(true)} />;
}
