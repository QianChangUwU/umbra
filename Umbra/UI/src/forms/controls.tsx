import type React from 'react';
import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { FormOption } from './types';

export function Toggle({ value, onChange }: { value: boolean; onChange: (v: boolean) => void }) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={value}
      className={'umbra-toggle' + (value ? ' is-on' : '')}
      onClick={() => onChange(!value)}
    >
      <span className="umbra-toggle-knob" />
    </button>
  );
}

/**
 * Custom dropdown: offscreen CEF has no native <select> popup, so the list is drawn by the page,
 * positioned against the viewport so scrolling containers do not clip it.
 */
export function Select({ value, options, onChange }: { value: string; options: FormOption[]; onChange: (v: string) => void }) {
  const [open, setOpen] = useState(false);
  const [rect, setRect] = useState<DOMRect>();
  const buttonRef = useRef<HTMLButtonElement>(null);

  useLayoutEffect(() => {
    if (open) setRect(buttonRef.current?.getBoundingClientRect());
  }, [open]);

  useEffect(() => {
    if (!open) return;
    const close = (e: Event) => {
      if (!(e.target as Element).closest?.('.umbra-select-list')) setOpen(false);
    };
    window.addEventListener('mousedown', close);
    window.addEventListener('wheel', close, { passive: true });
    return () => {
      window.removeEventListener('mousedown', close);
      window.removeEventListener('wheel', close);
    };
  }, [open]);

  const current = options.find(o => o.value === value);
  const below = rect ? window.innerHeight - rect.bottom : 0;
  const listHeight = Math.min(options.length * 30 + 8, 280);
  const top = rect ? (below >= listHeight || below > rect.top ? rect.bottom + 2 : rect.top - listHeight - 2) : 0;

  return (
    <>
      <button ref={buttonRef} type="button" className="umbra-select" onClick={() => setOpen(o => !o)}>
        <span>{current?.label ?? value}</span>
        <span className="umbra-select-caret">▾</span>
      </button>
      {open && rect && (
        <div className="umbra-select-list" style={{ left: rect.left, top, width: Math.max(rect.width, 160), maxHeight: listHeight }}>
          {options.map(o => (
            <div
              key={o.value}
              className={'umbra-select-option' + (o.value === value ? ' is-selected' : '')}
              onMouseDown={e => {
                e.preventDefault();
                setOpen(false);
                if (o.value !== value) onChange(o.value);
              }}
            >
              {o.label}
            </div>
          ))}
        </div>
      )}
    </>
  );
}

interface NumberProps {
  value: number;
  /** Absent: unbounded on that side. */
  min?: number;
  max?: number;
  step?: number;
  integer: boolean;
  onChange: (v: number) => void;
}

/**
 * Slider plus an editable number. Typing commits on Enter or blur; the slider commits on release, because
 * some settings restart Umbra on every change.
 */
/** Above this many steps a slider is too coarse to be useful, so only the number input is shown. */
const MAX_SLIDER_STEPS = 10000;

export function NumberField({ value, min, max, step, integer, onChange }: NumberProps) {
  const s = step ?? (integer ? 1 : 0.01);
  const lo = min ?? -Infinity;
  const hi = max ?? Infinity;
  const slider = Number.isFinite(lo) && Number.isFinite(hi) && (hi - lo) / s <= MAX_SLIDER_STEPS;
  const [text, setText] = useState(format(value));
  const [editing, setEditing] = useState(false);
  const [sliding, setSliding] = useState<number>();

  useEffect(() => {
    if (!editing) setText(format(value));
  }, [value, editing]);

  function format(v: number) {
    return integer ? String(Math.round(v)) : String(Number(v.toFixed(3)));
  }

  function endSlide() {
    if (sliding === undefined) return;
    if (sliding !== value) onChange(sliding);
    setSliding(undefined);
  }

  function commit(raw: string) {
    const n = Number(raw);
    if (Number.isFinite(n)) {
      const clamped = Math.min(hi, Math.max(lo, integer ? Math.round(n) : n));
      if (clamped !== value) onChange(clamped);
      setText(format(clamped));
    } else {
      setText(format(value));
    }
  }

  return (
    <div className="umbra-number">
      {slider && (
      <input
        type="range"
        className="umbra-slider"
        style={{ '--fill': `${(((sliding ?? value) - lo) / (hi - lo)) * 100}%` } as React.CSSProperties}
        min={min}
        max={max}
        step={s}
        value={sliding ?? value}
        onChange={e => {
          const v = Number(e.target.value);
          setSliding(v);
          setText(format(v));
        }}
        onPointerUp={() => endSlide()}
        onKeyUp={() => endSlide()}
        onBlur={() => endSlide()}
      />
      )}
      <input
        type="text"
        inputMode="decimal"
        className="umbra-input umbra-number-input"
        value={text}
        onFocus={() => setEditing(true)}
        onChange={e => setText(e.target.value)}
        onBlur={e => {
          setEditing(false);
          commit(e.target.value);
        }}
        onKeyDown={e => {
          if (e.key === 'Enter') (e.target as HTMLInputElement).blur();
          if (e.key === 'Escape') {
            setText(format(value));
            setEditing(false);
          }
        }}
      />
    </div>
  );
}
