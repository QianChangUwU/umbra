import { useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { Channels, Commands, refreshToolbarCss, setToolbarCss, type CssTarget, type ToolbarCssState } from '../bridge';
import { invoke } from '../lib/dalamud-webview/core';
import { useDalamudChannel, useDalamudEvent } from '../lib/dalamud-webview/react';
import { FormView } from '../forms/FormView';

/** WebThemeFormSource.FormId. */
const THEME_FORM = 'webtheme';

/** Keep in sync with WebUiService.ToolbarCssMaxLength. */
const MAX_LENGTH = 64 * 1024;

interface Snippet {
  title: string;
  css: string;
}

const SNIPPETS: Snippet[] = [
  {
    title: '工具栏背景半透明',
    css: '#Toolbar > .bg {\n  background: rgba(10, 10, 12, 0.55);\n  border-color: transparent;\n}',
  },
  {
    title: '组件圆角加大',
    css: '.ui-widget-standard.decorated,\n.dtr-bar > .dtr-bar-entry.decorated {\n  border-radius: 10px;\n}',
  },
  {
    title: '悬停时组件发光',
    css:
      '.ui-widget-standard.decorated:hover {\n' +
      '  box-shadow: inset 0 0 0 1px var(--umbra-c-widget-border-hover), 0 0 8px var(--umbra-c-widget-border-hover);\n}',
  },
  {
    title: '时钟数字放大',
    css: '[data-widget="Clock"] .time {\n  font-size: 17px;\n}',
  },
  {
    title: '文字不要描边',
    css: '.una-text {\n  text-shadow: none;\n}',
  },
  {
    title: '工具栏底边强调线',
    css: '#Toolbar.top > .bg {\n  border-bottom: 2px solid var(--umbra-accent);\n}',
  },
  {
    title: '辅助栏加底色',
    css: '.aux-bar:not(.toolbar) {\n  background: rgba(0, 0, 0, 0.4);\n  border-radius: 6px;\n  padding: 0 4px;\n}',
  },
];

/**
 * The "Interface style" settings tab, in the order the CSS stacks: the theme card (WebUI theme, follow the color
 * theme, the theme files and the overview page), then the user's CSS for the WebUI toolbar (WebUi.Toolbar.Css,
 * P4c). Edits stay in the page until applied (button or Ctrl+Enter); the toolbar then gets the CSS on its own channel.
 */
export function ToolbarCssView() {
  const state = useDalamudChannel<ToolbarCssState>(Channels.toolbarCss);
  const stored = state?.css ?? '';
  const [draft, setDraft] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const editor = useRef<HTMLTextAreaElement>(null);

  // Widgets added or renamed on the "Toolbar widgets" tab since the window opened.
  useEffect(() => {
    void refreshToolbarCss();
  }, []);

  // Follow the stored CSS (first load, profile switch) as long as there are no unapplied edits.
  const lastStored = useRef<string | null>(null);
  useEffect(() => {
    if (!state) return;
    setDraft(d => (d === null || d === lastStored.current ? stored : d));
    lastStored.current = stored;
  }, [state, stored]);

  const text = draft ?? stored;
  const dirty = text !== stored;
  const tooLong = text.length > MAX_LENGTH;

  const apply = async () => {
    if (tooLong) return;
    setError(null);
    const ok = await setToolbarCss(text);
    if (!ok) setError('没有保存：内容超过 64 KB。');
  };

  /** Inserts text at the cursor (or replaces the selection) and keeps the cursor after it. */
  const insert = (snippet: string) => {
    const el = editor.current;
    const start = el?.selectionStart ?? text.length;
    const end = el?.selectionEnd ?? text.length;
    const before = text.slice(0, start);
    const pad = before.length > 0 && !before.endsWith('\n\n') ? (before.endsWith('\n') ? '\n' : '\n\n') : '';
    const next = before + pad + snippet + '\n' + text.slice(end);
    setDraft(next);
    // An empty rule ("x {\n  \n}") gets the cursor inside its braces; anything else after the snippet.
    const inside = snippet.indexOf('{\n  \n}');
    const caret = before.length + pad.length + (inside >= 0 ? inside + 4 : snippet.length + 1);
    requestAnimationFrame(() => {
      el?.focus();
      el?.setSelectionRange(caret, caret);
    });
  };

  const onKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) {
      e.preventDefault();
      void apply();
    } else if (e.key === 'Tab' && !e.shiftKey) {
      e.preventDefault();
      const el = e.currentTarget;
      const { selectionStart: s, selectionEnd: t } = el;
      setDraft(text.slice(0, s) + '  ' + text.slice(t));
      requestAnimationFrame(() => el.setSelectionRange(s + 2, s + 2));
    }
  };

  if (!state) return <div className="umbra-loading">…</div>;

  const status = tooLong
    ? `超过 64 KB（${Math.ceil(text.length / 1024)} KB），不能保存`
    : error ?? (dirty ? '有未应用的修改' : '已应用');

  return (
    <div className="umbra-style">
      <ThemeSection />

      <section className="umbra-style-section is-editor">
        <header className="umbra-style-section-head">
          <div>
            <h3>工具栏 CSS</h3>
            <p>只作用于新版工具栏，跟着当前配置文件保存。</p>
          </div>
          <span className="umbra-spacer" />
          <Popover label="插入示例">
            {close => (
              <div className="umbra-style-menu">
                {SNIPPETS.map(s => (
                  <button key={s.title} className="umbra-style-menu-item" title={s.css} onClick={() => { insert(s.css); close(); }}>
                    {s.title}
                  </button>
                ))}
              </div>
            )}
          </Popover>
          <Popover label="插入选择器" wide>
            {close => (
              <div className="umbra-style-targets">
                <h4>工具栏</h4>
                {state.bars?.map(bar => (
                  <TargetButton key={bar.id} target={bar} onInsert={css => { insert(css); close(); }} />
                ))}
                <h4>组件 <small>点名字只选这一个，点类型选同类的全部</small></h4>
                {groupTargets(state.widgets ?? []).map(({ target, count }) => (
                  <TargetButton key={target.id} target={target} count={count} onInsert={css => { insert(css); close(); }} />
                ))}
              </div>
            )}
          </Popover>
          <Popover label="类名速查" wide>
            {() => (
              <div className="umbra-style-targets">
                <dl className="umbra-css-ref">
                  <dt>#Toolbar</dt>
                  <dd>主工具栏；.top / .bottom / .stretched / .is-hidden</dd>
                  <dt>#Toolbar &gt; .bg</dt>
                  <dd>工具栏背景和边框</dd>
                  <dt>.aux-bar</dt>
                  <dd>辅助栏；.toolbar 表示开了装饰</dd>
                  <dt>.ui-widget-standard</dt>
                  <dd>标准组件；.decorated 带底框</dd>
                  <dt>.una-text</dt>
                  <dd>所有文字</dd>
                  <dt>--umbra-c-…</dt>
                  <dd>主题颜色，如 --umbra-c-widget-text</dd>
                </dl>
                <p className="umbra-muted">持续的动画会让 CEF 一直重画，耗 CPU。</p>
              </div>
            )}
          </Popover>
        </header>

        {!state.live && (
          <p className="umbra-style-warning">新版工具栏没开（常规 → 实验性设置），开了才看得到效果。</p>
        )}

        <textarea
          ref={editor}
          className="umbra-css-editor"
          value={text}
          spellCheck={false}
          placeholder={'/* 例如：*/\n#Toolbar > .bg {\n  background: rgba(0, 0, 0, 0.5);\n}'}
          onChange={e => setDraft(e.target.value)}
          onKeyDown={onKeyDown}
        />

        <footer className="umbra-css-footer">
          <span className={tooLong || error ? 'umbra-css-status is-error' : dirty ? 'umbra-css-status is-dirty' : 'umbra-css-status'}>
            {status}
          </span>
          <span className="umbra-muted">Ctrl+Enter 应用</span>
          <span className="umbra-spacer" />
          <button className="umbra-button is-quiet" disabled={!dirty} onClick={() => setDraft(stored)}>
            撤销修改
          </button>
          <button className="umbra-button is-danger" disabled={text.length === 0} onClick={() => setDraft('')}>
            清空
          </button>
          <button className="umbra-button is-primary" disabled={!dirty || tooLong} onClick={() => void apply()}>
            应用
          </button>
        </footer>
      </section>
    </div>
  );
}

interface ThemeKitState {
  folder?: string;
  themeFile?: string;
  overview?: string;
}

const LAYERS = ['颜色主题', '新版界面主题', 'theme.css', '工具栏 CSS'];

/** The WebUI theme, the theme files and the overview page (WebThemeFormSource.cs, WebUiThemeKit.cs). */
function ThemeSection() {
  const kit = useDalamudChannel<ThemeKitState>(Channels.themeKit);
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<string | null>(null);

  useDalamudEvent<{ ok: boolean; path?: string; error?: string }>(Commands.themeExport, r => {
    setBusy(false);
    setResult(r.ok ? `已生成：${r.path}` : `生成失败：${r.error}`);
  });

  const exportOverview = () => {
    setBusy(true);
    setResult(null);
    void invoke(Commands.themeExport).catch(e => {
      setBusy(false);
      setResult(`生成失败：${e}`);
    });
  };

  return (
    <section className="umbra-style-section">
      <header className="umbra-style-section-head">
        <div>
          <h3>主题</h3>
        </div>
      </header>

      <div className="umbra-style-card">
        <FormView formId={THEME_FORM} page="webtheme" compact />
      </div>

      <div className="umbra-style-layers" title="后面的覆盖前面的">
        <span className="umbra-style-label">生效顺序</span>
        {LAYERS.map((name, i) => (
          <span key={name} className="umbra-style-layer">
            {i > 0 && <span className="umbra-style-arrow">›</span>}
            <span className="umbra-style-step">{i + 1}</span>
            {name}
          </span>
        ))}
        <span className="umbra-muted">后面的覆盖前面的</span>
      </div>

      <div className="umbra-style-folder">
        <span className="umbra-style-label">主题文件夹</span>
        <code title={kit?.folder}>{kit?.folder ?? '…'}</code>
        <button className="umbra-button" onClick={() => void invoke(Commands.themeOpenFolder)}>
          打开文件夹
        </button>
        <button className="umbra-button" disabled={busy} onClick={exportOverview}>
          {busy ? '生成中…' : '生成总览页'}
        </button>
      </div>
      {result && <p className="umbra-muted umbra-style-result">{result}</p>}

      <details className="umbra-style-help">
        <summary>文件夹里有什么</summary>
        <dl>
          <dt>themes/</dt>
          <dd>放自己的主题（.css），会出现在上面的列表里</dd>
          <dt>theme.css</dt>
          <dd>对所有新版窗口生效，保存后自动应用</dd>
          <dt>template/</dt>
          <dd>全部变量、类名和内置主题的源文件，可以复制来改</dd>
          <dt>overview.html</dt>
          <dd>“生成总览页”写出的预览，用浏览器打开</dd>
        </dl>
      </details>
    </section>
  );
}

/** A button that opens a panel under it; closes on a click outside or Esc. */
function Popover({ label, wide, children }: { label: string; wide?: boolean; children: (close: () => void) => ReactNode }) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const onDown = (e: PointerEvent) => {
      if (!root.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: globalThis.KeyboardEvent) => {
      if (e.key === 'Escape') setOpen(false);
    };
    window.addEventListener('pointerdown', onDown);
    window.addEventListener('keydown', onKey);
    return () => {
      window.removeEventListener('pointerdown', onDown);
      window.removeEventListener('keydown', onKey);
    };
  }, [open]);

  return (
    <div ref={root} className="umbra-popover">
      <button className={open ? 'umbra-button is-active' : 'umbra-button'} onClick={() => setOpen(o => !o)}>
        {label} <span className="umbra-popover-caret">▾</span>
      </button>
      {open && <div className={wide ? 'umbra-popover-panel is-wide' : 'umbra-popover-panel'}>{children(() => setOpen(false))}</div>}
    </div>
  );
}

/** Widgets with the same name (five separators) collapse into one row that selects them all by type. */
function groupTargets(widgets: CssTarget[]): { target: CssTarget; count: number }[] {
  const groups = new Map<string, { target: CssTarget; count: number }>();
  for (const w of widgets) {
    const key = `${w.type}\u0000${w.name}`;
    const g = groups.get(key);
    if (g) g.count++;
    else groups.set(key, { target: w, count: 1 });
  }
  return [...groups.values()];
}

function TargetButton({ target, count = 1, onInsert }: { target: CssTarget; count?: number; onInsert: (css: string) => void }) {
  const isBar = !target.type;
  const own = isBar
    ? target.id === 'main'
      ? '#Toolbar'
      : `[data-bar-id="${target.id}"]`
    : count > 1
      ? `[data-widget="${target.type}"]`
      : `[data-widget-id="${target.id}"]`;

  return (
    <div className="umbra-css-target">
      <button className="umbra-css-chip" title={own} onClick={() => onInsert(`${own} {\n  \n}`)}>
        {target.name}
        {count > 1 && <span className="umbra-css-chip-count">×{count}</span>}
      </button>
      {target.type && (
        <button
          className="umbra-css-chip is-type"
          title={`[data-widget="${target.type}"]`}
          onClick={() => onInsert(`[data-widget="${target.type}"] {\n  \n}`)}
        >
          {target.type}
        </button>
      )}
    </div>
  );
}
