// The form parts for creating a teacher or an assistant: name, mobile, email, username and a first password.
// Used by the owner (teachers and their assistants) and by the teacher (assistants).

import { useState, type FormEvent } from "react";
import type { NewStaffInput } from "../api/types";
import { useI18n } from "../i18n";
import { isEgyptianMobile, isEmail, isStrongPassword, isValidUsername } from "../validation";
import { generateFirstPassword } from "./shared";
import { Alert, Button, Field } from "./ui";

export interface StaffFieldsValue {
  fullName: string;
  phoneNumber: string;
  email: string;
  username: string;
  password: string;
}

export function emptyStaffFields(): StaffFieldsValue {
  return { fullName: "", phoneNumber: "", email: "", username: "", password: generateFirstPassword() };
}

type FieldErrors = Partial<Record<keyof StaffFieldsValue, string>>;

// Checks the fields in the browser (the server checks again). Returns no errors when everything is fine.
export function checkStaffFields(value: StaffFieldsValue, t: (key: "validation.phone" | "validation.email" | "validation.username" | "validation.password") => string): FieldErrors {
  const errors: FieldErrors = {};
  if (!isEgyptianMobile(value.phoneNumber)) errors.phoneNumber = t("validation.phone");
  if (!isEmail(value.email)) errors.email = t("validation.email");
  if (!isValidUsername(value.username)) errors.username = t("validation.username");
  if (!isStrongPassword(value.password)) errors.password = t("validation.password");
  return errors;
}

export function toNewStaffInput(value: StaffFieldsValue): NewStaffInput {
  return {
    fullName: value.fullName.trim(),
    phoneNumber: value.phoneNumber,
    email: value.email.trim(),
    username: value.username.trim().toLowerCase(),
    password: value.password,
  };
}

export function StaffFields({ value, errors, onChange, nameLabel, showName = true }: {
  value: StaffFieldsValue;
  errors: FieldErrors;
  onChange: (value: StaffFieldsValue) => void;
  nameLabel: string;
  showName?: boolean;
}) {
  const { t } = useI18n();
  const set = (key: keyof StaffFieldsValue) => (event: { target: { value: string } }) => onChange({ ...value, [key]: event.target.value });

  return (
    <>
      {showName && <Field label={nameLabel} value={value.fullName} onChange={set("fullName")} maxLength={150} required />}
      <Field
        label={t("staff.phone")}
        type="tel"
        inputMode="numeric"
        dir="ltr"
        placeholder={t("login.phonePlaceholder")}
        value={value.phoneNumber}
        onChange={set("phoneNumber")}
        error={errors.phoneNumber}
        required
      />
      <Field
        label={t("staff.email")}
        hint={t("staff.emailHint")}
        type="email"
        inputMode="email"
        autoComplete="off"
        dir="ltr"
        value={value.email}
        onChange={set("email")}
        error={errors.email}
        maxLength={254}
        required
      />
      <Field
        label={t("staff.username")}
        hint={t("staff.usernameHint")}
        autoComplete="off"
        dir="ltr"
        value={value.username}
        onChange={(event) => onChange({ ...value, username: event.target.value.toLowerCase() })}
        error={errors.username}
        maxLength={30}
        required
      />
      <div className="field-with-action">
        <Field
          label={t("staff.firstPassword")}
          hint={t("staff.firstPasswordHint")}
          autoComplete="new-password"
          dir="ltr"
          value={value.password}
          onChange={set("password")}
          error={errors.password}
          maxLength={100}
          required
        />
        <Button type="button" variant="ghost" onClick={() => onChange({ ...value, password: generateFirstPassword() })}>
          {t("staff.generate")}
        </Button>
      </div>
    </>
  );
}

// A small form that only asks for a new first password (to give someone who forgot theirs).
export function NewPasswordForm({ onSubmit, onCancel, busy, error }: {
  onSubmit: (password: string) => void;
  onCancel: () => void;
  busy: boolean;
  error: string | null;
}) {
  const { t } = useI18n();
  const [password, setPassword] = useState(generateFirstPassword);
  const [passwordError, setPasswordError] = useState<string | null>(null);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!isStrongPassword(password)) {
      setPasswordError(t("validation.password"));
      return;
    }
    setPasswordError(null);
    onSubmit(password);
  }

  return (
    <form onSubmit={handleSubmit} noValidate>
      {error && <Alert>{error}</Alert>}
      <p className="muted small">{t("staff.newPasswordHelp")}</p>
      <div className="field-with-action">
        <Field
          label={t("staff.firstPassword")}
          dir="ltr"
          autoComplete="new-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          error={passwordError}
          required
        />
        <Button type="button" variant="ghost" onClick={() => setPassword(generateFirstPassword())}>
          {t("staff.generate")}
        </Button>
      </div>
      <div className="dialog-footer">
        <Button type="button" variant="ghost" onClick={onCancel} disabled={busy}>
          {t("common.cancel")}
        </Button>
        <Button type="submit" busy={busy}>
          {t("staff.setPassword")}
        </Button>
      </div>
    </form>
  );
}
