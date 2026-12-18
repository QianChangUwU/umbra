import { Fragment, useEffect, useMemo, useRef, useState } from 'react';
import { formChannel, refreshForm, resetFormValue, setFormValue } from '../bridge';
import { ActionButtons } from './ActionButtons';
import { useDalamudChannel } from '../lib/dalamud-webview/react';
import { ColorField, TextField } from './ColorField';
import { NumberField, Select, Toggle } from './controls';
import { IconField } from './IconPicker';
import { ScriptHelpDialog } from './ScriptHelp';
import type { FormField, FormState } from './types';

const SUPPORTED = new Set(['toggle', 'select', 'integer', 'float', 'text', 'color', 'gameIcon', 'faIcon', 'glyph', 'bitmapIcon', 'action']);

/**
 * Renders any form published by C# (IFormSource): a sidebar of pages and the fields of the selected page.
 * Values change optimistically and are confirmed or rolled back by the next state push.
 */
/**
 * Renders a form. With `page`, shows only that page's fields (no navigation or search), for pages that embed
 * one page of a form next to other content.
 */
export function FormView({ formId, compact, page: onlyPage }: { formId: string; compact?: boolean; page?: string }) {
  const state = useDalamudChannel<FormState>(formChannel(formId));
  const [pageId, setPageId] = useState<string>();
  const [query, setQuery] = useState('');

  const pages = useMemo(() => state?.groups.flatMap(g => g.pages) ?? [], [state]);

  // C# publishes a form right before showing it. If that update was missed (seen once while switching
  // widgets), ask for it again instead of staying on the loading placeholder.
  const loaded = state !== undefined;
  useEffect(() => {
    if (loaded) return;
    const timer = setInterval(() => void refreshForm(formId), 300);
    return () => clearInterval(timer);
  }, [formId, loaded]);

  useEffect(() => {
    if (pages.length > 0 && !pages.some(p => p.id === pageId)) setPageId(pages[0].id);
  }, [pages, pageId]);

  const q = query.trim().toLowerCase();
  const results = useMemo(
    () =>
      q
        ? pages.flatMap(p =>
            p.fields
              .filter(f => f.label.toLowerCase().includes(q) || f.description?.toLowerCase().includes(q))
              .map(f => ({ page: p, field: f })),
          )
        : [],
    [pages, q],
  );

  if (!state) return <div className="umbra-muted umbra-loading">…</div>;

  const page = pages.find(p => p.id === pageId);

  if (onlyPage !== undefined) {
    const single = pages.find(p => p.id === onlyPage);
    return (
      <div className="umbra-form-fields is-embedded">
        {single?.fields.map((field, i) => (
          <Fragment key={field.id}>
            {field.section && field.section !== single.fields[i - 1]?.section && (
              <div className="umbra-form-section">{field.section}</div>
            )}
            <Field formId={formId} field={field} />
          </Fragment>
        ))}
      </div>
    );
  }

  return (
    <div className={'umbra-form' + (compact ? ' is-compact' : '')}>
      <nav className="umbra-form-nav">
        <input
          className="umbra-input umbra-form-search"
          placeholder="搜索设置…"
          value={query}
          onChange={e => setQuery(e.target.value)}
        />
        {state.groups.map(group => (
          <div key={group.id} className="umbra-form-nav-group">
            {group.title && <div className="umbra-form-nav-heading">{group.title}</div>}
            {group.pages.map(p => (
              <button
                key={p.id}
                className={'umbra-form-nav-item' + (!q && p.id === pageId ? ' is-active' : '')}
                onClick={() => {
                  setQuery('');
                  setPageId(p.id);
                }}
              >
                {p.title}
              </button>
            ))}
          </div>
        ))}
      </nav>
      <div className="umbra-form-fields">
        {q ? (
          results.length > 0 ? (
            results.map(({ page, field }) => (
              <Field key={field.id} formId={formId} field={field} context={page.title} />
            ))
          ) : (
            <div className="umbra-muted">没有找到“{query.trim()}”。</div>
          )
        ) : (
          <>
          {page?.description && <div className="umbra-form-page-description">{page.description}</div>}
          {page?.fields.map((field, i) => (
            <Fragment key={field.id}>
              {field.section && field.section !== page.fields[i - 1]?.section && (
                <div className="umbra-form-section">{field.section}</div>
              )}
              <Field formId={formId} field={field} />
            </Fragment>
          ))}
          </>
        )}
      </div>
    </div>
  );
}

function Field({ formId, field, context }: { formId: string; field: FormField; context?: string }) {
  // Optimistic value shown until the next push from C# replaces `field`.
  const [draft, setDraft] = useState<{ value: unknown; for: FormField }>();
  const value = draft && draft.for === field ? draft.value : field.value;

  const change = (v: unknown) => {
    setDraft({ value: v, for: field });
    void setFormValue(formId, field.id, v);
  };

  return (
    <div className={'umbra-field umbra-field-' + field.kind}>
      <div className="umbra-field-text">
        <div className="umbra-field-label">
          {field.label}
          {field.requiresRestart && <span className="umbra-field-badge">需重载</span>}
          {field.scripting && <span className="umbra-field-badge is-info">支持脚本</span>}
          {context && <span className="umbra-field-context">{context}</span>}
        </div>
        {field.description && <div className="umbra-field-description">{field.description}</div>}
      </div>
      <div className="umbra-field-control">
        {field.kind === 'action' && <ActionButtons formId={formId} fieldId={field.id} actions={field.actions ?? []} />}
        {field.kind === 'toggle' && <Toggle value={Boolean(value)} onChange={change} />}
        {field.kind === 'select' && <Select value={String(value)} options={field.options ?? []} onChange={change} />}
        {!SUPPORTED.has(field.kind) && <span className="umbra-muted">不支持的类型：{String(field.kind)}</span>}
        {field.kind === 'text' && !field.scripting && <TextField value={String(value ?? '')} maxLength={field.maxLength} onChange={change} />}
        {field.kind === 'text' && field.scripting && <ScriptTextField value={String(value ?? '')} maxLength={field.maxLength} onChange={change} />}
        {field.kind === 'color' && <ColorField value={Number(value)} onChange={change} />}
        {(field.kind === 'gameIcon' || field.kind === 'faIcon' || field.kind === 'glyph' || field.kind === 'bitmapIcon') && (
          <IconField kind={field.kind} value={Number(value)} onChange={change} />
        )}
        {(field.kind === 'integer' || field.kind === 'float') && (
          <NumberField
            value={Number(value)}
            min={field.min}
            max={field.max}
            step={field.step}
            integer={field.kind === 'integer'}
            onChange={change}
          />
        )}
        <button
          className="umbra-field-reset"
          title="恢复默认值"
          style={{ visibility: field.isDefault ? 'hidden' : 'visible' }}
          onClick={() => {
            setDraft(undefined);
            void resetFormValue(formId, field.id);
          }}
        >
          ↺
        </button>
      </div>
    </div>
  );
}

/** A text field that accepts scripts: a ⚡ button opens the script help, whose "insert" goes in at the cursor. */
function ScriptTextField({ value, maxLength, onChange }: { value: string; maxLength?: number; onChange: (v: string) => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [help, setHelp] = useState(false);

  const insert = (snippet: string) => {
    const el = input.current;
    const start = el?.selectionStart ?? value.length;
    const end = el?.selectionEnd ?? start;
    onChange(value.slice(0, start) + snippet + value.slice(end));
  };

  return (
    <div className="umbra-script-field">
      <TextField value={value} maxLength={maxLength} onChange={onChange} inputRef={input} />
      <button className="umbra-script-field-help" title="脚本帮助" onClick={() => setHelp(true)}>
        ⚡
      </button>
      {help && <ScriptHelpDialog onInsert={insert} onClose={() => setHelp(false)} />}
    </div>
  );
}
