import { useEffect, useLayoutEffect, useRef, useState, type PointerEvent as ReactPointerEvent, type Ref } from 'react';

// Umbra stores colors as ImGui does: uint 0xAABBGGRR (red in the low byte).

interface Rgba {
  r: number;
  g: number;
  b: number;
  a: number;
}

interface Hsva {
  h: number;
  s: number;
  v: number;
  a: number;
}

export const fromAbgr = (v: number): Rgba => ({ r: v & 0xff, g: (v >>> 8) & 0xff, b: (v >>> 16) & 0xff, a: (v >>> 24) & 0xff });
export const toAbgr = ({ r, g, b, a }: Rgba) => ((a << 24) | (b << 16) | (g << 8) | r) >>> 0;
const hex2 = (n: number) => n.toString(16).padStart(2, '0');
export const toHex = (c: Rgba) => `#${hex2(c.r)}${hex2(c.g)}${hex2(c.b)}${hex2(c.a)}`.toUpperCase();
export const toCss = (c: Rgba) => `rgba(${c.r}, ${c.g}, ${c.b}, ${(c.a / 255).toFixed(3)})`;

function parseHex(text: string): Rgba | undefined {
  const m = /^#?([0-9a-f]{6})([0-9a-f]{2})?$/i.exec(text.trim());
  if (!m) return undefined;
  const n = parseInt(m[1], 16);
  return { r: (n >> 16) & 0xff, g: (n >> 8) & 0xff, b: n & 0xff, a: m[2] ? parseInt(m[2], 16) : 255 };
}

function toHsva({ r, g, b, a }: Rgba): Hsva {
  const [rf, gf, bf] = [r / 255, g / 255, b / 255];
  const max = Math.max(rf, gf, bf);
  const d = max - Math.min(rf, gf, bf);
  let h = 0;
  if (d) {
    if (max === rf) h = ((gf - bf) / d) % 6;
    else if (max === gf) h = (bf - rf) / d + 2;
    else h = (rf - gf) / d + 4;
    h = (h * 60 + 360) % 360;
  }
  return { h, s: max ? d / max : 0, v: max, a };
}

function fromHsva({ h, s, v, a }: Hsva): Rgba {
  const f = (n: number) => {
    const k = (n + h / 60) % 6;
    return Math.round(255 * (v - v * s * Math.max(0, Math.min(k, 4 - k, 1))));
  };
  return { r: f(5), g: f(3), b: f(1), a: Math.round(a) };
}

/**
 * Swatch that opens a picker (saturation/value area, hue and alpha bars, hex input). Dragging previews locally;
 * the value is sent when the pointer is released or the hex is entered, to avoid flooding the widget with updates.
 */
export function ColorField({ value, onChange }: { value: number; onChange: (v: number) => void }) {
  const [open, setOpen] = useState(false);
  const [rect, setRect] = useState<DOMRect>();
  const [hsva, setHsva] = useState<Hsva>(() => toHsva(fromAbgr(value)));
  const [hexText, setHexText] = useState(() => toHex(fromAbgr(value)));
  const dragging = useRef(false);
  const buttonRef = useRef<HTMLButtonElement>(null);

  // Follow pushes from C# unless the user is mid-drag.
  useEffect(() => {
    if (dragging.current) return;
    setHsva(toHsva(fromAbgr(value)));
    setHexText(toHex(fromAbgr(value)));
  }, [value]);

  useLayoutEffect(() => {
    if (open) setRect(buttonRef.current?.getBoundingClientRect());
  }, [open]);

  useEffect(() => {
    if (!open) return;
    const close = (e: Event) => {
      if (!(e.target as Element).closest?.('.umbra-color-popover, .umbra-color-swatch')) setOpen(false);
    };
    window.addEventListener('mousedown', close);
    return () => window.removeEventListener('mousedown', close);
  }, [open]);

  const rgba = fromHsva(hsva);

  function update(next: Hsva) {
    setHsva(next);
    setHexText(toHex(fromHsva(next)));
  }

  function commit(next: Hsva = hsva) {
    const abgr = toAbgr(fromHsva(next));
    if (abgr !== value) onChange(abgr);
  }

  /** Pointer capture on an area; `apply` maps the 0..1 position to a new color. */
  function dragHandlers(apply: (x: number, y: number) => Hsva) {
    const move = (e: ReactPointerEvent<HTMLDivElement>) => {
      const r = e.currentTarget.getBoundingClientRect();
      const x = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width));
      const y = Math.min(1, Math.max(0, (e.clientY - r.top) / r.height));
      const next = apply(x, y);
      update(next);
      return next;
    };
    return {
      onPointerDown: (e: ReactPointerEvent<HTMLDivElement>) => {
        dragging.current = true;
        e.currentTarget.setPointerCapture(e.pointerId);
        move(e);
      },
      onPointerMove: (e: ReactPointerEvent<HTMLDivElement>) => {
        if (dragging.current) move(e);
      },
      onPointerUp: (e: ReactPointerEvent<HTMLDivElement>) => {
        if (!dragging.current) return;
        dragging.current = false;
        commit(move(e));
      },
    };
  }

  const popW = 236;
  const popH = 262;
  const left = rect ? Math.min(window.innerWidth - popW - 8, Math.max(8, rect.right - popW)) : 0;
  const top = rect ? (window.innerHeight - rect.bottom >= popH + 4 ? rect.bottom + 4 : Math.max(8, rect.top - popH - 4)) : 0;
  const hueCss = `hsl(${hsva.h}, 100%, 50%)`;
  const opaque = toCss({ ...rgba, a: 255 });

  return (
    <>
      <button
        ref={buttonRef}
        type="button"
        className="umbra-color-swatch"
        title={toHex(fromAbgr(value))}
        onClick={() => setOpen(o => !o)}
      >
        <span style={{ background: toCss(fromAbgr(value)) }} />
      </button>
      {open && rect && (
        <div className="umbra-color-popover" style={{ left, top, width: popW }}>
          <div className="umbra-color-sv" style={{ background: hueCss }} {...dragHandlers((x, y) => ({ ...hsva, s: x, v: 1 - y }))}>
            <div className="umbra-color-sv-white" />
            <div className="umbra-color-sv-black" />
            <div className="umbra-color-thumb" style={{ left: `${hsva.s * 100}%`, top: `${(1 - hsva.v) * 100}%` }} />
          </div>
          <div className="umbra-color-bar umbra-color-hue" {...dragHandlers(x => ({ ...hsva, h: x * 359.9 }))}>
            <div className="umbra-color-bar-thumb" style={{ left: `${(hsva.h / 360) * 100}%` }} />
          </div>
          <div className="umbra-color-bar umbra-color-alpha" {...dragHandlers(x => ({ ...hsva, a: x * 255 }))}>
            <div className="umbra-color-alpha-fill" style={{ background: `linear-gradient(to right, transparent, ${opaque})` }} />
            <div className="umbra-color-bar-thumb" style={{ left: `${(hsva.a / 255) * 100}%` }} />
          </div>
          <div className="umbra-color-row">
            <span className="umbra-color-preview">
              <span style={{ background: toCss(rgba) }} />
            </span>
            <input
              className="umbra-input umbra-color-hex"
              value={hexText}
              spellCheck={false}
              onChange={e => setHexText(e.target.value)}
              onBlur={() => {
                const parsed = parseHex(hexText);
                if (!parsed) return setHexText(toHex(rgba));
                const next = toHsva(parsed);
                update(next);
                commit(next);
              }}
              onKeyDown={e => {
                if (e.key === 'Enter') (e.target as HTMLInputElement).blur();
              }}
            />
          </div>
        </div>
      )}
    </>
  );
}

/** Single-line text; commits on Enter or blur. */
export function TextField({
  value,
  maxLength,
  onChange,
  inputRef,
}: {
  value: string;
  maxLength?: number;
  onChange: (v: string) => void;
  /** The input element, e.g. to insert at its cursor (inputs keep their selection after losing focus). */
  inputRef?: Ref<HTMLInputElement>;
}) {
  const [text, setText] = useState(value);
  const [editing, setEditing] = useState(false);
  const cancelled = useRef(false);

  useEffect(() => {
    if (!editing) setText(value);
  }, [value, editing]);

  return (
    <input
      ref={inputRef}
      className="umbra-input umbra-text-input"
      value={text}
      maxLength={maxLength}
      spellCheck={false}
      onFocus={() => setEditing(true)}
      onChange={e => setText(e.target.value)}
      onBlur={() => {
        setEditing(false);
        if (cancelled.current) {
          cancelled.current = false;
          setText(value);
        } else if (text !== value) {
          onChange(text);
        }
      }}
      onKeyDown={e => {
        if (e.key === 'Enter') (e.target as HTMLInputElement).blur();
        if (e.key === 'Escape') {
          cancelled.current = true;
          (e.target as HTMLInputElement).blur();
        }
      }}
    />
  );
}
