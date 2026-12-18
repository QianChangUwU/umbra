import { Fragment, useEffect, useRef, useState, type KeyboardEvent, type PointerEvent, type WheelEvent } from 'react';
import { clickPopupItem, setPopupValue, type VolumeChannel, type VolumeContent } from '../bridge';
import { PopupIcon } from './PopupIcon';

/** FontAwesome Pen. */
const PenIcon = 0xf304;

/** The volume mixer popup (classic: VolumeWidgetPopup, popup_volume.xml). */
export function VolumeView({ seq, content }: { seq: number; content: VolumeContent }) {
  return (
    <div className="umbra-vol">
      {content.presets.length > 0 && (
        <div className="umbra-vol-preset-bar">
          <div className="umbra-vol-presets">
            {content.presets.map((p, i) => (
              <div
                key={p.id}
                role="button"
                aria-label={`preset ${i + 1}`}
                className={`umbra-vol-preset${p.active ? '' : ' is-inactive'}`}
                onClick={() => void clickPopupItem(seq, `preset:${p.id}`)}
              >
                <PopupIcon icon={{ kind: 'gameIcon', value: p.icon }} size={38} />
              </div>
            ))}
          </div>
          {content.presetName != null && <PresetInfo seq={seq} name={content.presetName} renameLabel={content.renameLabel} />}
        </div>
      )}
      <div className="umbra-vol-channels">
        {content.channels.map(c => (
          <Fragment key={c.id}>
            <Channel seq={seq} channel={c} step={content.step} />
            {c.separated && <div className="umbra-vol-separator" />}
          </Fragment>
        ))}
      </div>
      {content.options && (
        <div className="umbra-vol-options">
          {content.options.map(o => (
            <div
              key={o.id}
              role="button"
              aria-label={o.label}
              className={`umbra-vol-option${o.value ? ' is-on' : ''}`}
              onClick={() => void setPopupValue(seq, `opt:${o.id}`, !o.value)}
            >
              <span className="umbra-vol-check" />
              <span className="umbra-vol-option-text">
                <span>{o.label}</span>
                {o.description && <span className="umbra-vol-option-desc">{o.description}</span>}
              </span>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

function PresetInfo({ seq, name, renameLabel }: { seq: number; name: string; renameLabel: string }) {
  const [editing, setEditing] = useState<string | null>(null);

  const commit = () => {
    if (editing != null && editing.trim() && editing.trim() !== name) void setPopupValue(seq, 'rename', editing.trim());
    setEditing(null);
  };

  const onKey = (e: KeyboardEvent) => {
    e.stopPropagation();
    if (e.key === 'Enter') commit();
    else if (e.key === 'Escape') setEditing(null);
  };

  return (
    <div className="umbra-vol-preset-info">
      {editing == null ? (
        <>
          <div className="umbra-vol-preset-name">{name}</div>
          <div role="button" className="umbra-vol-rename" onClick={() => setEditing(name)}>
            <PopupIcon icon={{ kind: 'faIcon', value: PenIcon }} size={14} />
            <span>{renameLabel}</span>
          </div>
        </>
      ) : (
        <input
          className="umbra-input umbra-vol-rename-input"
          autoFocus
          maxLength={64}
          value={editing}
          onChange={e => setEditing(e.target.value)}
          onKeyDown={onKey}
          onBlur={commit}
        />
      )}
    </div>
  );
}

function Channel({ seq, channel, step }: { seq: number; channel: VolumeChannel; step: number }) {
  const [shown, setShown] = useState<number | null>(null);
  const value = shown ?? channel.value;

  return (
    <div className="umbra-vol-channel">
      <div className="umbra-vol-name">{channel.name}</div>
      <div className="umbra-vol-value">{value}%</div>
      <VerticalSlider
        label={`${channel.name} volume`}
        value={channel.value}
        step={step}
        onShown={setShown}
        onChange={v => void setPopupValue(seq, `vol:${channel.id}`, v)}
      />
      <div className="umbra-vol-buttons">
        <div role="button" aria-label={`${channel.name} mute`} className="umbra-vol-button" onClick={() => void clickPopupItem(seq, `mute:${channel.id}`)}>
          <PopupIcon icon={{ kind: 'faIcon', value: channel.muteIcon }} size={18} />
        </div>
        <div
          role="button"
          aria-label={`${channel.name} background`}
          data-tip={channel.bgTooltip}
          className="umbra-vol-button"
          onClick={() => void clickPopupItem(seq, `bg:${channel.id}`)}
        >
          <PopupIcon icon={{ kind: 'faIcon', value: channel.bgIcon }} size={18} />
        </div>
      </div>
    </div>
  );
}

const ThumbHeight = 12;

/**
 * 0–100 vertical slider. While dragging (and until the game reports the dragged value back) it shows the local
 * value, so the 100 ms snapshots never pull the thumb back.
 */
function VerticalSlider({ label, value, step, onChange, onShown }: { label: string; value: number; step: number; onChange: (v: number) => void; onShown: (v: number | null) => void }) {
  const ref = useRef<HTMLDivElement>(null);
  const dragging = useRef(false);
  const last = useRef<number | null>(null);
  const [local, setLocal] = useState<number | null>(null);
  const shown = local ?? value;

  useEffect(() => onShown(local), [local, onShown]);

  // Drop the local value once the game has it (or after a moment, if it never arrives).
  useEffect(() => {
    if (local == null || dragging.current) return;
    if (value === local) {
      setLocal(null);
      return;
    }
    const t = setTimeout(() => setLocal(null), 600);
    return () => clearTimeout(t);
  }, [value, local]);

  const snap = (v: number) => Math.max(0, Math.min(100, Math.round(v / step) * step));

  const fromPointer = (clientY: number) => {
    const r = ref.current!.getBoundingClientRect();
    const t = 1 - (clientY - r.top - ThumbHeight / 2) / (r.height - ThumbHeight);
    return snap(t * 100);
  };

  const set = (v: number) => {
    setLocal(v);
    if (last.current !== v) {
      last.current = v;
      onChange(v);
    }
  };

  const onDown = (e: PointerEvent) => {
    if (e.button !== 0) return;
    try {
      e.currentTarget.setPointerCapture(e.pointerId);
    } catch {
      // Synthetic pointers (the dev driver) cannot be captured.
    }
    dragging.current = true;
    last.current = value;
    set(fromPointer(e.clientY));
  };

  const onMove = (e: PointerEvent) => dragging.current && set(fromPointer(e.clientY));

  const onUp = (e: PointerEvent) => {
    if (!dragging.current) return;
    dragging.current = false;
    try {
      e.currentTarget.releasePointerCapture(e.pointerId);
    } catch {
      // Not captured.
    }
    setLocal(l => (l === value ? null : l));
  };

  const onWheel = (e: WheelEvent) => {
    last.current = shown;
    set(snap(shown + (e.deltaY < 0 ? step : -step)));
  };

  return (
    <div
      ref={ref}
      className="umbra-vol-slider"
      role="slider"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={shown}
      onPointerDown={onDown}
      onPointerMove={onMove}
      onPointerUp={onUp}
      onPointerCancel={onUp}
      onWheel={onWheel}
    >
      <div className="umbra-vol-track">
        <div className="umbra-vol-fill" style={{ height: `${shown}%` }} />
      </div>
      <div className="umbra-vol-thumb" style={{ bottom: `calc((100% - ${ThumbHeight}px) * ${shown / 100})` }} />
    </div>
  );
}
