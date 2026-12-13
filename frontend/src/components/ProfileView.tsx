import type { AuthUser } from '../services/auth';

interface Props { user: AuthUser; onSignOut: () => void; onBack: () => void }

export default function ProfileView({ user, onSignOut, onBack }: Props) {
  return (
    <section className="profile-page">
      <button className="back-link" onClick={onBack}>← Oyuna qayıt</button>
      <section className="profile-card">
        <div className="profile-card-heading"><span className="step-label">ŞƏXSİ HESAB</span><span className="profile-shield" aria-hidden="true">✓</span></div>
        <h1>Hesabım</h1>
        <p className="muted">Hesab məlumatların və giriş vəziyyətin.</p>
        <div className="profile-identity"><span className="account-avatar profile-avatar">{user.displayName.slice(0, 1).toLocaleUpperCase('az')}</span><span><strong>{user.displayName}</strong><small>{user.email}</small></span></div>
        <div className="profile-detail"><span>Giriş üsulu</span><strong>E-poçt hesabı</strong></div>
        <div className="profile-detail"><span>Hesab vəziyyəti</span><strong><i className="profile-status"/> Aktiv</strong></div>
        <div className="profile-actions"><button className="profile-back-button" onClick={onBack}>Oyuna qayıt</button><button className="profile-signout-button" onClick={onSignOut}>Hesabdan çıxış et</button></div>
      </section>
    </section>
  );
}
