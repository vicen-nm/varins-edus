import { useEffect } from 'react';
import { NavLink } from 'react-router';
import { useAuth } from '../auth/useAuth';
import { navItemsFor } from '../nav/navRules';

// Fixed tab bar for phones. The CSS only shows it on narrow screens.
export function BottomNav() {
  const { user } = useAuth();
  const items = user ? navItemsFor(user) : [];
  const visible = items.length > 0;

  // Lets the CSS lift the banners and the read-aloud button above the bar.
  useEffect(() => {
    if (!visible) {
      return;
    }

    document.body.classList.add('has-nav');

    return () => document.body.classList.remove('has-nav');
  }, [visible]);

  if (!visible) {
    return null;
  }

  return (
    <nav className="bottom-nav no-print" aria-label="Navegación principal">
      {items.map((item) => (
        <NavLink
          key={item.to}
          to={item.to}
          end={item.to === '/'}
          className={({ isActive }) => (isActive ? 'bottom-nav__link is-active' : 'bottom-nav__link')}
        >
          {item.label}
        </NavLink>
      ))}
    </nav>
  );
}