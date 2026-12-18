import { data, view } from './boot';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from '../App';
import { installTheme, installWebTheme } from '../lib/theme';
import { Gallery } from './Gallery';
import '../styles/umbra.css';
import './overview.css';

/**
 * The WebUI overview (overview.html, written next to the user's theme.css): without ?view= it is a gallery of
 * frames; each frame loads this page again with ?view=toolbar|popup|settings and renders the real view from the
 * exported data. The user's theme.css is linked by the page, so editing it and refreshing previews the theme.
 */
const root = createRoot(document.getElementById('root')!);

if (!view || !data) {
  document.documentElement.classList.add('ov-gallery-page');
  root.render(
    <StrictMode>
      <Gallery />
    </StrictMode>,
  );
} else {
  installTheme();
  // The picked WebUI theme goes before theme.css, which the page links at the end of <body>.
  installWebTheme();
  document.documentElement.classList.add('ov-frame', `ov-frame-${view}`);

  root.render(
    <StrictMode>
      <App />
    </StrictMode>,
  );
}
