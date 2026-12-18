import { invoke, listen } from './dalamud-webview/core';

/**
 * Development driver: lets C# (/umbra-webui do ...) click and type inside the page without the mouse, so tests are
 * not cancelled by the user's own pointer and do not depend on window position. Results go back to the game chat
 * through the "dev.report" command. Only reacts to events C# emits; never runs arbitrary code.
 */
type DevAction =
  | { verb: 'click' | 'rclick'; text: string; nth?: number }
  | { verb: 'field'; text: string }
  | { verb: 'drag'; text: string }
  | { verb: 'slide'; text: string }
  | { verb: 'type'; text: string; enter?: boolean }
  | { verb: 'probe'; text: string }
  | { verb: 'hover'; text: string }
  | { verb: 'dump' };

const report = (ok: boolean, message: string) => void invoke('dev.report', { ok, message });

const visible = (el: Element) => {
  const r = el.getBoundingClientRect();
  return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== 'hidden';
};

/** Accessible label (icon-only buttons) followed by the text. */
const label = (el: Element) => `${el.getAttribute('aria-label') ?? ''} ${el.textContent ?? ''}`.replace(/\s+/g, ' ').trim();

/** Clickable elements, topmost layer last (dialogs come after the page in DOM order). */
function clickables(): HTMLElement[] {
  return [...document.querySelectorAll<HTMLElement>('button, [role="button"], [role="tab"], [role="option"], a, li, label, .umbra-select-option, .umbra-clickable, [data-clickable]')].filter(
    visible,
  );
}

function findByText(text: string, nth?: number): HTMLElement | undefined {
  // "Row > Button": the button inside the toolbar row / form row whose text contains "Row".
  const scoped = text.split(' > ');
  if (scoped.length === 2) {
    const rows = [...document.querySelectorAll<HTMLElement>('[data-widget-id], .umbra-field, [data-location]')].filter(visible);
    // Innermost matches only: a column also contains its rows' text.
    const hits = rows.filter(r => label(r).includes(scoped[0].trim()));
    const row = hits.filter(r => !hits.some(o => o !== r && r.contains(o)))[nth ?? 0];
    if (!row) return undefined;
    const inside = [...row.querySelectorAll<HTMLElement>('button')].filter(b => (label(b) || b.title) === scoped[1].trim());
    return inside[0];
  }
  const all = clickables();
  let hits = all.filter(el => label(el) === text);
  if (hits.length === 0) hits = all.filter(el => label(el).includes(text));
  // Prefer the innermost match (a button inside a matching list item, not the item).
  hits = hits.filter(el => !hits.some(other => other !== el && el.contains(other)));
  if (hits.length === 0) return undefined;
  return nth === undefined ? hits[hits.length - 1] : hits[nth];
}

function press(el: HTMLElement) {
  el.scrollIntoView({ block: 'nearest' });
  const r = el.getBoundingClientRect();
  const init = { bubbles: true, cancelable: true, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2, button: 0 };
  el.dispatchEvent(new PointerEvent('pointerdown', { ...init, pointerId: 1, isPrimary: true }));
  el.dispatchEvent(new MouseEvent('mousedown', init));
  el.dispatchEvent(new PointerEvent('pointerup', { ...init, pointerId: 1, isPrimary: true }));
  el.dispatchEvent(new MouseEvent('mouseup', init));
  el.click();
}

function click(text: string, nth?: number) {
  const el = findByText(text, nth);
  if (!el) return report(false, `click: no element with text "${text}"`);
  el.closest<HTMLElement>('.umbra-toolbar-item')?.classList.add('is-hover'); // Buttons only show on hover.
  press(el);
  report(true, `clicked <${el.tagName.toLowerCase()}> "${label(el).slice(0, 40)}"`);
}

/** "label|value": drags the vertical slider labelled `label` to `value` (0–100) with pointer events. */
function slide(spec: string) {
  const [text, raw] = spec.split('|').map(t => t.trim());
  const el = [...document.querySelectorAll<HTMLElement>('[role="slider"]')].find(s => (s.getAttribute('aria-label') ?? '').includes(text));
  if (!el) return report(false, `slide: no slider "${text}"`);
  const value = Math.max(0, Math.min(100, Number(raw)));
  const r = el.getBoundingClientRect();
  const thumb = 12;
  const p = { x: r.left + r.width / 2, y: r.top + thumb / 2 + (1 - value / 100) * (r.height - thumb) };
  const ev = (type: string) => new PointerEvent(type, { bubbles: true, cancelable: true, clientX: p.x, clientY: p.y, button: 0, pointerId: 1, isPrimary: true });
  el.dispatchEvent(ev('pointerdown'));
  el.dispatchEvent(ev('pointermove'));
  el.dispatchEvent(ev('pointerup'));
  report(true, `slid "${text}" to ${value}`);
}

/** Right click: fires contextmenu on the element (popup context menus). */
function rclick(text: string, nth?: number) {
  const el = findByText(text, nth);
  if (!el) return report(false, `rclick: no element with text "${text}"`);
  const r = el.getBoundingClientRect();
  el.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2, button: 2 }));
  report(true, `right-clicked <${el.tagName.toLowerCase()}> "${label(el).slice(0, 40)}"`);
}

/** Clicks the first control (button or input) of the form row whose label is `text`; focuses it if it is an input. */
function field(text: string) {
  const row = [...document.querySelectorAll<HTMLElement>('.umbra-field')]
    .filter(visible)
    .find(r => label(r.querySelector('.umbra-field-label') ?? r).startsWith(text));
  const control = row?.querySelector<HTMLElement>('.umbra-field-control button, .umbra-field-control input, .umbra-field-control select');
  if (!control) return report(false, `field: no control for "${text}"`);
  control.scrollIntoView({ block: 'nearest' });
  if (control instanceof HTMLInputElement) control.focus();
  else press(control);
  report(true, `field "${text}": ${control.tagName.toLowerCase()}${control.title ? ` (${control.title})` : ''}`);
}

/** Sets the focused input (React-aware), then optionally presses Enter. */
function type(text: string, enter?: boolean) {
  // The focused input, else the last visible text input (a popover's input comes last in the DOM).
  let el: Element | null = document.activeElement;
  if (!(el instanceof HTMLInputElement || el instanceof HTMLTextAreaElement)) {
    const inputs = [...document.querySelectorAll<HTMLInputElement>('input:not([type=range]):not([type=checkbox])')].filter(visible);
    el = inputs[inputs.length - 1] ?? null;
    if (!(el instanceof HTMLInputElement)) return report(false, 'type: no input');
    el.focus();
  }
  const setter = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el), 'value')!.set!;
  setter.call(el, text);
  el.dispatchEvent(new Event('input', { bubbles: true }));
  if (enter) {
    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    (el as HTMLElement).blur();
  }
  report(true, `typed "${text}"${enter ? ' + Enter' : ''}`);
}

/** Lists what is on screen: the selected nav items and every visible button. */
function dump() {
  const selected = [...document.querySelectorAll('.is-active, .is-selected, [aria-selected="true"]')].filter(visible).map(label);
  const buttons = [...document.querySelectorAll<HTMLButtonElement>('button')]
    .filter(visible)
    .map(b => label(b) || b.title)
    .filter(Boolean);
  const heading = [...document.querySelectorAll('.umbra-form-page-description, .umbra-field-label')]
    .filter(visible)
    .slice(0, 6)
    .map(label);
  const columns = [...document.querySelectorAll<HTMLElement>('[data-location]')]
    .filter(visible)
    .map(c => `${c.dataset.location}: ${[...c.querySelectorAll('[data-widget-id] .umbra-toolbar-item-name')].map(label).join(', ')}`);
  report(
    true,
    `selected=[${selected.join(' | ')}] buttons=[${buttons.join(' | ')}] fields=[${heading.join(' | ')}]` +
      (columns.length ? ` columns={ ${columns.join(' ; ')} }` : ''),
  );
}

/**
 * "drag A|B": drags the element with text A (a [data-widget-id] row) onto element B, landing above it; if B is a
 * column name ([data-location] header), lands at the end of that column. Real pointer events, so it goes
 * through the same code as a mouse drag.
 */
function drag(spec: string) {
  const [a, b] = spec.split('|').map(t => t.trim());
  const rows = [...document.querySelectorAll<HTMLElement>('[data-widget-id]')].filter(visible);
  const source = rows.find(el => label(el).includes(a));
  if (!source) return report(false, `drag: no row "${a}"`);

  let to: { x: number; y: number } | undefined;
  const targetRow = rows.find(el => el !== source && label(el).includes(b));
  if (targetRow) {
    const r = targetRow.getBoundingClientRect();
    to = { x: r.left + r.width / 2, y: r.top + 2 };
  } else {
    const column = [...document.querySelectorAll<HTMLElement>('[data-location]')].find(c => label(c.querySelector('header') ?? c).startsWith(b));
    const list = column?.querySelector<HTMLElement>('.umbra-toolbar-list');
    if (list) {
      const r = list.getBoundingClientRect();
      to = { x: r.left + r.width / 2, y: r.bottom - 4 };
    }
  }
  if (!to) return report(false, `drag: no target "${b}"`);

  const r = source.getBoundingClientRect();
  const from = { x: r.left + 12, y: r.top + r.height / 2 };
  const ev = (type: string, p: { x: number; y: number }) =>
    new PointerEvent(type, { bubbles: true, cancelable: true, clientX: p.x, clientY: p.y, button: 0, pointerId: 1, isPrimary: true });

  source.dispatchEvent(ev('pointerdown', from));
  for (let i = 1; i <= 8; i++) {
    const p = { x: from.x + ((to.x - from.x) * i) / 8, y: from.y + ((to.y - from.y) * i) / 8 };
    window.dispatchEvent(ev('pointermove', p));
  }
  // Let React render the drop target before releasing.
  setTimeout(() => {
    window.dispatchEvent(ev('pointerup', to!));
    report(true, `dragged "${label(source).slice(0, 30)}" -> "${b}"`);
  }, 50);
}

/**
 * "hover <selector>": moves the pointer onto the first element matching the CSS selector (its centre), firing
 * mouseover/mouseenter like a real pointer, so delayed hovers and tooltips run. "hover" alone leaves it.
 */
let hovered: HTMLElement | null = null;
function hover(selector: string) {
  const leave = () => {
    if (!hovered) return;
    hovered.dispatchEvent(new MouseEvent('mouseout', { bubbles: true, relatedTarget: document.body }));
    hovered.dispatchEvent(new MouseEvent('mouseleave', { bubbles: false }));
    hovered = null;
  };
  leave();
  if (!selector) return report(true, 'hover: left');
  const el = document.querySelector<HTMLElement>(selector);
  if (!el) return report(false, `hover: nothing matches "${selector}"`);
  const r = el.getBoundingClientRect();
  const init = { bubbles: true, cancelable: true, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2, relatedTarget: document.body };
  el.dispatchEvent(new MouseEvent('mouseover', init));
  el.dispatchEvent(new MouseEvent('mouseenter', { ...init, bubbles: false }));
  hovered = el;
  report(true, `hover: ${selector} at ${Math.round(init.clientX)},${Math.round(init.clientY)}`);
}

/** Size and the computed styles that decide visibility, for every element matching a CSS selector (max 6). */
function probe(selector: string) {
  const els = [...document.querySelectorAll<HTMLElement>(selector)].slice(0, 6);
  if (els.length === 0) return report(false, `probe: nothing matches "${selector}"`);
  report(
    true,
    `probe ${selector}: ` +
      els
        .map(el => {
          const r = el.getBoundingClientRect();
          const c = getComputedStyle(el);
          return `[${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}x${Math.round(r.height)} display=${c.display} vis=${c.visibility} op=${c.opacity} pe=${c.pointerEvents} color=${c.color} bg=${c.backgroundColor} bgi=${c.backgroundImage.slice(0, 160)} children=${el.childElementCount}]`;
        })
        .join(' '),
  );
}

export function installDevDriver() {
  listen<DevAction>('dev.do', a => {
    try {
      if (a.verb === 'click') click(a.text, a.nth);
      else if (a.verb === 'rclick') rclick(a.text, a.nth);
      else if (a.verb === 'slide') slide(a.text);
      else if (a.verb === 'type') type(a.text, a.enter);
      else if (a.verb === 'field') field(a.text);
      else if (a.verb === 'drag') drag(a.text);
      else if (a.verb === 'probe') probe(a.text);
      else if (a.verb === 'hover') hover(a.text);
      else dump();
    } catch (e) {
      report(false, `${a.verb}: ${String(e)}`);
    }
  });
}
