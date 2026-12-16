import { useEffect, useState } from 'react';
import { Channels, Commands, widgetCommand, type WidgetEditorState } from '../bridge';
import { IconPickerDialog, type IconKind } from '../forms/IconPicker';
import { listen } from '../lib/dalamud-webview/core';
import { WindowShell } from '../components/WindowShell';
import { FormView } from '../forms/FormView';
import { useDalamudChannel } from '../lib/dalamud-webview/react';
import logo from '../../../images/logo.png';

/** Configuration of one toolbar widget instance (classic: VariablesEditorWindow). */
export function WidgetEditorView() {
  const state = useDalamudChannel<WidgetEditorState>(Channels.widgetEditor);
  const devPicker = useDevHooks();

  const footer = (
    // The clipboard can change while the window is open; ask C# again when the pointer reaches the buttons.
    <div className="umbra-widget-footer" onPointerEnter={() => void widgetCommand(Commands.widgetRefresh)}>
      <button className="umbra-button" onClick={() => void widgetCommand(Commands.widgetCopy)}>
        复制设置
      </button>
      <button className="umbra-button" disabled={!state?.canPaste} onClick={() => void widgetCommand(Commands.widgetPaste)}>
        粘贴设置
      </button>
      <span className="umbra-spacer" />
      <button className="umbra-button is-quiet" onClick={() => void widgetCommand(Commands.widgetOpenClassic)}>
        在经典编辑器中打开
      </button>
    </div>
  );

  return (
    <WindowShell title={state?.title ?? 'Umbra'} icon={logo} footer={footer}>
      {state ? <FormView key={state.formId} formId={state.formId} compact /> : <div className="umbra-muted umbra-loading">…</div>}
      {devPicker.kind && <IconPickerDialog kind={devPicker.kind} value={0} onPick={devPicker.close} onClose={devPicker.close} />}
    </WindowShell>
  );
}

/**
 * Development hooks driven from C# (/umbra-webui picker|scroll) so measurements are repeatable:
 * "dev.picker" opens an icon picker, "dev.scroll" scrolls the innermost visible list up and down at a fixed speed,
 * "dev.wheel" sends wheel notches to it at a fixed rate.
 */
function useDevHooks() {
  const [kind, setKind] = useState<IconKind>();

  useEffect(() => {
    const offPicker = listen<{ kind: IconKind }>('dev.picker', p => setKind(p.kind));
    const offScroll = listen<{ seconds: number; speed: number }>('dev.scroll', ({ seconds, speed }) => {
      const lists = document.querySelectorAll<HTMLElement>('.umbra-grid, .umbra-form-fields');
      const el = lists[lists.length - 1];
      if (!el) return;
      const end = performance.now() + seconds * 1000;
      let last = performance.now();
      let dir = 1;
      const step = (now: number) => {
        const max = el.scrollHeight - el.clientHeight;
        el.scrollTop += dir * speed * ((now - last) / 1000);
        last = now;
        if (el.scrollTop >= max - 1) dir = -1;
        else if (el.scrollTop <= 0) dir = 1;
        if (now < end) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    });
    // Wheel notches (100 px each, as Windows reports one) at a fixed rate, bouncing at the ends.
    const offWheel = listen<{ seconds: number; rate: number }>('dev.wheel', ({ seconds, rate }) => {
      const lists = document.querySelectorAll<HTMLElement>('.umbra-grid, .umbra-form-fields');
      const el = lists[lists.length - 1];
      if (!el) return;
      let dir = 1;
      const timer = setInterval(() => {
        const max = el.scrollHeight - el.clientHeight;
        if (el.scrollTop >= max - 1) dir = -1;
        else if (el.scrollTop <= 0) dir = 1;
        el.dispatchEvent(new WheelEvent('wheel', { deltaY: 100 * dir, bubbles: true, cancelable: true }));
      }, 1000 / rate);
      setTimeout(() => clearInterval(timer), seconds * 1000);
    });
    return () => {
      offPicker();
      offScroll();
      offWheel();
    };
  }, []);

  return { kind, close: () => setKind(undefined) };
}
