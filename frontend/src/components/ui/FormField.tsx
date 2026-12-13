import type { InputHTMLAttributes, SelectHTMLAttributes } from 'react';

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  error?: string;
  hint?: string;
  inputClassName?: string;
}

export function InputField({ label, id, error, hint, inputClassName = '', ...props }: InputProps) {
  const inputId = id ?? props.name;
  return (
    <div className="form-field">
      <label className="form-label" htmlFor={inputId}>{label}</label>
      <input {...props} id={inputId} className={`form-control ${inputClassName}`.trim()} aria-invalid={Boolean(error)} aria-describedby={error ? `${inputId}-error` : hint ? `${inputId}-hint` : undefined} />
      {hint && !error && <small className="field-hint" id={`${inputId}-hint`}>{hint}</small>}
      {error && <small className="field-error" id={`${inputId}-error`} role="alert">{error}</small>}
    </div>
  );
}

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label: string;
  options: Array<{ value: string | number; label: string; disabled?: boolean }>;
}

export function SelectField({ label, id, options, ...props }: SelectProps) {
  const selectId = id ?? props.name;
  return (
    <div className="form-field">
      <label className="form-label" htmlFor={selectId}>{label}</label>
      <div className="select-wrap">
        <select {...props} id={selectId} className="form-control select-control">
          {options.map(option => <option key={option.value} value={option.value} disabled={option.disabled}>{option.label}</option>)}
        </select>
        <span className="select-chevron" aria-hidden="true">⌄</span>
      </div>
    </div>
  );
}
