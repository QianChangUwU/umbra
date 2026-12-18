// Wire format of a settings form. Mirrors Umbra/src/WebUi/Forms/FormModel.cs.

export type FormFieldKind =
  | 'toggle'
  | 'select'
  | 'integer'
  | 'float'
  | 'text'
  /** uint in ImGui order 0xAABBGGRR. */
  | 'color'
  | 'gameIcon'
  /** FontAwesome codepoint. */
  | 'faIcon'
  /** Game font glyph codepoint (SeIconChar). */
  | 'glyph'
  /** BitmapFontIcon id. */
  | 'bitmapIcon'
  /** Buttons only (`actions`); no value. */
  | 'action';

export interface FormAction {
  id: string;
  label: string;
  style?: 'primary' | 'danger';
  /** Ask for confirmation with this text first. */
  confirm?: string;
  /** Ask for a line of text (this is the placeholder) and send it along. */
  prompt?: string;
}

export interface FormOption {
  value: string;
  label: string;
}

export interface FormField {
  id: string;
  kind: FormFieldKind;
  label: string;
  description?: string;
  value: unknown;
  isDefault: boolean;
  requiresRestart: boolean;
  min?: number;
  max?: number;
  step?: number;
  options?: FormOption[];
  /** Heading the field is grouped under within its page. */
  section?: string;
  maxLength?: number;
  /** Text that may contain Umbra script placeholders. */
  scripting?: boolean;
  actions?: FormAction[];
}

export interface FormPage {
  id: string;
  title: string;
  fields: FormField[];
  /** Shown above the page's fields. */
  description?: string;
}

export interface FormGroup {
  id: string;
  /** Absent: no heading is shown for this group. */
  title?: string;
  pages: FormPage[];
}

export interface FormState {
  id: string;
  groups: FormGroup[];
}
