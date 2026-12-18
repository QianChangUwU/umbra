import type { CSSProperties, MouseEvent } from 'react';
import { clickPopupItem, type GearsetButton, type GearsetContent, type GearsetGroup } from '../bridge';
import { PopupIcon } from './PopupIcon';

/** The gearset switcher popup (classic: GearsetSwitcherPopup, popup_gearset_switcher.xml). */
export function GearsetView({ seq, content, onContext }: { seq: number; content: GearsetContent; onContext: (path: string, e: MouseEvent) => void }) {
  const style = {
    '--gs-w': `${content.buttonWidth}px`,
    '--gs-h': `${content.buttonHeight}px`,
  } as CSSProperties;

  const className = [
    'umbra-gs',
    content.gradientButtons && 'with-gradient',
    `gradient-${content.gradientType.toLowerCase()}`,
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <div className={className} style={style}>
      {content.gradientBackground && content.role && (
        <div className={`umbra-gs-bg role-${content.role}`}>
          <div className="top" />
          <div className="bottom" />
        </div>
      )}
      {content.header && (
        <div className="umbra-gs-header">
          <div className="umbra-gs-header-icon">
            <PopupIcon icon={content.header.icon} size={66} />
          </div>
          <div className="umbra-gs-header-content">
            <div className="umbra-gs-header-name">{content.header.name}</div>
            <div className="umbra-gs-header-info">{content.header.info}</div>
            <div className="umbra-gs-header-buttons">
              {content.header.buttons.map(b => (
                <div
                  key={b.path}
                  role="button"
                  aria-label={b.tooltip}
                  data-tip={b.tooltip}
                  className={`umbra-gs-header-button${b.disabled ? ' is-disabled' : ''}`}
                  onClick={b.disabled ? undefined : () => void clickPopupItem(seq, b.path)}
                >
                  <PopupIcon icon={b.icon} size={32} />
                </div>
              ))}
            </div>
          </div>
          <div className="umbra-gs-header-ilvl">{content.header.itemLevel}</div>
        </div>
      )}
      <div className="umbra-gs-body">
        {content.columns.map((column, i) => (
          <div key={i} className="umbra-gs-column">
            {column.groups.map(group => (
              <Group key={group.role} seq={seq} group={group} content={content} onContext={onContext} />
            ))}
          </div>
        ))}
      </div>
    </div>
  );
}

function Group({ seq, group, content, onContext }: { seq: number; group: GearsetGroup; content: GearsetContent; onContext: (path: string, e: MouseEvent) => void }) {
  const count = Math.min(group.maxVisible, group.items.length);
  const scrolling = content.roleScrolling && count < group.items.length;
  const listStyle: CSSProperties | undefined = content.roleScrolling
    ? { maxHeight: content.buttonHeight * count + 6 * Math.max(0, count - 1) }
    : undefined;

  return (
    <div className="umbra-gs-group">
      {group.title && <div className="umbra-gs-group-title">{group.title}</div>}
      <div className={`umbra-gs-list${scrolling ? ' is-scrolling' : ''}`} style={listStyle}>
        {group.items.map(item => (
          <Button key={item.path} seq={seq} item={item} iconSize={Math.max(16, content.buttonHeight - 8)} onContext={onContext} />
        ))}
      </div>
    </div>
  );
}

function Button({ seq, item, iconSize, onContext }: { seq: number; item: GearsetButton; iconSize: number; onContext: (path: string, e: MouseEvent) => void }) {
  const className = ['umbra-gs-button', `role-${item.role}`, item.active && 'is-active', item.capped && 'is-capped', item.meister && 'is-meister']
    .filter(Boolean)
    .join(' ');

  return (
    <div
      role="button"
      className={className}
      onClick={() => void clickPopupItem(seq, item.path)}
      onContextMenu={e => {
        e.preventDefault();
        onContext(item.path, e);
      }}
    >
      <span className="umbra-gs-button-bg" />
      <span className="umbra-gs-button-icon">
        <PopupIcon icon={item.icon} size={iconSize} />
      </span>
      <span className="umbra-gs-button-content">
        <span className="umbra-gs-button-name">{item.name}</span>
        <span className="umbra-gs-button-level">{item.level}</span>
      </span>
      <span className="umbra-gs-button-ilvl">{item.itemLevel}</span>
      {item.xp != null && (
        <span className="umbra-gs-button-xp">
          <span style={{ width: `${Math.round(item.xp * 100)}%` }} />
        </span>
      )}
    </div>
  );
}
