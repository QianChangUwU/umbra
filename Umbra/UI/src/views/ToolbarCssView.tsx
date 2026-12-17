import { useEffect, useRef, useState, type KeyboardEvent } from 'react';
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

  return (
    <div className="umbra-style">
      <ThemeCard />
      <h3 className="umbra-style-heading">工具栏 CSS</h3>
    <div className="umbra-css">
      <div className="umbra-css-main">
        <p className="umbra-form-page-description">
          只作用于新版工具栏，排在主题和 theme.css 之后，跟着当前配置文件保存。按 Ctrl+Enter 或点“应用”生效。
          {!state.live && <strong>　新版工具栏现在没开（常规 → 实验性设置 → 工具栏使用新版界面），开了才看得到效果。</strong>}
        </p>
        <textarea
          ref={editor}
          className="umbra-css-editor"
          value={text}
          spellCheck={false}
          placeholder={'/* 例如：*/\n#Toolbar > .bg {\n  background: rgba(0, 0, 0, 0.5);\n}'}
          onChange={e => setDraft(e.target.value)}
          onKeyDown={onKeyDown}
        />
        <div className="umbra-css-footer">
          <span className={tooLong || error ? 'umbra-css-status is-error' : 'umbra-css-status'}>
            {tooLong ? `超过 64 KB（${Math.ceil(text.length / 1024)} KB），不能保存` : error ?? (dirty ? '有未应用的修改' : '已应用')}
          </span>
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
        </div>
      </div>
      <aside className="umbra-css-side">
        <section>
          <h3>示例</h3>
          <p className="umbra-muted">点一下插入到光标处。</p>
          {SNIPPETS.map(s => (
            <button key={s.title} className="umbra-css-chip" title={s.css} onClick={() => insert(s.css)}>
              {s.title}
            </button>
          ))}
        </section>
        <section>
          <h3>工具栏</h3>
          {state.bars?.map(bar => (
            <TargetButton key={bar.id} target={bar} onInsert={insert} />
          ))}
        </section>
        <section>
          <h3>组件</h3>
          <p className="umbra-muted">点名字只选这一个，点类型选同类的全部。</p>
          {state.widgets?.map(w => (
            <TargetButton key={w.id} target={w} onInsert={insert} />
          ))}
        </section>
        <section>
          <h3>常用类名</h3>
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
        </section>
      </aside>
    </div>
    </div>
  );
}

interface ThemeKitState {
  folder?: string;
  themeFile?: string;
  overview?: string;
}

/** The WebUI theme, the theme files and the overview page (WebThemeFormSource.cs, WebUiThemeKit.cs). */
function ThemeCard() {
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
    <section className="umbra-style-theme">
      <h3 className="umbra-style-heading">主题</h3>
      <FormView formId={THEME_FORM} page="webtheme" compact />
      <div className="umbra-style-files">
        <p className="umbra-muted">
          叠加顺序：颜色主题 → 新版界面主题 → theme.css → 下面的工具栏 CSS，后面的覆盖前面的。自己的主题放进文件夹里的
          themes/，会出现在上面的列表里；theme.css 对所有新版窗口生效；template/ 里有全部变量、类名和内置主题的源文件。
          保存后都会自动生效。总览页把所有界面放在一页，用浏览器打开即可预览。
        </p>
        {kit?.folder && <code className="umbra-theme-kit-path">{kit.folder}</code>}
        <div className="umbra-theme-kit-buttons">
          <button className="umbra-button" onClick={() => void invoke(Commands.themeOpenFolder)}>
            打开文件夹
          </button>
          <button className="umbra-button" disabled={busy} onClick={exportOverview}>
            {busy ? '生成中…' : '生成总览页'}
          </button>
        </div>
        {result && <p className="umbra-muted">{result}</p>}
      </div>
    </section>
  );
}

function TargetButton({ target, onInsert }: { target: CssTarget; onInsert: (css: string) => void }) {
  const isBar = !target.type;
  const own = isBar
    ? target.id === 'main'
      ? '#Toolbar'
      : `[data-bar-id="${target.id}"]`
    : `[data-widget-id="${target.id}"]`;

  return (
    <div className="umbra-css-target">
      <button className="umbra-css-chip" title={own} onClick={() => onInsert(`${own} {\n  \n}`)}>
        {target.name}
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
