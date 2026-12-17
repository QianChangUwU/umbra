import { Resources, type PopupIcon as PopupIconData } from '../bridge';
import { IconPreview } from '../forms/IconPicker';

/** An icon sent by a popup: the icon picker's kinds, or a ULD texture part. */
export function PopupIcon({ icon, size }: { icon: PopupIconData | null | undefined; size: number }) {
  if (!icon) return null;
  if (icon.kind === 'uld') {
    return icon.uld ? <img className="umbra-icon-img" src={Resources.uld(icon.uld)} alt="" draggable={false} style={{ width: size, height: size }} /> : null;
  }
  return <IconPreview kind={icon.kind} value={icon.value} size={size} />;
}
