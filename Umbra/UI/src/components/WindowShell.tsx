import type { ReactNode } from 'react';
import { closeWindow } from '../bridge';

interface Props {
  title: string;
  icon?: string;
  footer?: ReactNode;
  children: ReactNode;
}

/** Window chrome drawn by the page itself, so themes can restyle all of it. */
export function WindowShell({ title, icon, footer, children }: Props) {
  return (
    <div className="umbra-window" data-dalamud-interactive>
      <header className="umbra-window-header" data-dalamud-drag>
        {icon && <img className="umbra-window-icon" src={icon} alt="" />}
        <span className="umbra-window-title">{title}</span>
        <button className="umbra-window-close" data-dalamud-no-drag onClick={() => void closeWindow()} aria-label="close">
          ✕
        </button>
      </header>
      <div className="umbra-window-body">{children}</div>
      {footer && <footer className="umbra-window-footer">{footer}</footer>}
      <div className="umbra-window-resize" data-dalamud-resize="se" />
    </div>
  );
}
