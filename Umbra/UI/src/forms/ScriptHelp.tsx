import { useEffect, useMemo, useRef, useState } from 'react';
import { getScriptHelp, setClipboard, type ScriptHelp } from '../bridge';

type Tab = 'placeholders' | 'functions' | 'examples';

let cached: ScriptHelp | undefined;

/**
 * The script reference (the classic "Script help" window) as a dialog over the page. Placeholders show their
 * current value. Opened from a text field that supports scripts, it can insert an entry at the field's cursor;
 * otherwise entries are only copied, as in the classic window.
 */
export function ScriptHelpDialog({ onInsert, onClose }: { onInsert?: (text: string) => void; onClose: () => void }) {
  const [data, setData] = useState<ScriptHelp | undefined>(cached);
  const [tab, setTab] = useState<Tab>('placeholders');
  const [query, setQuery] = useState('');
  const [copied, setCopied] = useState<string>();
  const search = useRef<HTMLInputElement>(null);
  const close = useRef(onClose);
  close.current = onClose;

  useEffect(() => {
    let live = true;
    // Values change while playing, so fetch every time the dialog opens; show the last list meanwhile.
    getScriptHelp().then(d => {
      cached = d;
      if (live) setData(d);
    });
    search.current?.focus();
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && close.current();
    window.addEventListener('keydown', onKey);
    return () => {
      live = false;
      window.removeEventListener('keydown', onKey);
    };
  }, []);

  const entries = useMemo(() => {
    if (!data || tab === 'examples') return [];
    const list = tab === 'placeholders' ? data.placeholders : data.functions;
    const q = query.trim().toLowerCase();
    if (!q) return list;
    return list.filter(e => e.name.toLowerCase().includes(q) || e.description.toLowerCase().includes(q));
  }, [data, tab, query]);

  const copy = (text: string) => {
    void setClipboard(text);
    setCopied(text);
  };

  const tabs: [Tab, string | undefined][] = [
    ['placeholders', data?.tabPlaceholders],
    ['functions', data?.tabFunctions],
    ['examples', data?.tabExamples],
  ];

  return (
    <div className="umbra-dialog-backdrop" onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className="umbra-dialog umbra-script-help">
        <div className="umbra-dialog-header">
          <span>{data?.title ?? '…'}</span>
          <button className="umbra-window-close" onClick={onClose} aria-label="close">
            ✕
          </button>
        </div>
        <div className="umbra-script-help-bar">
          <div className="umbra-script-help-tabs">
            {tabs.map(([id, name]) => (
              <button key={id} className={'umbra-script-help-tab' + (tab === id ? ' is-selected' : '')} onClick={() => setTab(id)}>
                {name ?? '…'}
              </button>
            ))}
          </div>
          {tab !== 'examples' && (
            <input ref={search} className="umbra-input" placeholder="搜索…" value={query} onChange={e => setQuery(e.target.value)} />
          )}
        </div>
        <div className="umbra-script-help-list">
          {!data && <div className="umbra-muted umbra-loading">…</div>}
          {tab === 'examples' &&
            data?.examples.map(x => (
              <div key={x.title} className="umbra-script-help-example">
                <div className="umbra-script-help-example-title">{x.title}</div>
                <div className="umbra-script-help-example-text">{x.description}</div>
              </div>
            ))}
          {entries.map(e => (
            <div key={e.name} className="umbra-script-help-item">
              <div className="umbra-script-help-main">
                <div className="umbra-script-help-head">
                  <code className="umbra-script-help-name">{e.name}</code>
                  {e.value !== undefined && <span className="umbra-script-help-value">{e.value === '' ? '（空）' : e.value}</span>}
                </div>
                {e.description && <div className="umbra-script-help-description">{e.description}</div>}
              </div>
              <div className="umbra-script-help-actions">
                {onInsert && (
                  <button className="umbra-button is-small is-primary" onClick={() => (onInsert(e.name), onClose())}>
                    插入
                  </button>
                )}
                <button className="umbra-button is-small" onClick={() => copy(e.name)}>
                  {copied === e.name ? '已复制' : '复制'}
                </button>
              </div>
            </div>
          ))}
          {data && tab !== 'examples' && entries.length === 0 && <div className="umbra-muted umbra-loading">没有匹配的条目</div>}
        </div>
      </div>
    </div>
  );
}
