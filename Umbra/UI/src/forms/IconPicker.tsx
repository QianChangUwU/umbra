import { useEffect, useLayoutEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Resources } from '../bridge';

export type IconKind = 'gameIcon' | 'faIcon' | 'glyph' | 'bitmapIcon';

interface PickerIcon {
  value: number;
  name: string;
  terms?: string;
}

interface GameIconCategory {
  id: string;
  label: string;
  ranges: [number, number][];
}

// Dalamud's FontAwesome font, served by Umbra (fa/font.otf), so icons match what ImGui draws.
// The browser only downloads it once something uses the family.
const faFace = document.createElement('style');
faFace.textContent = `@font-face { font-family: "UmbraFA"; src: url("${Resources.faFont()}") format("opentype"); font-display: block; }`;
document.head.appendChild(faFace);

const jsonCache = new Map<string, Promise<unknown>>();

function useData<T>(name: string): T | undefined {
  const [data, setData] = useState<T>();
  useEffect(() => {
    let live = true;
    if (!jsonCache.has(name)) {
      jsonCache.set(
        name,
        fetch(Resources.data(name)).then(r => (r.ok ? r.json() : Promise.reject(new Error(`${name}: ${r.status}`)))),
      );
    }
    jsonCache.get(name)!.then(
      d => live && setData(d as T),
      () => jsonCache.delete(name),
    );
    return () => {
      live = false;
    };
  }, [name]);
  return data;
}

/** The small preview shown in a field and in the grid. */
export function IconPreview({ kind, value, size = 28 }: { kind: IconKind; value: number; size?: number }) {
  const [missing, setMissing] = useState(false);
  useEffect(() => setMissing(false), [kind, value]);

  if (kind === 'faIcon') {
    return value ? (
      <span className="umbra-fa" style={{ fontSize: size * 0.7, width: size, height: size }}>
        {String.fromCodePoint(value)}
      </span>
    ) : (
      <span className="umbra-icon-none" style={{ width: size, height: size }} />
    );
  }

  const src = !value ? undefined : kind === 'gameIcon' ? Resources.icon(value) : kind === 'glyph' ? Resources.glyph(value) : Resources.bitmapIcon(value);
  if (!src || missing) return <span className="umbra-icon-none" style={{ width: size, height: size }} />;
  return (
    <img
      className="umbra-icon-img"
      src={src}
      alt=""
      draggable={false}
      style={{ width: size, height: size }}
      onError={() => setMissing(true)}
    />
  );
}

/** A button showing the current icon; opens the picker. */
export function IconField({ kind, value, onChange }: { kind: IconKind; value: number; onChange: (v: number) => void }) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <button type="button" className="umbra-icon-field" onClick={() => setOpen(true)}>
        <IconPreview kind={kind} value={value} />
        <span className="umbra-muted">{kind === 'gameIcon' ? value : ''}</span>
      </button>
      {open && (
        <IconPickerDialog
          kind={kind}
          value={value}
          onClose={() => setOpen(false)}
          onPick={v => {
            setOpen(false);
            if (v !== value) onChange(v);
          }}
        />
      )}
    </>
  );
}

const TITLES: Record<IconKind, string> = {
  gameIcon: '选择游戏图标',
  faIcon: '选择 FontAwesome 图标',
  glyph: '选择游戏字形',
  bitmapIcon: '选择位图图标',
};

export function IconPickerDialog({ kind, value, onPick, onClose }: { kind: IconKind; value: number; onPick: (v: number) => void; onClose: () => void }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <div className="umbra-dialog-backdrop" onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className="umbra-dialog umbra-icon-picker">
        <div className="umbra-dialog-header">
          <span>{TITLES[kind]}</span>
          <button className="umbra-window-close" onClick={onClose} aria-label="close">
            ✕
          </button>
        </div>
        {kind === 'gameIcon' ? (
          <GameIconPicker value={value} onPick={onPick} />
        ) : (
          <NamedIconPicker kind={kind} value={value} onPick={onPick} />
        )}
      </div>
    </div>
  );
}

function NamedIconPicker({ kind, value, onPick }: { kind: Exclude<IconKind, 'gameIcon'>; value: number; onPick: (v: number) => void }) {
  const data = useData<{ icons: PickerIcon[] }>(kind === 'faIcon' ? 'fa-icons' : kind === 'glyph' ? 'glyphs' : 'bitmap-icons');
  const [query, setQuery] = useState('');
  const q = query.trim().toLowerCase();
  const icons = useMemo(() => {
    const all = data?.icons ?? [];
    if (!q) return all;
    return all.filter(i => i.name.toLowerCase().includes(q) || i.terms?.toLowerCase().includes(q));
  }, [data, q]);
  const current = data?.icons.find(i => i.value === value);

  return (
    <div className="umbra-icon-picker-body">
      <div className="umbra-icon-picker-toolbar">
        <input autoFocus className="umbra-input umbra-icon-picker-search" placeholder="搜索名称…" value={query} onChange={e => setQuery(e.target.value)} />
        <span className="umbra-muted">{current ? `当前：${current.name}` : ''}</span>
        {kind !== 'glyph' && (
          <button className="umbra-button" onClick={() => onPick(0)}>
            清除
          </button>
        )}
      </div>
      {!data ? (
        <div className="umbra-muted umbra-loading">…</div>
      ) : (
        <VirtualGrid
          count={icons.length}
          cell={kind === 'faIcon' ? 52 : 60}
          scrollToIndex={q ? undefined : icons.findIndex(i => i.value === value)}
          render={index => {
            const icon = icons[index];
            return (
              <button
                key={icon.value}
                className={'umbra-icon-cell' + (icon.value === value ? ' is-selected' : '')}
                title={icon.name}
                onClick={() => onPick(icon.value)}
              >
                <IconPreview kind={kind} value={icon.value} size={kind === 'faIcon' ? 32 : 40} />
              </button>
            );
          }}
        />
      )}
    </div>
  );
}

function GameIconPicker({ value, onPick }: { value: number; onPick: (v: number) => void }) {
  const data = useData<{ categories: GameIconCategory[] }>('game-icons');
  const [categoryId, setCategoryId] = useState<string>();
  const [idText, setIdText] = useState(String(value || ''));
  const category = data?.categories.find(c => c.id === categoryId) ?? data?.categories[0];

  const ids = useMemo(() => {
    const out: number[] = [];
    for (const [from, to] of category?.ranges ?? []) for (let i = from; i <= to; i++) out.push(i);
    return out;
  }, [category]);

  return (
    <div className="umbra-icon-picker-body is-split">
      <nav className="umbra-icon-picker-categories">
        {data?.categories.map(c => (
          <button key={c.id} className={'umbra-form-nav-item' + (c === category ? ' is-active' : '')} onClick={() => setCategoryId(c.id)}>
            {c.label}
          </button>
        ))}
      </nav>
      <div className="umbra-icon-picker-main">
        <div className="umbra-icon-picker-toolbar">
          <span className="umbra-muted">图标 ID</span>
          <input
            className="umbra-input umbra-number-input"
            inputMode="numeric"
            value={idText}
            onChange={e => setIdText(e.target.value.replace(/[^0-9]/g, ''))}
            onKeyDown={e => e.key === 'Enter' && idText && onPick(Number(idText))}
          />
          <IconPreview kind="gameIcon" value={Number(idText) || 0} size={28} />
          <button className="umbra-button" disabled={!idText} onClick={() => onPick(Number(idText))}>
            使用
          </button>
          <button className="umbra-button" onClick={() => onPick(0)}>
            清除
          </button>
        </div>
        {!data ? (
          <div className="umbra-muted umbra-loading">…</div>
        ) : (
          <VirtualGrid
            key={category?.id}
            count={ids.length}
            cell={60}
            render={index => (
              <GameIconCell key={ids[index]} id={ids[index]} selected={ids[index] === value} onPick={onPick} onHover={() => setIdText(String(ids[index]))} />
            )}
          />
        )}
      </div>
    </div>
  );
}

/** Ranges include ids that have no icon; those cells hide themselves once the image fails to load. */
function GameIconCell({ id, selected, onPick, onHover }: { id: number; selected: boolean; onPick: (v: number) => void; onHover: () => void }) {
  const [missing, setMissing] = useState(false);
  return (
    <button
      className={'umbra-icon-cell' + (selected ? ' is-selected' : '') + (missing ? ' is-missing' : '')}
      title={String(id)}
      onClick={() => !missing && onPick(id)}
      onMouseEnter={() => !missing && onHover()}
    >
      {!missing && <img className="umbra-icon-img" src={Resources.icon(id)} alt="" draggable={false} decoding="async" style={{ width: 40, height: 40 }} onError={() => setMissing(true)} />}
    </button>
  );
}

/** Grid that only creates the rows in view, so categories with thousands of icons stay cheap. */
const OVERSCAN_ROWS = 4;
const ROW_STEP = 4;

function VirtualGrid({ count, cell, render, scrollToIndex }: { count: number; cell: number; render: (index: number) => ReactNode; scrollToIndex?: number }) {
  const ref = useRef<HTMLDivElement>(null);
  const [size, setSize] = useState({ width: 0, height: 0 });
  // First rendered row, snapped to blocks of ROW_STEP rows. Most scroll frames then change no DOM at all and
  // Chromium only moves the already painted layer; the cells are rebuilt once every ROW_STEP rows.
  const [firstRow, setFirstRow] = useState(0);

  useLayoutEffect(() => {
    const el = ref.current!;
    const observer = new ResizeObserver(() => setSize({ width: el.clientWidth, height: el.clientHeight }));
    observer.observe(el);
    setSize({ width: el.clientWidth, height: el.clientHeight });
    return () => observer.disconnect();
  }, []);

  const columns = Math.max(1, Math.floor(size.width / cell));
  const rows = Math.ceil(count / columns);

  // Bring the current selection into view once the layout is known.
  const scrolled = useRef(false);
  useEffect(() => {
    if (scrolled.current || !size.width || scrollToIndex === undefined || scrollToIndex < 0) return;
    scrolled.current = true;
    const row = Math.floor(scrollToIndex / columns);
    ref.current!.scrollTop = Math.max(0, row * cell - size.height / 2 + cell / 2);
  }, [size, columns, cell, scrollToIndex]);

  const first = firstRow;
  const last = Math.min(rows, first + Math.ceil(size.height / cell) + 2 * OVERSCAN_ROWS + ROW_STEP);
  const onScroll = (top: number) => {
    const row = Math.max(0, Math.floor(top / cell) - OVERSCAN_ROWS);
    setFirstRow(row - (row % ROW_STEP));
  };
  const cells: ReactNode[] = [];
  for (let r = first; r < last; r++) {
    for (let c = 0; c < columns; c++) {
      const index = r * columns + c;
      if (index >= count) break;
      cells.push(
        <div key={index} className="umbra-grid-slot" style={{ top: r * cell, left: c * cell, width: cell, height: cell }}>
          {render(index)}
        </div>,
      );
    }
  }

  return (
    <div ref={ref} className="umbra-grid" onScroll={e => onScroll(e.currentTarget.scrollTop)}>
      <div className="umbra-grid-content" style={{ height: rows * cell }}>{cells}</div>
      {count === 0 && <div className="umbra-muted umbra-loading">没有结果。</div>}
    </div>
  );
}
