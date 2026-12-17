import { useEffect, useState } from 'react';
import { SettingsView } from './views/SettingsView';
import { WidgetEditorView } from './views/WidgetEditorView';
import { PopupView } from './views/PopupView';
import { LiveToolbarView } from './views/LiveToolbarView';

/** Every Umbra WebUI window loads this one build; the hash says which view it shows. */
function useRoute(): string {
  const [route, setRoute] = useState(() => location.hash.replace(/^#\/?/, ''));
  useEffect(() => {
    const onChange = () => setRoute(location.hash.replace(/^#\/?/, ''));
    window.addEventListener('hashchange', onChange);
    return () => window.removeEventListener('hashchange', onChange);
  }, []);
  return route;
}

export function App() {
  const route = useRoute();
  const [view] = route.split('/');

  switch (view) {
    case 'settings':
      return <SettingsView />;
    case 'widget':
      return <WidgetEditorView />;
    case 'popup':
      return <PopupView />;
    case 'toolbar':
      return <LiveToolbarView />;
    default:
      return <div className="umbra-empty">Unknown view: {route || '(none)'}</div>;
  }
}
