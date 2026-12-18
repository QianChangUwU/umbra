import { useEffect, useRef, useState } from 'react';
import { invokeFormAction } from '../bridge';
import type { FormAction } from './types';

/**
 * Buttons of an "action" field. A button with `confirm` turns into a confirm/cancel pair first; one with
 * `prompt` shows a text input and sends its value. Nothing here uses browser dialogs (alert/confirm/prompt).
 */
export function ActionButtons({ formId, fieldId, actions }: { formId: string; fieldId: string; actions: FormAction[] }) {
  const [pending, setPending] = useState<FormAction>();
  const [text, setText] = useState('');
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (pending?.prompt) input.current?.focus();
  }, [pending]);

  const run = (action: FormAction, value?: string) => {
    setPending(undefined);
    setText('');
    void invokeFormAction(formId, fieldId, action.id, value);
  };

  if (pending) {
    return (
      <div className="umbra-actions is-pending">
        {pending.prompt ? (
          <input
            ref={input}
            className="umbra-input umbra-action-input"
            placeholder={pending.prompt}
            value={text}
            onChange={e => setText(e.target.value)}
            onKeyDown={e => {
              if (e.key === 'Enter' && text.trim()) run(pending, text.trim());
              if (e.key === 'Escape') setPending(undefined);
            }}
          />
        ) : (
          <span className="umbra-action-confirm">{pending.confirm}</span>
        )}
        <button
          className={'umbra-button ' + (pending.style === 'danger' ? 'is-danger' : 'is-primary')}
          disabled={!!pending.prompt && !text.trim()}
          onClick={() => run(pending, pending.prompt ? text.trim() : undefined)}
        >
          {pending.label}
        </button>
        <button className="umbra-button" onClick={() => setPending(undefined)}>
          取消
        </button>
      </div>
    );
  }

  return (
    <div className="umbra-actions">
      {actions.map(a => (
        <button
          key={a.id}
          className={'umbra-button' + (a.style ? ` is-${a.style}` : '')}
          onClick={() => (a.confirm || a.prompt ? setPending(a) : run(a))}
        >
          {a.label}
        </button>
      ))}
    </div>
  );
}
