import { useEffect, useState, type FormEvent } from 'react';
import { getAuthProviders, register, signIn, startGoogleSignIn, type AuthUser } from '../services/auth';

interface Props {
  googleEnabled: boolean;
  initialError?: string;
  onSignedIn: (user: AuthUser) => void;
  onBack: () => void;
}

export default function AccountView({ googleEnabled, initialError, onSignedIn, onBack }: Props) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [displayName, setDisplayName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(initialError ?? '');
  const [googleReady, setGoogleReady] = useState(googleEnabled);

  useEffect(() => setGoogleReady(googleEnabled), [googleEnabled]);

  function readable(reason: unknown) {
    return reason instanceof Error ? reason.message : 'Sorğu zamanı xəta baş verdi.';
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError('');
    try {
      const result = mode === 'login'
        ? await signIn(email, password)
        : await register(displayName, email, password);
      onSignedIn(result);
    } catch (reason) { setError(readable(reason)); }
    finally { setBusy(false); }
  }

  async function beginGoogleSignIn() {
    setBusy(true);
    setError('');
    try {
      const providers = await getAuthProviders();
      setGoogleReady(providers.googleEnabled);
      if (!providers.googleEnabled) {
        setError('Google girişi API-də aktiv görünmür. API-ni Google məlumatları olan PowerShell pəncərəsindən yenidən başladın.');
        return;
      }
      startGoogleSignIn();
    } catch (reason) {
      setError(readable(reason));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="account-page">
      <aside className="account-intro">
        <button className="back-link" onClick={onBack}>← Əsas səhifə</button>
        <span className="step-label">KLUB X KLUB HESABI</span>
        <h1>Dostlarla rəqabətə qoşul.</h1>
        <p>Daxil ol, dostlarını tap və bir düymə ilə canlı oyuna dəvət et.</p>
        <div className="account-benefit"><span>01</span><div><strong>Dost siyahısı</strong><small>Oyuna tanıdığın insanlarla başla.</small></div></div>
        <div className="account-benefit"><span>02</span><div><strong>Sürətli dəvət</strong><small>Otaq kodu paylaşmadan dostunu çağır.</small></div></div>
      </aside>
      <section className="account-card" aria-labelledby="account-title">
        <span className="step-label">HESABIN</span>
        <h2 id="account-title">{mode === 'login' ? 'Yenidən xoş gəldin' : 'Hesab yarat'}</h2>
        <p className="muted">Dostlarınla oynamaq üçün hesabına daxil ol.</p>
        <div className="mode-tabs" role="tablist" aria-label="Hesab əməliyyatı">
          <button type="button" role="tab" aria-selected={mode === 'login'} className={mode === 'login' ? 'active' : ''} onClick={() => { setMode('login'); setError(''); }}>Daxil ol</button>
          <button type="button" role="tab" aria-selected={mode === 'register'} className={mode === 'register' ? 'active' : ''} onClick={() => { setMode('register'); setError(''); }}>Qeydiyyat</button>
        </div>
        <form className="account-form" onSubmit={event => void submit(event)}>
          {mode === 'register' && <label>Ad soyad<input required minLength={2} maxLength={80} autoComplete="name" value={displayName} onChange={event => setDisplayName(event.target.value)} placeholder="Adınız" /></label>}
          <label>E-poçt<input required type="email" autoComplete="email" value={email} onChange={event => setEmail(event.target.value)} placeholder="ad@example.com" /></label>
          <label>Şifrə<input required type="password" minLength={8} autoComplete={mode === 'login' ? 'current-password' : 'new-password'} value={password} onChange={event => setPassword(event.target.value)} placeholder="Ən azı 8 simvol" /></label>
          {mode === 'register' && <small className="form-hint">Şifrədə böyük və kiçik hərf, rəqəm və ən azı bir xüsusi simvol olmalıdır.</small>}
          {error && <div className="inline-error" role="alert">{error}</div>}
          <button className="primary-button" disabled={busy} type="submit">{busy ? 'Gözləyin…' : mode === 'login' ? 'Daxil ol' : 'Hesab yarat'} <span>↗</span></button>
        </form>
        <div className="auth-divider"><span>və ya</span></div>
        <button className="google-button" disabled={busy} onClick={() => void beginGoogleSignIn()}><span className="google-g">G</span> Google ilə davam et</button>
        {!googleReady && <p className="form-hint">Google girişi serverdə OAuth məlumatları qurulandan sonra aktiv olacaq.</p>}
        <p className="account-security">Təhlükəsiz giriş · Şifrələr Identity tərəfindən qorunur</p>
      </section>
    </section>
  );
}
