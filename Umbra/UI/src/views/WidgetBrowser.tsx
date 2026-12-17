import { useEffect, useMemo, useRef, useState } from 'react';
import { Resources, type ToolbarText } from '../bridge';

interface WidgetEntry {
  id: string;
  name: string;
  description: string;
  /** Tags, space separated. */
  terms: string;
  /** The deprecation notice, when deprecated. */
  deprecated?: string;
}

let prefetched: Promise<WidgetEntry[]> | undefined;

function fetchWidgets(): Promise<WidgetEntry[]> {
  return fetch(Resources.data('widgets'))
    .then(r => (r.ok ? r.json() : Promise.reject(new Error(String(r.status)))))
    .then((d: { widgets: WidgetEntry[] }) => d.widgets);
}

/**
 * Loads the widget list ahead of time. A page's first request for Umbra data can take seconds, so the toolbar
 * page calls this when it opens and the dialog can show the list at once.
 */
export function prefetchWidgets() {
  prefetched ??= fetchWidgets().catch(() => (prefetched = undefined, []));
}

/**
 * Picks a widget type to add to a toolbar column (the classic "Add widget" window). The list is fetched when
 * the dialog opens (data/widgets.json), so it includes widgets from Umbra plugins loaded since.
 * Click selects, double click or Enter adds; the dialog closes after adding, as the classic one does.
 */
export function WidgetBrowserDialog({ text, onAdd, onClose }: { text: ToolbarText; onAdd: (id: string) => void; onClose: () => void }) {
  const [widgets, setWidgets] = useState<WidgetEntry[]>();
  const [query, setQuery] = useState('');
  const [selected, setSelected] = useState<string>();
  const search = useRef<HTMLInputElement>(null);

  useEffect(() => {
    let live = true;
    // Show the prefetched list at once, then the current one (Umbra plugins can add widgets meanwhile).
    prefetched?.then(list => live && list.length > 0 && setWidgets(w => w ?? list));
    const fresh = fetchWidgets();
    prefetched = fresh.catch(() => []);
    fresh.then(list => live && setWidgets(list)).catch(() => live && setWidgets(w => w ?? []));
    search.current?.focus();
    return () => {
      live = false;
    };
  }, []);

  const shown = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!widgets || !q) return widgets ?? [];
    return widgets.filter(w => w.name.toLowerCase().includes(q) || w.terms.toLowerCase().includes(q) || w.description.toLowerCase().includes(q));
  }, [widgets, query]);

  const chosen = widgets?.find(w => w.id === selected);

  const add = (id: string | undefined) => {
    if (!id) return;
    onAdd(id);
    onClose();
  };

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      else if (e.key === 'Enter') add(selected ?? (shown.length === 1 ? shown[0].id : undefined));
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  });

  return (
    <div className="umbra-dialog-backdrop" onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className="umbra-dialog umbra-widget-browser">
        <div className="umbra-dialog-header">
          <span>{text.browserTitle}</span>
          <button className="umbra-window-close" onClick={onClose} aria-label="close">
            ✕
          </button>
        </div>
        <div className="umbra-widget-browser-search">
          <input
            ref={search}
            className="umbra-input"
            placeholder="搜索小组件…"
            value={query}
            onChange={e => setQuery(e.target.value)}
          />
        </div>
        <div className="umbra-widget-browser-list">
          {!widgets && <div className="umbra-muted umbra-loading">…</div>}
          {shown.map(w => (
            <button
              key={w.id}
              className={'umbra-widget-browser-item' + (w.id === selected ? ' is-selected' : '')}
              onClick={() => setSelected(w.id)}
              onDoubleClick={() => add(w.id)}
            >
              <span className="umbra-widget-browser-name">{w.name}</span>
              {w.description && <span className="umbra-widget-browser-description">{w.description}</span>}
              {w.deprecated && <span className="umbra-widget-browser-deprecated">⚠ {w.deprecated}</span>}
            </button>
          ))}
        </div>
        <div className="umbra-dialog-footer">
          <button className="umbra-button is-quiet" onClick={onClose}>
            {text.cancel}
          </button>
          <button className="umbra-button is-primary" disabled={!chosen} onClick={() => add(chosen?.id)}>
            {chosen ? text.browserAdd.replace('{0}', chosen.name) : text.browserAddNone}
          </button>
        </div>
      </div>
    </div>
  );
}
