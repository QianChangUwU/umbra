import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { installDirectWheel } from './lib/directWheel';
import { installDevDriver } from './lib/devDriver';
import './styles/umbra.css';

installDirectWheel();
installDevDriver();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
