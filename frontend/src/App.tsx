import { useEffect, useState } from 'react';
import PerformanceReport from './components/PerformanceReport';
import Dashboard from './components/Dashboard';
import CheckLog from './components/CheckLog';
import OrderDetails from './components/OrderDetails';
import ComboConfigLT from './components/ComboConfigLT';
import ComboConfigLT12 from './components/ComboConfigLT12';
import SubstitutionGroupConfig from './components/SubstitutionGroupConfig';
import CheckLtRealCustomer from './components/CheckLtRealCustomer';
import './App.css';

const ADMIN_PASSWORD = 'anhsonlong@';
const AUTH_STORAGE_KEY = 'pancake_admin_unlocked';

const NAV_ITEMS = [
  { path: '/dashboard', label: 'Dashboard', icon: '📈' },
  { path: '/', label: 'Báo Cáo', icon: '📊' },
  { path: '/checklog', label: 'Check Log', icon: '🛡️' },
  { path: '/order-details', label: 'Đơn Hàng', icon: '🛒' },
  { path: '/combo', label: 'Cấu Hình LT', icon: '⚙️' },
  { path: '/combo1_2', label: 'Cấu Hình LT 1/2', icon: '⚙️' },
  { path: '/product-substitutions', label: 'Thuốc Thay Thế', icon: '💊' },
  { path: '/checkltreal', label: 'CHECK LT REAL CUSTOMER', icon: '✅' }
];

function App() {
  const [currentPath, setCurrentPath] = useState(window.location.pathname);
  const [passwordInput, setPasswordInput] = useState('');
  const [passwordError, setPasswordError] = useState('');
  const [isUnlocked, setIsUnlocked] = useState(
    () => window.sessionStorage.getItem(AUTH_STORAGE_KEY) === '1'
  );

  const isProtectedPath = currentPath !== '/checkltreal';
  const isCheckLtRealPage = currentPath === '/checkltreal';
  const currentNavPath = currentPath === '' ? '/' : currentPath;

  useEffect(() => {
    // Mặc định mở trang CHECK LT REAL CUSTOMER khi vào root "/"
    if (window.location.pathname === '/' || window.location.pathname === '') {
      window.history.replaceState({}, '', '/checkltreal');
      setCurrentPath('/checkltreal');
    }

    const handleLocationChange = () => {
      setCurrentPath(window.location.pathname);
    };

    // Listen for popstate (back/forward buttons)
    window.addEventListener('popstate', handleLocationChange);
    
    // Custom event for programmatic navigation
    window.addEventListener('pushstate', handleLocationChange);
    window.addEventListener('replacestate', handleLocationChange);

    return () => {
      window.removeEventListener('popstate', handleLocationChange);
      window.removeEventListener('pushstate', handleLocationChange);
      window.removeEventListener('replacestate', handleLocationChange);
    };
  }, []);

  const navigate = (path: string) => {
    window.history.pushState({}, '', path);
    setCurrentPath(path);
    window.dispatchEvent(new Event('pushstate'));
  };

  const unlockProtectedPages = () => {
    if (passwordInput === ADMIN_PASSWORD) {
      setIsUnlocked(true);
      window.sessionStorage.setItem(AUTH_STORAGE_KEY, '1');
      setPasswordError('');
      return;
    }
    setPasswordError('Mật khẩu không đúng.');
  };

  const renderContent = () => {
    if (currentPath === '/dashboard') {
      return <Dashboard />;
    }
    if (currentPath === '/checklog') {
      return <CheckLog />;
    }
    if (currentPath === '/order-details') {
      return <OrderDetails />;
    }
    if (currentPath === '/combo') {
      return <ComboConfigLT />;
    }
    if (currentPath === '/combo1_2') {
      return <ComboConfigLT12 />;
    }
    if (currentPath === '/product-substitutions') {
      return <SubstitutionGroupConfig />;
    }
    if (currentPath === '/checkltreal') {
      return <CheckLtRealCustomer />;
    }
    return <PerformanceReport />;
  };

  return (
    <div className="app-shell">
      {!isCheckLtRealPage && (
        <>
          <header className="app-topbar">
            <div className="app-brand-wrap">
              <div className="app-brand">Pancake Sync</div>
              <div className="app-top-link">Báo Cáo Hiệu Suất</div>
            </div>
            <div className="app-top-actions">
              <button className="icon-btn" type="button" title="Thông báo">🔔</button>
              <button className="icon-btn" type="button" title="Cài đặt">⚙️</button>
              <div className="app-avatar">PS</div>
            </div>
          </header>

          <aside className="app-sidebar">
            <div className="app-sidebar-head">
              <h2>Pancake Sync</h2>
              <p>Enterprise Intelligence</p>
            </div>

            <nav className="app-nav-list">
              {NAV_ITEMS.map((item) => {
                const isActive =
                  (item.path === '/' && (currentNavPath === '/' || currentNavPath === '')) ||
                  currentNavPath === item.path;
                return (
                  <button
                    key={item.path}
                    onClick={() => navigate(item.path)}
                    className={`app-nav-item ${isActive ? 'active' : ''}`}
                    type="button"
                  >
                    <span>{item.icon}</span>
                    <span>{item.label}</span>
                  </button>
                );
              })}
            </nav>
          </aside>
        </>
      )}

      <main className={`app-main ${isCheckLtRealPage ? 'checkltreal-full' : ''}`}>
        {isCheckLtRealPage && (
          <div style={{ marginBottom: '10px' }}>
            <button
              type="button"
              className="refresh-btn"
              onClick={() => navigate('/')}
            >
              ← Quay lại báo cáo
            </button>
          </div>
        )}

        {isProtectedPath && !isUnlocked ? (
          <div className="auth-card">
            <h2>Trang này được bảo vệ</h2>
            <p>
              Chỉ vào tự do trang <strong>/checkltreal</strong>. Các mục khác cần mật khẩu.
            </p>
            <input
              type="password"
              value={passwordInput}
              onChange={(e) => {
                setPasswordInput(e.target.value);
                if (passwordError) setPasswordError('');
              }}
              onKeyDown={(e) => {
                if (e.key === 'Enter') unlockProtectedPages();
              }}
              placeholder="Nhập mật khẩu..."
              className="auth-input"
            />
            {passwordError && <div className="auth-error">❌ {passwordError}</div>}
            <div className="auth-actions">
              <button type="button" className="refresh-btn" onClick={unlockProtectedPages}>
                Mở khóa
              </button>
              <button
                type="button"
                className="refresh-btn"
                onClick={() => navigate('/checkltreal')}
              >
                Quay về CHECK LT REAL
              </button>
            </div>
          </div>
        ) : (
          <div className="app-content-card">{renderContent()}</div>
        )}
      </main>
    </div>
  );
}

export default App;

