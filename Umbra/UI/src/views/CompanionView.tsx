import { clickPopupItem, type CompanionButton, type CompanionContent } from '../bridge';
import { PopupIcon } from './PopupIcon';

/** The chocobo companion popup (classic: CompanionPopup, popup_companion.xml). */
export function CompanionView({ seq, content }: { seq: number; content: CompanionContent }) {
  return (
    <div className="umbra-companion">
      <div className="umbra-companion-header">
        <div className="umbra-companion-text">
          <div className="umbra-companion-name">{content.name}</div>
          {content.info && <div className="umbra-companion-info">{content.info}</div>}
        </div>
        <div className="umbra-companion-time">{content.timeLeft}</div>
      </div>
      <div className="umbra-companion-row">
        {content.stances.map(b => (
          <Button key={b.path} seq={seq} button={b} kind="stance" />
        ))}
      </div>
      {content.foods && (
        <div className="umbra-companion-row">
          {content.foods.map(b => (
            <Button key={b.path} seq={seq} button={b} kind="food" />
          ))}
        </div>
      )}
      <div className="umbra-companion-footer">
        {content.actions.map(a => (
          <button
            key={a.path}
            type="button"
            className="umbra-button umbra-companion-action"
            disabled={a.disabled}
            onClick={() => void clickPopupItem(seq, a.path)}
          >
            {a.label}
          </button>
        ))}
      </div>
    </div>
  );
}

function Button({ seq, button, kind }: { seq: number; button: CompanionButton; kind: 'stance' | 'food' }) {
  const className = [
    'umbra-companion-button',
    `is-${kind}`,
    button.usable ? 'is-usable' : 'is-unusable',
    button.active && 'is-active',
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <div
      role="button"
      aria-label={button.tooltip.split('\n')[0]}
      data-tip={button.tooltip}
      className={className}
      onClick={button.usable ? () => void clickPopupItem(seq, button.path) : undefined}
    >
      <span className="umbra-companion-icon">
        <PopupIcon icon={{ kind: 'gameIcon', value: button.icon }} size={32} />
      </span>
      {button.count != null && button.count > 0 && <span className="umbra-companion-count">{button.count}</span>}
    </div>
  );
}
