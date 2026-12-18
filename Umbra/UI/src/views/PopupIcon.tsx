import { Resources, type PopupIcon as PopupIconData } from '../bridge';
import { IconPreview } from '../forms/IconPicker';

/** An icon sent by a popup: the icon picker's kinds, or a ULD texture part. */
export function PopupIcon({ icon, size, tint }: { icon: PopupIconData | null | undefined; size: number; tint?: string | null }) {
  if (!icon) return null;
  // Una multiplies the image by the icon color. Game glyphs are white, so a mask filled with the color gives the
  // same result (an <img> ignores the CSS color).
  if (tint && icon.kind === 'glyph' && icon.value) {
    // Una draws menu glyphs at the text size, about two thirds of the icon box (classic: 11 px in a 22 px row).
    const mask = `url("${Resources.glyph(Number(icon.value))}") center / 65% no-repeat`;
    return <span className="umbra-icon-tinted" style={{ width: size, height: size, backgroundColor: tint, mask, WebkitMask: mask }} />;
  }
  if (icon.kind === 'uld') {
    return icon.uld ? <img className="umbra-icon-img" src={Resources.uld(icon.uld)} alt="" draggable={false} style={{ width: size, height: size }} /> : null;
  }
  return <IconPreview kind={icon.kind} value={icon.value} size={size} />;
}
