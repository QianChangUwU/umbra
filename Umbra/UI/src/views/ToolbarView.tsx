import { useEffect, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import {
  barAction,
  Channels,
  columnAction,
  moveWidget,
  widgetAction,
  type ToolbarBar,
  type ToolbarColumn,
  type ToolbarState,
  type ToolbarText,
  type ToolbarWidgetItem,
} from '../bridge';
import { prefetchWidgets, WidgetBrowserDialog } from './WidgetBrowser';
import { FormView } from '../forms/FormView';
import { FormDialog } from '../forms/FormDialog';
import { useDalamudChannel } from '../lib/dalamud-webview/react';

/** A pending drop: the widget goes to `location` at `index` (counted without the widget itself). */
interface DropTarget {
  location: string;
  index: number;
}

interface Drag {
  id: string;
  from: string;
  target?: DropTarget;
}

const DRAG_THRESHOLD = 4;

const format = (text: string, arg: string) => text.replace('{0}', arg);

/**
 * "Toolbar widgets" settings page: the main toolbar's three columns and every aux bar with its settings.
 * Widgets are reordered and moved between columns by dragging (pointer events, not HTML5 drag and drop,
 * so it also works with synthetic input and never shows the browser's drag image).
 */
export function ToolbarView() {
  const state = useDalamudChannel<ToolbarState>(Channels.toolbar);
  const [barId, setBarId] = useState('main');
  const [confirmBar, setConfirmBar] = useState(false);
  const [drag, setDrag] = useState<Drag>();
  const [browse, setBrowse] = useState<string>();
  const [profiles, setProfiles] = useState(false);
  useEffect(prefetchWidgets, []);

  // An optimistic copy of the layout after a drop, until C# publishes the real one.
  const [local, setLocal] = useState<ToolbarBar[]>();
  useEffect(() => setLocal(undefined), [state]);

  const bars = local ?? state?.bars ?? [];
  const bar = bars.find(b => b.id === barId) ?? bars[0];

  useEffect(() => setConfirmBar(false), [barId]);

  if (!state || !bar) return <div className="umbra-muted umbra-loading">…</div>;
  const text = state.text;

  const drop = (item: Drag) => {
    if (!item.target) return;
    const { location, index } = item.target;
    setLocal(applyMove(bars, item.id, location, index));
    void moveWidget(item.id, location, index);
  };

  return (
    <div className="umbra-toolbar">
      <nav className="umbra-form-nav umbra-toolbar-bars">
        {bars.map(b => (
          <button
            key={b.id}
            className={'umbra-form-nav-item' + (b.id === bar.id ? ' is-active' : '') + (b.enabled ? '' : ' is-muted')}
            onClick={() => setBarId(b.id)}
          >
            {b.name}
          </button>
        ))}
        <button
          className="umbra-button is-quiet umbra-toolbar-create"
          onClick={() => void barAction('create').then(id => typeof id === 'string' && setBarId(id))}
        >
          + {text.createBar}
        </button>
      </nav>

      <div className="umbra-toolbar-body">
        <div className="umbra-toolbar-header">
          <span className="umbra-muted">{text.hint}</span>
          <span className="umbra-spacer" />
          {bar.canDelete &&
            (confirmBar ? (
              <span className="umbra-actions is-pending">
                <span className="umbra-action-confirm">{format(text.deleteBarConfirm, bar.name)}</span>
                <button
                  className="umbra-button is-danger"
                  onClick={() => {
                    setConfirmBar(false);
                    setBarId('main');
                    void barAction('delete', bar.id);
                  }}
                >
                  {text.delete}
                </button>
                <button className="umbra-button" onClick={() => setConfirmBar(false)}>
                  {text.cancel}
                </button>
              </span>
            ) : (
              <button className="umbra-button is-danger" onClick={() => setConfirmBar(true)}>
                {text.deleteBar}
              </button>
            ))}
          <button className="umbra-button" title={state.activeProfile} onClick={() => setProfiles(true)}>
            {text.manageProfiles}
          </button>
        </div>

        <div className={'umbra-toolbar-columns' + (bar.aux ? ' is-aux' : '')}>
          {bar.aux && (
            <div className="umbra-toolbar-aux-settings">
              <FormView formId={state.auxForm} page={bar.id} compact />
            </div>
          )}
          {bar.columns.map(column => (
            <Column
              key={column.location}
              column={column}
              text={text}
              canPaste={state.canPaste}
              drag={drag}
              onDrag={setDrag}
              onDrop={drop}
              onAdd={() => setBrowse(column.location)}
            />
          ))}
        </div>
      </div>
      {profiles && (
        <FormDialog title={`${text.profilesTitle} · ${state.activeProfile}`} formId={state.profilesForm} onClose={() => setProfiles(false)} />
      )}
      {browse && (
        <WidgetBrowserDialog
          text={text}
          onAdd={id => void columnAction(browse, 'add', id)}
          onClose={() => setBrowse(undefined)}
        />
      )}
    </div>
  );
}

function Column({
  column,
  text,
  canPaste,
  drag,
  onDrag,
  onDrop,
  onAdd,
}: {
  onAdd: () => void;
  column: ToolbarColumn;
  text: ToolbarText;
  canPaste: boolean;
  drag?: Drag;
  onDrag: (drag?: Drag) => void;
  onDrop: (drag: Drag) => void;
}) {
  const [confirmClear, setConfirmClear] = useState(false);
  const target = drag?.target?.location === column.location ? drag.target.index : undefined;

  // The placeholder index counts the items other than the dragged one (what C# expects). The dragged row
  // stays mounted (dimmed): unmounting it would remove its pointer listeners in the middle of the drag.
  const others = column.widgets.filter(w => w.id !== drag?.id).length;
  let k = 0;

  return (
    <section className="umbra-toolbar-column" data-location={column.location}>
      <header className="umbra-toolbar-column-header">
        <span className="umbra-toolbar-column-name">{column.name}</span>
        <span className="umbra-spacer" />
        {confirmClear ? (
          <>
            <button
              className="umbra-button is-small is-danger"
              onClick={() => {
                setConfirmClear(false);
                void columnAction(column.location, 'clear');
              }}
            >
              {text.clearColumn}
            </button>
            <button className="umbra-button is-small" onClick={() => setConfirmClear(false)}>
              {text.cancel}
            </button>
          </>
        ) : (
          column.widgets.length > 0 && (
            <button
              className="umbra-button is-small is-quiet"
              title={format(text.clearColumnConfirm, column.name)}
              onClick={() => setConfirmClear(true)}
            >
              <TrashIcon />
            </button>
          )
        )}
      </header>
      {confirmClear && <div className="umbra-toolbar-confirm">{format(text.clearColumnConfirm, column.name)}</div>}

      <div className="umbra-toolbar-list">
        {column.widgets.map(widget => {
          const isDragged = widget.id === drag?.id;
          const here = !isDragged && target === k;
          if (!isDragged) k++;
          return (
            <div key={widget.id} className={'umbra-toolbar-slot' + (isDragged ? ' is-dragging' : '')}>
              {here && <div className="umbra-toolbar-placeholder" />}
              <WidgetRow widget={widget} text={text} column={column.location} onDrag={onDrag} onDrop={onDrop} />
            </div>
          );
        })}
        {target !== undefined && target >= others && <div className="umbra-toolbar-placeholder" />}
      </div>

      <footer className="umbra-toolbar-column-footer">
        <button className="umbra-button is-small" onClick={onAdd}>
          + {text.addWidget}
        </button>
        {canPaste && (
          <button className="umbra-button is-small is-quiet" title={text.paste} onClick={() => void columnAction(column.location, 'paste')}>
            <ClipboardIcon />
          </button>
        )}
      </footer>
    </section>
  );
}

function WidgetRow({
  widget,
  text,
  column,
  onDrag,
  onDrop,
}: {
  widget: ToolbarWidgetItem;
  text: ToolbarText;
  column: string;
  onDrag: (drag?: Drag) => void;
  onDrop: (drag: Drag) => void;
}) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const cleanup = useRef<(() => void) | undefined>(undefined);
  useEffect(() => () => cleanup.current?.(), []);

  // Drag starts after a few pixels so clicks and double clicks still work. Listeners live on the window,
  // which keeps tracking when the pointer leaves the row.
  const onPointerDown = (e: ReactPointerEvent<HTMLDivElement>) => {
    if (e.button !== 0 || (e.target as HTMLElement).closest('button, input')) return;
    const startX = e.clientX;
    const startY = e.clientY;
    let current: Drag | undefined;

    const move = (ev: PointerEvent) => {
      if (!current && Math.hypot(ev.clientX - startX, ev.clientY - startY) < DRAG_THRESHOLD) return;
      current = { id: widget.id, from: column, target: dropTargetAt(ev.clientX, ev.clientY, widget.id) };
      onDrag(current);
    };
    const end = (ev: PointerEvent) => {
      stop();
      if (!current || ev.type === 'pointercancel') return onDrag(undefined);
      onDrag(undefined);
      onDrop(current);
    };
    const key = (ev: KeyboardEvent) => {
      if (ev.key !== 'Escape') return;
      stop();
      onDrag(undefined);
    };
    const stop = () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', end);
      window.removeEventListener('pointercancel', end);
      window.removeEventListener('keydown', key);
      cleanup.current = undefined;
    };

    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', end);
    window.addEventListener('pointercancel', end);
    window.addEventListener('keydown', key);
    cleanup.current = stop;
  };

  if (confirmDelete) {
    return (
      <div className="umbra-toolbar-item is-confirm">
        <span className="umbra-toolbar-item-name">{format(text.deleteWidgetConfirm, widget.name)}</span>
        <button
          className="umbra-button is-small is-danger"
          onClick={() => {
            setConfirmDelete(false);
            void widgetAction(widget.id, 'delete');
          }}
        >
          {text.delete}
        </button>
        <button className="umbra-button is-small" onClick={() => setConfirmDelete(false)}>
          {text.cancel}
        </button>
      </div>
    );
  }

  return (
    <div
      className={'umbra-toolbar-item' + (widget.enabled ? '' : ' is-disabled')}
      data-widget-id={widget.id}
      onPointerDown={onPointerDown}
      onDoubleClick={() => void widgetAction(widget.id, 'edit')}
      title={widget.type}
    >
      <span className="umbra-toolbar-grip" aria-hidden>
        ⋮⋮
      </span>
      {widget.canToggle && (
        <button
          className={'umbra-toolbar-toggle' + (widget.enabled ? ' is-on' : '')}
          title={widget.enabled ? 'On' : 'Off'}
          onClick={() => void widgetAction(widget.id, 'toggle')}
        />
      )}
      <span className="umbra-toolbar-item-name">{widget.name}</span>
      {widget.deprecated !== undefined && (
        <span className="umbra-toolbar-deprecated" title={widget.deprecated}>
          ⚠
        </span>
      )}
      <span className="umbra-toolbar-item-buttons">
        <button className="umbra-button is-small is-quiet" title={text.edit} onClick={() => void widgetAction(widget.id, 'edit')}>
          {text.edit}
        </button>
        <button className="umbra-button is-small is-quiet" title={text.copy} onClick={() => void widgetAction(widget.id, 'copy')}>
          {text.copy}
        </button>
        <button className="umbra-button is-small is-quiet is-danger" title={text.delete} onClick={() => setConfirmDelete(true)}>
          {text.delete}
        </button>
      </span>
    </div>
  );
}

/** The column under the pointer and the index among its other items where the dragged widget would land. */
function dropTargetAt(x: number, y: number, draggedId: string): DropTarget | undefined {
  const column = document.elementFromPoint(x, y)?.closest<HTMLElement>('[data-location]');
  if (!column) return undefined;

  const items = [...column.querySelectorAll<HTMLElement>('[data-widget-id]')].filter(el => el.dataset.widgetId !== draggedId);
  let index = items.length;
  for (let i = 0; i < items.length; i++) {
    const r = items[i].getBoundingClientRect();
    if (y < r.top + r.height / 2) {
      index = i;
      break;
    }
  }
  return { location: column.dataset.location!, index };
}

/** The layout after moving `id` to `location` at `index`, shown until C# confirms. */
function applyMove(bars: ToolbarBar[], id: string, location: string, index: number): ToolbarBar[] {
  const moved = bars.flatMap(b => b.columns).flatMap(c => c.widgets).find(w => w.id === id);
  if (!moved) return bars;
  return bars.map(b => ({
    ...b,
    columns: b.columns.map(c => {
      const rest = c.widgets.filter(w => w.id !== id);
      if (c.location !== location) return rest.length === c.widgets.length ? c : { ...c, widgets: rest };
      rest.splice(Math.min(index, rest.length), 0, moved);
      return { ...c, widgets: rest };
    }),
  }));
}

// Inline icons: the page font has no emoji, and these follow the text color.
const TrashIcon = () => (
  <svg width="13" height="13" viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden>
    <path d="M2.5 4h11M6 4V2.5h4V4M4 4l.7 9.5h6.6L12 4M6.8 6.5v5M9.2 6.5v5" />
  </svg>
);

const ClipboardIcon = () => (
  <svg width="13" height="13" viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden>
    <path d="M5.5 2.5h5v2h-5zM5.5 3.5H3.5v10h9v-10h-2M6 8h4M6 10.5h4" />
  </svg>
);
