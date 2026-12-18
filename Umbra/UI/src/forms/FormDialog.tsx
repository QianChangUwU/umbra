import { useEffect } from 'react';
import { FormView } from './FormView';

/** A settings form in a dialog over the current page (e.g. toolbar profiles over the toolbar widgets page). */
export function FormDialog({ title, formId, onClose }: { title: string; formId: string; onClose: () => void }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <div className="umbra-dialog-backdrop" onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className="umbra-dialog umbra-form-dialog">
        <div className="umbra-dialog-header">
          <span>{title}</span>
          <button className="umbra-window-close" onClick={onClose} aria-label="close">
            ✕
          </button>
        </div>
        <div className="umbra-form-dialog-body">
          <FormView formId={formId} compact />
        </div>
      </div>
    </div>
  );
}
