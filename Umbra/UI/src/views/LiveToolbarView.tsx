import { memo, useEffect, useLayoutEffect, useMemo, useRef, useState, type CSSProperties, type MouseEvent } from 'react';
import {
  Channels,
  Resources,
  reportToolbarRects,
  sendToolbarInput,
  type LiveAuxBar,
  type LiveBar,
  type LiveFont,
  type LiveInput,
  type LiveNode,
  type LiveRun,
  type LiveToolbar,
  type LiveWidget,
  type ToolbarCssState,
} from '../bridge';
import { useDalamudChannel } from '../lib/dalamud-webview/react';
import '../styles/live-toolbar.css';

/**
 * The live toolbar (P4; classic: Toolbar + the widgets' Una nodes). One transparent window over the work area.
 * C# sends each widget as its Una node tree; this page draws it with CSS that ports the Una stylesheets (and
 * user CSS can restyle by the same class names), forwards inputs to the nodes, and reports where widgets ended
 * up so popups can anchor to them. Everything but the bar is passthrough.
 */
/**
 * Every push is a whole new snapshot, though usually one widget changed (a clock tick, the DTR ping). Widgets
 * whose JSON is unchanged keep their previous object, so the memoized widget components skip them and Chromium
 * only lays out and paints what changed (O-38).
 */
function useStableWidgets(live: LiveToolbar | null | undefined): LiveToolbar | null | undefined {
  const prev = useRef(new Map<string, { json: string; widget: LiveWidget }>());
  return useMemo(() => {
    if (!live) return live;
    const next = new Map<string, { json: string; widget: LiveWidget }>();
    const stable = (list: LiveWidget[]) =>
      list.map(w => {
        const json = JSON.stringify(w);
        const old = prev.current.get(w.id);
        const widget = old && old.json === json ? old.widget : w;
        next.set(w.id, { json, widget });
        return widget;
      });
    const result: LiveToolbar = {
      ...live,
      main: live.main && { ...live.main, left: stable(live.main.left), center: stable(live.main.center), right: stable(live.main.right) },
      aux: live.aux?.map(bar => ({ ...bar, widgets: stable(bar.widgets) })),
    };
    prev.current = next;
    return result;
  }, [live]);
}

export function LiveToolbarView() {
  const live = useStableWidgets(useDalamudChannel<LiveToolbar>(Channels.liveToolbar));
  const userCss = useDalamudChannel<ToolbarCssState>(Channels.toolbarCss);
  const rootRef = useRef<HTMLDivElement>(null);
  const [tip, setTip] = useState<Tip | null>(null);

  // Report the bars' and widgets' rectangles after every change (popup anchoring, auto-hide). Auto-hide moves a
  // bar with the CSS `translate` property only, so subtracting it gives where the bar rests when shown, also
  // mid-animation.
  const lastRects = useRef('');
  useLayoutEffect(() => {
    const root = rootRef.current;
    if (!root || !live) return;
    const zoom = live.scale || 1;

    const report = () => {
      const r = (el: Element, shift?: [number, number]) => {
        const b = el.getBoundingClientRect();
        const [dx, dy] = shift ?? [0, 0];
        return [Math.round(b.left - dx), Math.round(b.top - dy), Math.round(b.width), Math.round(b.height)];
      };
      const bars: Record<string, number[]> = {};
      const widgets: Record<string, number[]> = {};
      root.querySelectorAll<HTMLElement>('[data-bar-id]').forEach(bar => {
        const shift = hideShift(bar, zoom);
        bars[bar.dataset.barId!] = r(bar, shift);
        bar.querySelectorAll<HTMLElement>('[data-widget-id]').forEach(el => (widgets[el.dataset.widgetId!] = r(el, shift)));
      });
      const key = JSON.stringify([bars, widgets]);
      if (key === lastRects.current) return;
      lastRects.current = key;
      void reportToolbarRects(bars, widgets);
    };

    report();
    const observer = new ResizeObserver(report);
    root.querySelectorAll('[data-bar-id], [data-widget-id]').forEach(el => observer.observe(el));
    return () => observer.disconnect();
  }, [live]);

  if (!live) return null;

  return (
    <div ref={rootRef} className="umbra-live-root" data-dalamud-passthrough style={{ zoom: live.scale || 1 }}>
      <FontFaces fonts={live.fonts} />
      {/* After the built-in styles (imported into <head>), so equal selectors win. */}
      {userCss?.css && <style data-umbra-user-css>{userCss.css}</style>}
      {live.main && <MainBar bar={live.main} scale={live.scale || 1} setTip={setTip} />}
      {live.aux?.map(bar => <AuxBar key={bar.id} bar={bar} scale={live.scale || 1} setTip={setTip} />)}
      {tip && <Tooltip tip={tip} />}
    </div>
  );
}

/** The bar's current auto-hide offset (its CSS `translate`), in screen pixels. */
function hideShift(el: Element, zoom: number): [number, number] {
  const t = getComputedStyle(el).translate;
  if (!t || t === 'none') return [0, 0];
  const [x = '0', y = '0'] = t.split(' ');
  return [(parseFloat(x) || 0) * zoom, (parseFloat(y) || 0) * zoom];
}

/**
 * Umbra's font choices as CSS: --una-font-<id> for each slot (Una font ids), loading font files from ufont/<id>.
 * The text in a slot follows the user's font setting, as in Una. The same data is applied globally by
 * lib/fonts.ts (main.tsx); the toolbar uses its own copy tied to the snapshot so the root styles stay local.
 */
function FontFaces({ fonts }: { fonts?: LiveFont[] | null }) {
  if (!fonts?.length) return null;

  const faces = fonts
    .filter(f => f.file)
    .map(f => `@font-face { font-family: "UmbraUna${f.id}"; src: url("${Resources.umbraFont(f.id, f.version)}"); font-display: block; }`)
    .join('\n');
  const vars = fonts
    .map(
      f =>
        `--una-font-${f.id}: ${f.file ? `"UmbraUna${f.id}", ` : ''}"${f.family.replace(/"/g, '')}", "Microsoft YaHei UI", sans-serif;` +
        ` --una-fso-${f.id}: ${f.sizeOffset || 0}px;`,
    )
    .join(' ');

  return <style>{`${faces}\n.umbra-live-root { ${vars} }`}</style>;
}

interface Tip {
  text: string;
  x: number;
  y: number;
}

type SetTip = (tip: Tip | null) => void;

// Offsets and margins are screen pixels in Umbra's settings; the page is zoomed by Una's scale, so divide.

function MainBar({ bar, scale, setTip }: { bar: LiveBar; scale: number; setTip: SetTip }) {
  const top = bar.classes.split(' ').includes('top');
  const style = {
    '--bar-height': `${bar.height}px`,
    '--bar-spacing': `${bar.spacing}px`,
    '--bar-opacity': bar.opacity,
    [top ? 'top' : 'bottom']: bar.yOffset / scale,
    paddingLeft: bar.marginLeft / scale,
    paddingRight: bar.marginRight / scale,
  } as CSSProperties;

  return (
    <div
      id="Toolbar"
      data-bar-id="main"
      className={`toolbar ${bar.classes}${bar.hidden ? ' is-hidden' : ''}`}
      style={style}
      data-dalamud-interactive={bar.hidden ? undefined : true}
    >
      <div className="bg" />
      <Section id="Left" className="section left" widgets={bar.left} setTip={setTip} />
      <Section id="Center" className="section center" widgets={bar.center} setTip={setTip} />
      <Section id="Right" className="section right" widgets={bar.right} setTip={setTip} />
    </div>
  );
}

/** An aux bar (classic: AuxBarNode, udt/umbra/auxbar.xml), placed like RenderAuxBarNodes does. */
function AuxBar({ bar, scale, setTip }: { bar: LiveAuxBar; scale: number; setTip: SetTip }) {
  const x = bar.x / scale;
  const y = bar.y / scale;
  let tx = '0';
  let ty = '0';
  const style: CSSProperties & Record<string, string | number> = {
    '--bar-height': `${bar.height}px`,
    '--bar-spacing': `${bar.spacing}px`,
  };

  if (bar.xAlign === 'Left') style.left = x;
  else if (bar.xAlign === 'Right') style.right = x;
  else {
    style.left = `calc(50% + ${x}px)`;
    tx = '-50%';
  }

  if (bar.yAlign === 'Top') style.top = y;
  else if (bar.yAlign === 'Bottom') style.bottom = y;
  else {
    style.top = `calc(50% + ${y}px)`;
    ty = '-50%';
  }

  style.transform = `translate(${tx}, ${ty})`;
  if (bar.width > 0) style.width = bar.width;

  const align = `${bar.xAlign}-aligned ${bar.yAlign === 'Center' ? 'middle' : bar.yAlign}-aligned`.toLowerCase();

  return (
    <div
      id="AuxBar"
      data-bar-id={bar.id}
      className={`aux-bar ${bar.classes} ${align}${bar.hidden ? ' is-hidden' : ''}`}
      style={style}
      data-dalamud-interactive={bar.hidden ? undefined : true}
    >
      <div className="bg" />
      <Section id={bar.id} className="section center aux-section" widgets={bar.widgets} setTip={setTip} />
    </div>
  );
}

function Section({ id, className, widgets, setTip }: { id: string; className: string; widgets: LiveWidget[]; setTip: SetTip }) {
  return (
    <div id={id} className={className}>
      {widgets.map(w => (
        <Widget key={w.id} widget={w} setTip={setTip} />
      ))}
    </div>
  );
}

/** One widget; skipped while its snapshot object is unchanged (useStableWidgets). */
const Widget = memo(function Widget({ widget, setTip }: { widget: LiveWidget; setTip: SetTip }) {
  return <UnaNode node={widget.root} widget={widget} path={[]} setTip={setTip} />;
});

/** Hover time before Una raises OnDelayedMouseEnter (switching popups while one is open). */
const DELAYED_ENTER_MS = 150;
/** Hover time before a tooltip shows. */
const TIP_MS = 400;

function UnaNode({ node, widget, path, setTip }: { node: LiveNode; widget: LiveWidget; path: number[]; setTip: SetTip }) {
  const timers = useRef<number[]>([]);
  useEffect(() => () => timers.current.forEach(clearTimeout), []);

  const isRoot = path.length === 0;
  const className = ['una', node.c, node.f != null && `una-f${node.f}`, node.d && 'is-disabled', node.i && 'is-interactive']
    .filter(Boolean)
    .join(' ');

  const style: CSSProperties & Record<string, string | number | undefined> = {};
  if (node.fs) style.fontSize = node.fs;
  if (node.w) style.minWidth = node.w;
  if (node.h) style.height = node.h;
  if (node.mw) style['--max-width'] = `${node.mw}px`;
  if (node.col) style['--text'] = node.col;
  if (node.out) style['--outline'] = node.out;
  if (node.bg) style.backgroundColor = node.bg;
  if (node.op != null) style.opacity = node.op;
  if (node.gap != null) style.gap = node.gap;
  if (node.pad) style.padding = node.pad.map(p => `${p}px`).join(' ');
  if (node.tx && (node.tx[0] || node.tx[1])) {
    style['--tx'] = `${node.tx[0]}px`;
    style['--ty'] = `${node.tx[1]}px`;
  }
  if (node.iy) style['--iy'] = `${node.iy}px`;

  const send = (kind: LiveInput) => void sendToolbarInput(widget.id, path, kind);
  const clearTimers = () => {
    timers.current.forEach(clearTimeout);
    timers.current = [];
  };

  // Una raises events on every hovered interactive node; the page sends them for the innermost one only.
  const handlers = node.i
    ? {
        onMouseDown: (e: MouseEvent) => {
          e.stopPropagation();
          if (e.button === 0) send('OnMouseDown');
        },
        onMouseUp: (e: MouseEvent) => {
          e.stopPropagation();
          if (e.button === 0) send('OnMouseUp');
        },
        onClick: (e: MouseEvent) => {
          e.stopPropagation();
          send('OnClick');
        },
        onAuxClick: (e: MouseEvent) => {
          e.stopPropagation();
          if (e.button === 1) send('OnMiddleClick');
        },
        onContextMenu: (e: MouseEvent) => {
          e.preventDefault();
          e.stopPropagation();
          send('OnRightClick');
        },
      }
    : {};

  const hover = {
    onMouseEnter: (e: MouseEvent) => {
      clearTimers();
      if (node.i) {
        send('OnMouseEnter');
        timers.current.push(window.setTimeout(() => send('OnDelayedMouseEnter'), DELAYED_ENTER_MS));
      }
      if (node.tip) {
        const { clientX: x, clientY: y } = e;
        timers.current.push(window.setTimeout(() => setTip({ text: node.tip!, x, y }), TIP_MS));
      }
    },
    onMouseLeave: () => {
      clearTimers();
      if (node.i) send('OnMouseLeave');
      if (node.tip) setTip(null);
    },
  };

  return (
    <div
      className={className}
      style={style}
      data-widget-id={isRoot ? widget.id : undefined}
      data-widget={isRoot ? widget.type : undefined}
      data-clickable={node.i || undefined}
      {...handlers}
      {...(node.i || node.tip ? hover : {})}
    >
      {node.pv != null && <Progress node={node} />}
      <NodeImage node={node} />
      {node.t && <Text runs={node.t} />}
      {node.n?.map(child => (
        <UnaNode key={child.ix} node={child} widget={widget} path={[...path, child.ix]} setTip={setTip} />
      ))}
    </div>
  );
}

function NodeImage({ node }: { node: LiveNode }) {
  const src = node.ic ? Resources.icon(node.ic) : node.bmp ? Resources.bitmapIcon(node.bmp) : node.uld ? Resources.uld(node.uld) : null;
  if (!src) return null;
  return <img className="una-image" src={src} alt="" draggable={false} />;
}

function Progress({ node }: { node: LiveNode }) {
  return (
    <div className={`una-progress${node.rtl ? ' is-rtl' : ''}`}>
      <div className="una-progress-bar" style={{ width: `${(node.pv ?? 0) * 100}%`, backgroundColor: node.bg }} />
    </div>
  );
}

function Text({ runs }: { runs: LiveRun[] }) {
  return (
    <span className="una-text">
      {runs.map((run, i) => {
        const style: CSSProperties & Record<string, string> = {};
        if (run.col) style['--text'] = run.col;
        if (run.out) style['--outline'] = run.out;

        switch (run.k) {
          case 'g':
            return <img key={i} className="una-glyph" src={Resources.glyph(run.s!.codePointAt(0)!)} alt="" draggable={false} />;
          case 'b':
            return <img key={i} className="una-glyph" src={Resources.bitmapIcon(run.b!)} alt="" draggable={false} />;
          case 'fa':
            return (
              <span key={i} className="una-fa" style={style}>
                {run.s}
              </span>
            );
          default:
            return (
              <span key={i} style={style}>
                {run.s}
              </span>
            );
        }
      })}
    </span>
  );
}

function Tooltip({ tip }: { tip: Tip }) {
  // Below the cursor in the top half of the screen, above it in the bottom half; Una draws tooltips near the
  // cursor too. Placed after measuring: near the right edge it goes left of the cursor instead of being squeezed
  // into a one-character column (fixed elements shrink to the room left of them).
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<{ left: number; top: number } | null>(null);
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    // The root is zoomed by Una's scale: mouse coordinates are screen pixels, the tooltip's are zoomed ones.
    const zoom = parseFloat(getComputedStyle(el.parentElement!).zoom || '1') || 1;
    const vw = window.innerWidth / zoom;
    const vh = window.innerHeight / zoom;
    const { offsetWidth: w, offsetHeight: h } = el;
    const x = tip.x / zoom;
    const y = tip.y / zoom;
    let left = x + 12;
    if (left + w > vw - 4) left = Math.max(4, x - 12 - w);
    const top = y < vh / 2 ? Math.min(y + 20, vh - h - 4) : Math.max(4, y - 12 - h);
    setPos({ left, top });
  }, [tip]);

  const style: CSSProperties = pos ? { left: pos.left, top: pos.top } : { left: 0, top: 0, visibility: 'hidden' };
  return (
    <div ref={ref} className="una-tooltip" style={style}>
      {tip.text}
    </div>
  );
}
