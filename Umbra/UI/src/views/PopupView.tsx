import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type MouseEvent } from 'react';
import { Channels, clickPopupItem, getPopupContext, reportPopupBlank, reportPopupSize, type MenuContent, type MenuEntry, type PopupContent } from '../bridge';
import { GearsetView } from './GearsetView';
import { VolumeView } from './VolumeView';
import { WeatherView } from './WeatherView';
import { CompanionView } from './CompanionView';
import { PopupIcon } from './PopupIcon';
import { useDalamudChannel } from '../lib/dalamud-webview/react';

/**
 * The toolbar popup window (classic: WidgetPopup + MenuPopup). C# pushes the menu as data and places the window;
 * this page draws it and reports the box size. The transparent margin around the box (room for the shadow) is
 * marked as passthrough, so clicks there reach the game and close the popup like a click anywhere else.
 */
export function PopupView() {
  const content = useDalamudChannel<PopupContent>(Channels.popup);
  const boxRef = useRef<HTMLDivElement>(null);
  const seq = content?.seq ?? 0;
  const hasBody = content?.menu != null || content?.gearsets != null || content?.volume != null || content?.weather != null || content?.companion != null;
  const [context, setContext] = useState<{ x: number; y: number; menu: MenuContent } | null>(null);

  // A new popup (or none) closes the context menu.
  useEffect(() => setContext(null), [seq]);

  const openContext = (path: string, e: MouseEvent) => {
    const box = boxRef.current;
    if (!box) return;
    const r = box.getBoundingClientRect();
    const x = e.clientX - r.left;
    const y = e.clientY - r.top;
    void getPopupContext(seq, path).then(menu => setContext(menu && menu.items.length > 0 ? { x, y, menu } : null));
  };

  useLayoutEffect(() => {
    const box = boxRef.current;
    if (!box || !hasBody) return;

    let last = '';
    const report = () => {
      // offsetWidth/Height are layout sizes, unaffected by the opening animation's transform.
      const w = box.offsetWidth;
      const h = box.offsetHeight;
      const key = `${w}x${h}`;
      if (key === last || w === 0 || h === 0) return;
      last = key;
      void reportPopupSize(seq, w, h);
    };

    report();
    const observer = new ResizeObserver(report);
    observer.observe(box);
    return () => observer.disconnect();
  }, [seq, hasBody]);

  // A closed popup: once the empty page has been painted (two frames), let C# hide the window, so the texture it
  // keeps while hidden is blank and the next popup does not flash this one (O-40).
  useEffect(() => {
    if (!content || hasBody) return;
    let id = requestAnimationFrame(() => {
      id = requestAnimationFrame(() => void reportPopupBlank(seq));
    });
    return () => cancelAnimationFrame(id);
  }, [content, hasBody, seq]);

  if (!content || !hasBody) return null;

  const { pad, edge } = content;
  const className = ['umbra-popup-box', `is-${edge}`, content.gearsets && 'is-gearsets', content.weather && 'is-weather', content.companion && 'is-companion', content.rounded && 'is-rounded', content.shadow && 'has-shadow'].filter(Boolean).join(' ');

  return (
    <div className="umbra-popup-root" data-dalamud-passthrough>
      <div
        key={seq}
        ref={boxRef}
        className={className}
        style={{ left: pad.left, top: pad.top }}
        data-dalamud-interactive
      >
        {content.menu && <Menu seq={seq} menu={content.menu} />}
        {content.gearsets && <GearsetView seq={seq} content={content.gearsets} onContext={openContext} />}
        {content.volume && <VolumeView seq={seq} content={content.volume} />}
        {content.weather && <WeatherView content={content.weather} />}
        {content.companion && <CompanionView seq={seq} content={content.companion} />}
        {context && <ContextMenu seq={seq} {...context} onClose={() => setContext(null)} />}
      </div>
    </div>
  );
}

/** Right-click menu inside the popup (classic: ContextMenu, an ImGui popup). Kept inside the box. */
function ContextMenu({ seq, x, y, menu, onClose }: { seq: number; x: number; y: number; menu: MenuContent; onClose: () => void }) {
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState({ x, y });

  useLayoutEffect(() => {
    const el = ref.current;
    const box = el?.parentElement;
    if (!el || !box) return;
    setPos({
      x: Math.max(4, Math.min(x, box.clientWidth - el.offsetWidth - 4)),
      y: Math.max(4, Math.min(y, box.clientHeight - el.offsetHeight - 4)),
    });
  }, [x, y, menu]);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    const onDown = (e: PointerEvent) => !ref.current?.contains(e.target as Node) && onClose();
    window.addEventListener('keydown', onKey);
    window.addEventListener('pointerdown', onDown, true);
    return () => {
      window.removeEventListener('keydown', onKey);
      window.removeEventListener('pointerdown', onDown, true);
    };
  }, [onClose]);

  return (
    <div ref={ref} className="umbra-popup-context" style={{ left: pos.x, top: pos.y }} onContextMenu={e => e.preventDefault()}>
      <Menu seq={seq} menu={menu} onClicked={onClose} />
    </div>
  );
}

function Menu({ seq, menu, onClicked }: { seq: number; menu: MenuContent; onClicked?: () => void }) {
  const style = {
    '--menu-font-size': `${menu.fontSize}px`,
    '--menu-gap': `${2 + menu.spacing}px`,
  } as CSSProperties;

  return (
    <div className={`umbra-menu${menu.desaturate ? ' is-desaturated' : ''}`} style={style}>
      {menu.items.map(item => (
        <Entry key={item.path} seq={seq} item={item} onClicked={onClicked} />
      ))}
    </div>
  );
}

function Entry({ seq, item, onClicked }: { seq: number; item: MenuEntry; onClicked?: () => void }) {
  switch (item.kind) {
    case 'separator':
      return <div className="umbra-menu-separator" />;
    case 'header':
      return <Header label={item.label} />;
    case 'group':
      return (
        <div className="umbra-menu-group">
          {item.label && <Header label={item.label} />}
          <div className="umbra-menu-group-content">
            {item.items?.map(child => <Entry key={child.path} seq={seq} item={child} onClicked={onClicked} />)}
          </div>
        </div>
      );
    default:
      return <Button seq={seq} item={item} onClicked={onClicked} />;
  }
}

function Header({ label }: { label?: string }) {
  return (
    <div className="umbra-menu-header">
      <span className="umbra-menu-header-line" />
      <span className="umbra-menu-header-text">{label}</span>
      <span className="umbra-menu-header-line" />
    </div>
  );
}

function Button({ seq, item, onClicked }: { seq: number; item: MenuEntry; onClicked?: () => void }) {
  const className = ['umbra-menu-button', item.selected && 'is-selected', item.disabled && 'is-disabled'].filter(Boolean).join(' ');

  return (
    <div role="button" aria-disabled={item.disabled} className={className} onClick={item.disabled ? undefined : () => { void clickPopupItem(seq, item.path); onClicked?.(); }}>
      <span className="umbra-menu-icon" style={item.iconColor ? { color: item.iconColor } : undefined}>
        <PopupIcon icon={item.icon} size={22} tint={item.iconColor} />
      </span>
      <span className="umbra-menu-text" style={item.textColor ? { color: item.textColor } : undefined}>
        {item.label}
      </span>
      {item.altText && (
        <span className="umbra-menu-alt" style={item.altTextColor ? { color: item.altTextColor } : undefined}>
          {item.altText}
        </span>
      )}
    </div>
  );
}
