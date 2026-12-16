/**
 * Mouse-wheel scrolling without Chromium's smooth-scroll animation.
 *
 * Every frame the page paints is composited by CEF and copied into the game, and that work competes with the
 * game for the GPU. Chromium animates one wheel notch over ~23 frames (measured in game); jumping straight to
 * the new position costs one frame, as Umbra's classic ImGui windows do. Scrollbar dragging and keyboard
 * scrolling are left to Chromium.
 */
export function installDirectWheel(): void {
  window.addEventListener('wheel', onWheel, { passive: false, capture: true });
}

function onWheel(e: WheelEvent): void {
  if (e.ctrlKey || e.defaultPrevented) return;

  const vertical = Math.abs(e.deltaY) >= Math.abs(e.deltaX);
  const delta = vertical ? e.deltaY : e.deltaX;
  if (delta === 0) return;

  const target = findScrollable(e.target as Element | null, vertical, delta);
  if (!target) return;

  const unit = e.deltaMode === WheelEvent.DOM_DELTA_LINE ? 16
    : e.deltaMode === WheelEvent.DOM_DELTA_PAGE ? (vertical ? target.clientHeight : target.clientWidth)
    : 1;

  e.preventDefault();
  if (vertical) target.scrollTop += delta * unit;
  else target.scrollLeft += delta * unit;
}

/** Nearest ancestor that can still scroll in the wheel's direction (so nested lists hand over at their ends). */
function findScrollable(start: Element | null, vertical: boolean, delta: number): HTMLElement | null {
  for (let el = start; el && el !== document.documentElement; el = el.parentElement) {
    if (!(el instanceof HTMLElement)) continue;
    const style = getComputedStyle(el);
    const overflow = vertical ? style.overflowY : style.overflowX;
    if (overflow !== 'auto' && overflow !== 'scroll') continue;

    const pos = vertical ? el.scrollTop : el.scrollLeft;
    const max = vertical ? el.scrollHeight - el.clientHeight : el.scrollWidth - el.clientWidth;
    if (max <= 0) continue;
    if ((delta < 0 && pos > 0) || (delta > 0 && pos < max - 1)) return el;
  }
  return null;
}
