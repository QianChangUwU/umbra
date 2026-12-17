import { useEffect, useRef, useState } from 'react';
import { OWN_PALETTE, frameUrl, overview, type FrameParams } from './data';

const BACKDROPS = [
  { id: 'dark', label: '深色' },
  { id: 'light', label: '浅色' },
  { id: 'checker', label: '棋盘格' },
  { id: 'scene', label: '游戏画面色' },
] as const;

/** Every exported view on one page, each in its own frame (the views share channel names). */
export function Gallery() {
  const data = overview();
  const [palette, setPalette] = useState(() => (data ? (data.follow ? data.current : OWN_PALETTE) : OWN_PALETTE));
  const [backdrop, setBackdrop] = useState<string>('scene');
  const [theme, setTheme] = useState(() => data?.webTheme ?? '');

  if (!data) {
    return (
      <div className="ov-gallery">
        <h1>Umbra WebUI 总览</h1>
        <p>没有找到 overview-data.js。请在游戏里打开 Umbra 设置 → 工具栏样式 → “生成总览页”，然后重新打开这个文件。</p>
      </div>
    );
  }

  const popups = Object.entries(data.popups);
  const frame = (p: Omit<FrameParams, 'palette' | 'theme'>) => frameUrl({ ...p, palette, theme });

  return (
    <div className={`ov-gallery ov-backdrop-${backdrop}`}>
      <header className="ov-header">
        <div>
          <h1>Umbra WebUI 总览</h1>
          <p className="ov-muted">
            生成于 {data.created}。编辑同一文件夹里的 theme.css，保存后刷新本页即可预览；游戏里保存后自动生效。
            图标为导出时的快照，工具栏字体使用本机字体。
          </p>
        </div>
        <label>
          颜色主题
          <select value={palette} onChange={e => setPalette(e.target.value)}>
            {Object.keys(data.palettes).map(name => (
              <option key={name} value={name}>
                {name}
                {name === data.current ? '（当前）' : ''}
              </option>
            ))}
            <option value={OWN_PALETTE}>不跟随：WebUI 默认配色</option>
          </select>
        </label>
        <label>
          WebUI 主题
          <select value={theme} onChange={e => setTheme(e.target.value)}>
            <option value="">无</option>
            {Object.entries(data.webThemes ?? {}).map(([id, t]) => (
              <option key={id} value={id}>
                {t.name}
                {id === data.webTheme ? '（当前）' : ''}
              </option>
            ))}
          </select>
        </label>
        <label>
          背景
          <select value={backdrop} onChange={e => setBackdrop(e.target.value)}>
            {BACKDROPS.map(b => (
              <option key={b.id} value={b.id}>
                {b.label}
              </option>
            ))}
          </select>
        </label>
      </header>

      <section>
        <h2>工具栏</h2>
        {data.toolbar['toolbar.live'] ? (
          <Frame src={frame({ view: 'toolbar', sample: '' })} className="ov-frame-toolbar" />
        ) : (
          <p className="ov-muted">导出时新版工具栏没有开启。</p>
        )}
      </section>

      <section>
        <h2>弹出层</h2>
        <div className="ov-popups">
          {popups.length === 0 && <p className="ov-muted">没有带新版界面的弹出层。</p>}
          {popups.map(([key, p]) => (
            <figure key={key} className="ov-popup">
              <figcaption>{p.title}</figcaption>
              <Frame src={frame({ view: 'popup', sample: key })} className="ov-frame-popup" autoSize />
            </figure>
          ))}
        </div>
      </section>

      <section>
        <h2>设置窗口</h2>
        <Frame src={frame({ view: 'settings', sample: '' })} className="ov-frame-settings" />
      </section>
    </div>
  );
}

/** A view frame; autoSize follows the size the popup page reports (popup.size). */
function Frame({ src, className, autoSize }: { src: string; className: string; autoSize?: boolean }) {
  const ref = useRef<HTMLIFrameElement>(null);
  const [size, setSize] = useState<{ width: number; height: number } | null>(null);

  useEffect(() => {
    if (!autoSize) return;
    const onMessage = (e: MessageEvent) => {
      if (e.source !== ref.current?.contentWindow || e.data?.umbraOverview !== 'size') return;
      setSize({ width: Math.ceil(e.data.width), height: Math.ceil(e.data.height) });
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, [autoSize]);

  return <iframe ref={ref} src={src} className={className} style={size ?? undefined} title={className} />;
}
